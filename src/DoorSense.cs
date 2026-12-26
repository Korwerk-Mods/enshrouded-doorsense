using Kiln;

namespace Korwerk.DoorSense;

public sealed partial class DoorSense : Mod
{
    private IDisposable? program, watch;
    private readonly bool dry = Environment.GetEnvironmentVariable("DOORSENSE_DRY_RUN") == "1";

    internal sealed class Entry(PlacedProp door, long changed, long accepted)
    {
        internal readonly PlacedProp Door = door;
        internal readonly Passage Run = new();
        internal long Changed = changed, Accepted = accepted;
        internal Opener? Opener;
    }

    private sealed record Order(Entry Entry, Opener Owner, uint Offer, bool Open, long Stamp)
    {
        internal volatile bool Applied;
    }

    private readonly Dictionary<EntityId, Entry> doors = [];
    private readonly HashSet<EntityId> manual = [];
    private readonly Dictionary<EntityId, Order> orders = [];

    public override void OnLoad()
    {
        program = EcsPrograms.Bind("door", Apply);
        watch = Gameplay.WatchEntities(EntityCategories.Prop);
        RegisterControls();
        Events.On<WorldLoadedEvent>(e => generation = LoadGeneration(e.Revision, e.Data));
        Events.On<WorldSavingEvent>(e =>
        {
            if (Saves.Available && Saves.WorldDataReady) WorldData.Set(HistoryKey, new History(e.Revision, Generation));
        });
        Events.On<EntityLeaveLevelEvent>(e =>
        {
            Forget(e.Entity);
            builders.Remove(e.Entity);
        });
        Events.On<ServerStoppingEvent>(_ => Reset());
        Events.On<InteractEvent>(e => Manual(e.Host), EventPriority.Monitor, receiveCanceled: true);
        Events.On<InteractionResultEvent>(e => Manual(e.Host));
        Context.Tick.Pre += Before;
        Context.Tick.Post += After;
        Log.Info(dry ? "Trockenlauf" : "Automatik aktiv");
    }

    public override void OnUnload()
    {
        program?.Dispose();
        watch?.Dispose();
        window?.Dispose();
    }

    private void Reset()
    {
        doors.Clear();
        pending.Clear();
        builders.Clear();
        placements.Clear();
        joined.Clear();
        manual.Clear();
        orders.Clear();
    }

    private void Manual(EntityId id)
    {
        manual.Add(id);
        orders.Remove(id);
    }

    internal void Forget(EntityId id)
    {
        pending.Remove(id);
        doors.Remove(id);
        orders.Remove(id);
        manual.Remove(id);
    }

    internal Entry Track(PlacedProp door, long changed, long accepted)
    {
        if (!doors.TryGetValue(door.Entity, out var entry) || entry.Door != door)
            doors[door.Entity] = entry = new Entry(door, changed, accepted);
        return entry;
    }

    internal static bool Standard(PlacedProp door) =>
        (door.TemplateName.StartsWith("Prop_Door_Small_", StringComparison.Ordinal) ||
         door.TemplateName.StartsWith("Prop_Door_Large_", StringComparison.Ordinal)) &&
        door.TemplateName.EndsWith("_Crafted", StringComparison.Ordinal) &&
        !door.TemplateName.Contains("Locked", StringComparison.OrdinalIgnoreCase) &&
        !door.TemplateName.Contains("Secret", StringComparison.OrdinalIgnoreCase) &&
        door.Flags.HasFlag(PropFlags.Placed) && door.ItemId != 0 && door.Template != Guid.Empty;

    internal static bool SamePlayer(Player player, IReadOnlyList<Player> players)
    {
        Player? current = null;
        foreach (var p in players)
        {
            if (p.Entity != player.Entity) continue;
            if (current != null) return false;
            current = p;
        }
        return player.InGame && player.PermissionsKnown && !player.Entity.IsNone &&
            current is { InGame: true, PermissionsKnown: true } && current.AccountId != 0 &&
            current.AccountId == player.AccountId && current.JoinedStep == player.JoinedStep &&
            current.Handle == player.Handle && current.UserGroupId == player.UserGroupId &&
            current.Permissions == player.Permissions;
    }

    internal static bool AllowedSite(bool inBase, bool connected, int zones, int protections) =>
        inBase && !connected && zones == 0 && protections == 0;

    internal static bool Clear(VoxelSightResult sight) => sight.Ok && sight.Visible;

    internal static bool Expected(in Ecs.ServerToggleState toggle, Ecs.DirectionalState direction, long time, bool open) =>
        toggle.lastChange.value == time && toggle.state == open &&
        direction == (open ? Ecs.DirectionalState.Back : Ecs.DirectionalState.Idle);

    private static bool Finite(WorldPosition p) => double.IsFinite(p.X) && double.IsFinite(p.Y) && double.IsFinite(p.Z);

    internal static bool Inside(WorldPosition a, WorldPosition b, double radius)
    {
        double x = a.X - b.X, z = a.Z - b.Z;
        return Math.Abs(a.Y - b.Y) <= 1.8 && x * x + z * z <= radius * radius;
    }

    internal static EntityId Target(in Ecs.SelectedTargets targets) =>
        new(targets.targets[(int)Ecs.TargetType.Interaction].targetEntityId.id);

    internal static bool Matches(EntityId door, EntityId target, uint offered, uint selected) =>
        !door.IsNone && door == target && offered == selected;

    internal static bool CanInteract(EntityId target, bool? can, bool? dead, Ecs.ClientInteractionQuery? query) =>
        !target.IsNone && can == true && dead == false && query is { specialInteraction: 0 };

    private void Before(in TickInfo tick)
    {
        orders.Clear();
        try
        {
            if (tick.ClockPeriod <= 0 || !Build.Available || !Bases.Available || !Players.Available ||
                !PlayerStates.Available || Gameplay.Status is not { Intercept: true } ||
                !Capabilities.Is("queries.doors") || !Capabilities.Is("queries.line_of_sight") ||
                !Ecs.Supports<Ecs.DirectionalInteraction>() || !Ecs.Supports<Ecs.CurrentTransform>() ||
                !Ecs.Supports<Ecs.SelectedTargets>() || !Ecs.Supports<Ecs.ClientInteractionQuery>())
            {
                placements.Clear();
                joined.Clear();
                builders.Clear();
                pending.Clear();
                foreach (var entry in doors.Values) entry.Run.Plan(tick.Clock, false, false, false, true);
                return;
            }

            var players = Players.All;
            UpdateBuilders(players);
            var candidates = new HashSet<EntityId>(doors.Keys);
            candidates.UnionWith(manual);
            IReadOnlyList<SurvivorInfo>? roster = null;
            IReadOnlyList<AnimalInfo>? animals = null;
            bool scan = tick.Clock - lastScan >= 6 && Storage;
            if (scan)
            {
                lastScan = tick.Clock;
                candidates.UnionWith(EntityData.Entities);
            }
            var visitors = new List<Visitor>();
            foreach (var player in players)
            {
                var id = player.Entity;
                if (!player.InGame || id.IsNone) continue;
                var target = Ecs.TryGet(id, out Ecs.SelectedTargets targets) ? Target(targets) : EntityId.None;
                if (target.IsNone) continue;
                candidates.Add(target);
                if (builders.TryGetValue(id, out var builder) && builder.HoldingHammer) continue;
                var state = PlayerStates.Read(id);
                if (state?.Check(PlayerStateId.InputContextualAction) != false ||
                    state.Check(PlayerStateId.InputContextualAction_Tap) != false ||
                    state.Check(PlayerStateId.InputContextualAction_Hold) != false ||
                    state.Check(PlayerStateId.ActionInteract) != false ||
                    state.Check(PlayerStateId.ActionInteractHold) != false)
                {
                    manual.Add(target);
                    continue;
                }
                bool found = Ecs.TryGet(id, out Ecs.ClientInteractionQuery query);
                if (CanInteract(target, state.Check(PlayerStateId.AbilityCanInteract),
                        state.Check(PlayerStateId.Dead), found ? query : null) &&
                    SamePlayer(player, players) && World.TryGetPosition(id, out var from) && Finite(from))
                    visitors.Add(new(player, from, target, query.nearestOfferedInteractionOfferId));
            }
            if (candidates.Count == 0) return;

            List<WorldPosition>? actors = null;
            foreach (var id in candidates)
            {
                if (pending.ContainsKey(id)) continue;
                if (Build.Prop(id) is not { } door || !Standard(door))
                {
                    Forget(id);
                    continue;
                }
                if (!Ecs.TryGet(id, out Ecs.InteractionOfferRuntime offer) ||
                    !Ecs.TryGet(id, out Ecs.ServerToggleState t) ||
                    Doors.State(id) is not { Ok: true } state || state.IsOpen != t.state)
                {
                    if (doors.TryGetValue(id, out var missing)) missing.Run.Plan(tick.Clock, false, false, false, true);
                    continue;
                }

                var entry = Track(door, t.lastChange.value, offer.lastAcceptTime.value);
                var run = entry.Run;
                bool safe = !manual.Contains(id) && t.lastChange.value == entry.Changed &&
                    offer.lastAcceptTime.value == entry.Accepted && !offer.isDisabled && offer.isOffered &&
                    Build.TemplateOf(door.ItemId) == door.Template &&
                    AllowedSite(Bases.At(door.Position) != null, World.Has(id, "LogicGraphNodeConnected"),
                        Gameplay.Zones.Count, Gameplay.ProtectedObjects.Count);
                entry.Changed = t.lastChange.value;
                entry.Accepted = offer.lastAcceptTime.value;
                var owner = entry.Opener;
                if (owner != null && !owner.Current(players)) safe = false;
                bool occupied = true;
                if (run.State != Phase.Ready)
                {
                    actors ??= Positions(players);
                    occupied = Occupied(actors, door.Position);
                }
                if (safe && run.State == Phase.Ready && !t.state)
                {
                    var mode = ReadMode(door);
                    if (OpensForPlayers(mode) && Select(visitors, door, offer.offerId, Visible) is { } player)
                        owner = new(player.Entity, player);
                    if (owner == null && scan && OpensForNpcs(mode) && Capabilities.Is(Survivors.ReadCapability) &&
                        Villagers.Available && Ecs.Supports<Ecs.ActiveNpcStateSaved>())
                        owner = SelectResident(door, roster ??= Survivors.List());
                    if (owner == null && scan && OpensForAnimals(mode) && Animals.CanRead && Ecs.Supports<Ecs.AnimalSaved>())
                        owner = SelectAnimal(door, animals ??= Animals.List());
                }
                var action = run.Plan(tick.Clock, safe, t.state || (dry && run.State == Phase.Open),
                    owner != null && run.State == Phase.Ready, occupied);
                if (run.State == Phase.Stopped) entry.Opener = null;
                if (run.State == Phase.Ready) doors.Remove(id);
                if (action == null || owner == null) continue;
                if (!action.Value && !owner.CanClose(Visible(owner.Entity, id)))
                {
                    run.Confirm(tick.Clock, false, false);
                    entry.Opener = null;
                    continue;
                }
                orders[id] = new(entry, owner, offer.offerId, action.Value, checked(tick.Clock * tick.ClockPeriod));
            }
        }
        catch
        {
            orders.Clear();
            foreach (var entry in doors.Values) entry.Run.Plan(tick.Clock, false, false, false, true);
            throw;
        }
        finally { manual.Clear(); }
    }

    internal record struct Visitor(Player Player, WorldPosition Position, EntityId Target, uint Offer);

    internal static Player? Select(List<Visitor> visitors, PlacedProp door, uint offer, Func<EntityId, EntityId, bool> visible)
    {
        foreach (var v in visitors)
            if (Matches(door.Entity, v.Target, offer, v.Offer) && Inside(v.Position, door.Position, 2.2) &&
                visible(v.Player.Entity, door.Entity)) return v.Player;
        return null;
    }

    private static bool Visible(EntityId player, EntityId door) =>
        Capabilities.Is("queries.line_of_sight") && Clear(Queries.VoxelLineOfSight(player, door, new VoxelSightOptions { SeeDoors = true }));

    private static List<WorldPosition> Positions(IReadOnlyList<Player> players)
    {
        var actors = World.Find("Actor");
        var positions = new List<WorldPosition>(actors.Count);
        foreach (var p in players)
            if (p.InGame && !actors.Contains(p.Entity)) return [];
        foreach (var actor in actors)
        {
            if (!World.TryGetPosition(actor, out var position) || !Finite(position)) return [];
            positions.Add(position);
        }
        return positions;
    }

    internal static bool Occupied(List<WorldPosition> actors, WorldPosition door) =>
        actors.Count == 0 || actors.Any(p => Inside(p, door, 3));

    private void Apply(EcsProgramContext c)
    {
        if (!orders.TryGetValue(c.Entity, out var job) || job.Applied ||
            !c.TryGetWritable(out Ecs.ServerToggleState t) || !c.TryGetWritable(out Ecs.DirectionalInteraction d) ||
            !c.TryGet(out Ecs.InteractionOfferRuntime o) || !c.TryGet(out Ecs.CurrentTransform transform) ||
            o.isDisabled || !o.isOffered || o.lastAcceptTime.value != job.Entry.Accepted || o.offerId != job.Offer ||
            !Expected(t, d.state, job.Entry.Changed, !dry && !job.Open)) return;
        var p = transform.transform.position;
        if (new WorldPosition(p.x / 4294967296d, p.y / 4294967296d, p.z / 4294967296d) != job.Entry.Door.Position) return;
        if (job.Owner.Animal is { } animal)
        {
            if (!c.TryGetOther(job.Owner.Entity, out Ecs.AnimalSaved saved) ||
                animal.Home != new WorldPosition(saved.spawnPosition.x, saved.spawnPosition.y, saved.spawnPosition.z)) return;
        }
        else if (job.Owner.Player == null && (!c.TryGetOther(job.Owner.Entity, out Ecs.ActiveNpcStateSaved npc) ||
            !npc.spawnPosition.Equals(job.Owner.Body.spawnPosition))) return;
        if (job.Open && job.Owner.Player != null && (!c.TryGetOther(job.Owner.Entity, out Ecs.SelectedTargets targets) ||
            !c.TryGetOther(job.Owner.Entity, out Ecs.ClientInteractionQuery query) || query.specialInteraction != 0 ||
            !Matches(c.Entity, Target(targets), o.offerId, query.nearestOfferedInteractionOfferId))) return;
        if (!dry)
        {
            t.state = job.Open;
            t.lastChange.value = job.Stamp;
            var original = d;
            d.state = job.Open ? Ecs.DirectionalState.Back : Ecs.DirectionalState.Idle;
            if (!c.TrySet(d)) return;
            if (!c.TrySet(t))
            {
                c.TrySet(original);
                return;
            }
        }
        job.Applied = true;
    }

    private void After(in TickInfo tick)
    {
        foreach (var (id, job) in orders)
        {
            var entry = job.Entry;
            bool verified = job.Applied && Players.Available && job.Owner.Current(Players.All) &&
                Ecs.TryGet(id, out Ecs.InteractionOfferRuntime o) && o.lastAcceptTime.value == entry.Accepted &&
                Ecs.TryGet(id, out Ecs.ServerToggleState t) && Ecs.TryGet(id, out Ecs.DirectionalInteraction d) &&
                Expected(t, d.state, dry ? entry.Changed : job.Stamp, !dry && job.Open);
            entry.Run.Confirm(tick.Clock, verified, job.Open);
            entry.Opener = verified && job.Open ? job.Owner : null;
            if (verified && !dry) entry.Changed = job.Stamp;
            Log.Info($"Tür {id}, Figur {job.Owner.Entity}, Angebot {job.Offer}: {(!verified ? "ungeklärt" : dry ? "würde" : "bestätigt")} {(job.Open ? "öffnen" : "schließen")} bei {tick.Clock}");
        }
        orders.Clear();
    }
}
