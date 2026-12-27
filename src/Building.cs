using Kiln;

namespace Korwerk.DoorSense;

public partial class DoorSense
{
    internal sealed record Choice(PlacedProp Door, bool Hammer, long Expires, int Number);

    internal sealed class Builder(Player player)
    {
        internal readonly Player Player = player;
        internal Mode? Preset
        {
            get;
            set { field = value; switchedAt = null; }
        }
        private long? switchedAt;

        internal Mode? PresetAt(long now)
        {
            if (switchedAt is { } since && now - since >= 2000) Preset = null;
            return Preset;
        }

        internal void WatchTool(string? held, long now)
        {
            if (PresetAt(now) == null || Building(held)) switchedAt = null;
            else switchedAt ??= now;
        }

        internal Choice? Prompt;
        internal EntityId? LastTarget;
        internal long? NextHint;
        internal bool Display = true;
        internal bool Keys = true;
    }

    private readonly Dictionary<EntityId, Builder> builders = [];
    internal readonly List<(ulong Step, uint ItemId, WorldPosition Position, Player Player)> placements = [];
    internal readonly List<(ulong Step, EntityId Entity)> joined = [];
    internal readonly Dictionary<EntityId, Placement> pending = [];
    internal sealed record Placement(PlacedProp Door, Player Player, Mode? Preset, long Expires)
    {
        internal bool Current(PlacedProp? door, IReadOnlyList<Player> players, long now) =>
            now < Expires && door == Door && BuilderRights(Player, players);
    }

    private int serial;

    internal static bool BuilderRights(Player player, IReadOnlyList<Player> players) =>
        SamePlayer(player, players) && player.Can(PlayerPermissions.EditBase);

    internal static bool Hammer(string? name) =>
        name is "Tool_Quickbuilder_Hammer" or "Tool_Quickbuilder_Hammer_Improved";

    private static string? Held(EntityId id)
    {
        if (!Items.Available || PlayerStates.EquipmentOf(id)?.Held is not { IsNone: false } held) return null;
        return Tool(Items.Get(new ItemId(held.Id)));
    }

    // Im Hammerplatz steht die zuletzt gewählte Bauform. Kiln kennt das angezeigte Werkzeug.
    internal static string? Tool(ItemInfo? item) =>
        item?.ShownAs.Value == 0x2950da8d ? "Tool_Quickbuilder_Hammer" : item?.Name;

    internal static bool Building(string? name) => Hammer(name) ||
        name?.Contains("_Door_", StringComparison.Ordinal) == true;

    internal static EntityId Aimed(in Ecs.SelectedTargets targets)
    {
        EntityId main = new(targets.targets[(int)Ecs.TargetType.Dismantle].targetEntityId.id);
        EntityId fallback = new(targets.targets[(int)Ecs.TargetType.DismantleFallback].targetEntityId.id);
        if (!main.IsNone && !fallback.IsNone && main != fallback) return EntityId.None;
        return !main.IsNone ? main : !fallback.IsNone ? fallback : Target(targets);
    }

    private static EntityId HammerTarget(EntityId player)
    {
        if (!Ecs.TryGet(player, out Ecs.SelectedTargets selected)) return EntityId.None;
        var target = Aimed(selected);
        if (target.IsNone || !Ecs.TryGet(target, out Ecs.DespawnLink link) ||
            !Ecs.TryGet(target, out Ecs.OwnerRelationship owner)) return target;
        return ResolvePart(target, Build.Prop(target)?.TemplateName, new(link.parentEntityId.id), new(owner.ownerEntityId.id));
    }

    internal static EntityId ResolvePart(EntityId target, string? template, EntityId parent, EntityId owner) =>
        template?.StartsWith("Door_Collision_", StringComparison.Ordinal) == true &&
        !parent.IsNone && parent == owner ? parent : target;

    internal static bool MatchesBuild(uint item, WorldPosition at, PlacedProp door) =>
        item == door.ItemId && Inside(at, door.Position, 0.1) && Math.Abs(at.Y - door.Position.Y) <= 0.1;

    private void Built(BuildEvent e)
    {
        if (e.Outcome != BuildOutcome.Done) return;
        if (e.Kind == BuildKind.PickUpProp && !e.Target.IsNone)
        {
            Forget(e.Target);
        }
        if (e.Kind == BuildKind.PlaceProp && Players.Available && Players.Find(e.Player) is { } player)
            placements.Add((e.Step, e.ItemId, e.Position, player));
    }

    internal void FinishPlacements(IReadOnlyList<Player> players, long now,
        Func<EntityId, PlacedProp?> prop, Action<EntityId> removeMode)
    {
        foreach (var (step, id) in joined)
        {
            if (prop(id) is not { } door || !Standard(door)) continue;
            var matches = placements.Where(p => p.Step == step &&
                MatchesBuild(p.ItemId, p.Position, door)).ToList();
            if (matches.Count != 1) continue;
            var e = matches[0];
            if (joined.Any(j => j.Step == step && j.Entity != id && prop(j.Entity) is { } other &&
                MatchesBuild(e.ItemId, e.Position, other))) continue;
            removeMode(id);
            if (BuilderRights(e.Player, players))
                pending[id] = new(door, e.Player, Watergate(door) ? null : GetBuilder(e.Player).PresetAt(now), now + 500);
        }
    }

    private void CheckPlacements(IReadOnlyList<Player> players)
    {
        // Die Sichtabfrage steht direkt nach dem Bau noch nicht immer zur Verfügung.
        foreach (var (id, placement) in pending)
        {
            if (!placement.Current(Build.Prop(id), players, Environment.TickCount64))
            {
                pending.Remove(id);
                continue;
            }
            if (!Editable(placement.Player, placement.Door)) continue;
            pending.Remove(id);
            if (placement.Preset is { } mode) SetMode(placement.Door, mode);
            var builder = GetBuilder(placement.Player);
            if (builder.Display && !HasKeys(builder)) Offer(builder, placement.Door, false);
        }
    }

    private void UpdateBuilders(IReadOnlyList<Player> players)
    {
        try
        {
            if (!Storage || !Bases.MayBuildAvailable) { builders.Clear(); pending.Clear(); return; }
            foreach (var (id, builder) in builders)
                if (!BuilderRights(builder.Player, players)) builders.Remove(id);
            if (placements.Count > 0)
                FinishPlacements(players, Environment.TickCount64, Build.Prop,
                    id => { if (Storage) EntityData.Remove(id, Key); });
            if (pending.Count > 0) CheckPlacements(players);
            foreach (var player in players)
            {
                if (!BuilderRights(player, players)) continue;
                var held = Held(player.Entity);
                builders.TryGetValue(player.Entity, out var builder);
                builder?.WatchTool(held, Environment.TickCount64);
                if (!Hammer(held))
                {
                    if (builder != null) builder.LastTarget = null;
                    continue;
                }
                builder ??= GetBuilder(player);
                var target = HammerTarget(player.Entity);
                var now = Environment.TickCount64;
                if (target == builder.LastTarget && (builder.NextHint == null || now < builder.NextHint)) continue;
                builder.LastTarget = target;
                builder.NextHint = null;
                if (target.IsNone || !builder.Display || Build.Prop(target) is not { } door || !Standard(door)) continue;
                builder.NextHint = now + 200;
                if (!Editable(player, door)) continue;
                if (builder.Keys && hints?.SendTo(player.Entity, new DoorHint(door.Position)) == true) continue;
                builder.NextHint = null;
                Offer(builder, door, true);
            }
        }
        finally
        {
            placements.Clear();
            joined.Clear();
        }
    }

    internal static bool MayManage(BaseBuildAnswer answer) =>
        answer is BaseBuildAnswer.Owner or BaseBuildAnswer.Member or BaseBuildAnswer.Unowned;

    internal static bool CanEdit(BaseBuildAnswer answer, WorldPosition from, WorldPosition at, bool visible) =>
        MayManage(answer) && visible && Inside(from, at, 4);

    private static bool Editable(Player player, PlacedProp door) =>
        Storage && Bases.MayBuildAvailable && Build.Available && Players.Available &&
        BuilderRights(player, Players.All) && Standard(door) && Build.Prop(door.Entity) == door &&
        Build.TemplateOf(door.ItemId) == door.Template && EntityData.IsPersistent(door.Entity) &&
        Bases.At(door.Position) is { } site && site.Id.Value != Guid.Empty &&
        Gameplay.Status is { Intercept: true } && AllowedSite(true, World.Has(door.Entity, "LogicGraphNodeConnected"),
            Gameplay.Zones.Count, Gameplay.ProtectedObjects.Count) &&
        !World.Has(door.Entity, "InteractionLock") && !World.Has(door.Entity, "InteractionKnowledgeLock") &&
        Capabilities.Is("queries.doors") && Doors.State(door.Entity) is { Ok: true } && World.TryGetPosition(player.Entity, out var from) &&
        CanEdit(Bases.MayBuild(player, site).Answer, from, door.Position, Visible(player.Entity, door.Entity));

    private void SetMode(PlacedProp door, Mode mode)
    {
        if (dry || !Bases.Available || !Saves.Available || Bases.At(door.Position) is not { } site) return;
        if (mode == DefaultMode(door)) EntityData.Remove(door.Entity, Key);
        else EntityData.Set(door.Entity, Key, Setting.For(door, site.Id.Value, mode, Born(door.Entity), Generation));
        ModeChanged(door.Entity, mode);
    }

    internal void ModeChanged(EntityId id, Mode mode)
    {
        pending.Remove(id);
        orders.Remove(id);
        if (doors.TryGetValue(id, out var entry) && (entry.Run.State is Phase.Opening or Phase.Closing ||
            mode == Mode.Manual && (entry.Direct != null || entry.Direction != null)))
            doors.Remove(id);
        foreach (var builder in builders.Values)
            if (builder.Prompt?.Door.Entity == id) builder.Prompt = null;
    }
}
