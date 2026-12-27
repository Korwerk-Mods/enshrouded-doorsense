using Kiln;
using System.Numerics;

namespace Korwerk.DoorSense;

public partial class DoorSense : Mod
{
    private IDisposable? program, watch;
    private readonly bool dry = Environment.GetEnvironmentVariable("DOORSENSE_DRY_RUN") == "1";

    internal sealed class Entry(PlacedProp door, long changed, long accepted)
    {
        internal readonly PlacedProp Door = door;
        internal readonly Passage Run = new();
        internal long Changed = changed, Accepted = accepted;
        internal Opener? Opener;
        internal DirectUse? Direct;
        internal Ecs.DirectionalState? Direction;

        internal void Begin(Mode mode, Opener resident, uint offer, ulong step, long stamp)
        {
            if (OpensForNpcs(mode) && resident.Npc != 0 && stamp > Accepted && stamp > Changed)
                Direct = new(resident, offer, step, stamp);
        }

        internal void Stop(uint clock)
        {
            Direct = null;
            Direction = null;
            Opener = null;
            Run.Plan(clock, false, false, false, true);
        }

        internal bool Observe(ulong step, bool safe, bool open, long changed, long accepted, Ecs.DirectionalState direction)
        {
            if (Direct is not { } use) return safe && Changed == changed && Accepted == accepted;
            Direct = null;
            if (!safe || !use.Confirmed || step - use.Step > 60 || accepted != use.Stamp) return false;
            if (!open && changed == Changed)
            {
                Direct = use;
                return false;
            }
            if (!open || changed != use.Stamp || direction is not (Ecs.DirectionalState.Front or Ecs.DirectionalState.Back))
                return false;
            Direction = direction;
            Opener = use.Resident;
            Run.Adopt();
            return true;
        }
    }

    internal sealed record DirectUse(Opener Resident, uint Offer, ulong Step, long Stamp)
    {
        internal bool Confirmed;

        internal bool Accept(EntityId guest, uint offer, ulong step, bool accepted) =>
            Confirmed = !Confirmed && accepted && step - Step == 1 && Resident.Entity == guest && Offer == offer;
    }

    internal sealed record Order(Entry Entry, Opener Owner, uint Offer, bool Open, long Stamp, bool Early)
    {
        internal Ecs.DirectionalState Direction => Entry.Direction ?? Owner.Swing;
        internal List<(EntityId Entity, WorldPosition Position)>? Actors;
        internal EntityId Requester;
        internal volatile bool Applied;
    }

    private readonly Dictionary<EntityId, Entry> doors = [];
    internal readonly Dictionary<EntityId, (Opener Resident, uint Offer)?> manual = [];
    private readonly Dictionary<EntityId, Order> orders = [];
    private readonly Dictionary<EntityId, (ulong Account, ulong Joined)> sneak = [];
    private readonly Dictionary<Guid, Player> closeRequests = [];
    private readonly HashSet<(EntityId Host, EntityId Guest, uint Offer, ulong Due)> denied = [];

    public override void OnLoad()
    {
        RegisterSettings();
        RegisterWorld();
        RegisterControls();
        Log.Info(dry ? "Trockenlauf" : "Automatik aktiv");
    }

    internal virtual void RegisterWorld()
    {
        program = EcsPrograms.Bind("door", Apply);
        watch = Gameplay.WatchEntities(EntityCategories.Prop);
        Events.On<BuildEvent>(Built);
        Events.On<EntityJoinLevelEvent>(e =>
        {
            if (e.Category == EntityCategories.Prop && !e.ByKiln && !e.Canceled)
                joined.Add((e.Step, e.Entity));
        }, EventPriority.Monitor);
        Events.On<WorldLoadedEvent>(e => generation = LoadGeneration(e.Revision, e.Data));
        Events.On<WorldSavingEvent>(e =>
        {
            if (Saves.Available && Saves.WorldDataReady) WorldData.Set(HistoryKey, new History(e.Revision, Generation));
        });
        Events.On<EntityLeaveLevelEvent>(e =>
        {
            Forget(e.Entity);
            builders.Remove(e.Entity);
            sneak.Remove(e.Entity);
        });
        Events.On<ServerStoppingEvent>(_ => Reset());
        Events.On<InteractEvent>(Interact, EventPriority.Lowest, receiveCanceled: true);
        Events.On<InteractionResultEvent>(e => Result(e.Host, e.Guest, e.OfferId, e.Step, e.Accepted));
        Context.Tick.Pre += Before;
        Context.Tick.Post += After;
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
        sneak.Clear();
        closeRequests.Clear();
        placements.Clear();
        joined.Clear();
        manual.Clear();
        denied.Clear();
        orders.Clear();
    }

    internal static bool NativeAttempt(bool player, bool canceled, bool injected) =>
        !player && !canceled && !injected;

    internal static bool ClosedDoor(PlacedProp door, DoorStateResult state, bool toggled) =>
        Standard(door) && state.Door == door.Entity && state.State == DoorOpenState.Closed && !toggled;

    private void Interact(InteractEvent e)
    {
        var id = e.Host;
        if (!NativeAttempt(e.ByPlayer, e.Canceled, e.Injected) ||
            !Build.Available || !Bases.Available || !Storage || Gameplay.Status is not { Intercept: true } ||
            Build.Prop(id) is not { } door || !Capabilities.Is("queries.doors") ||
            !Ecs.TryGet(id, out Ecs.ServerToggleState t) || !ClosedDoor(door, Doors.State(id), t.state) || !Allowed(door) ||
            World.Has(id, "InteractionLock") || World.Has(id, "InteractionKnowledgeLock") ||
            !Ecs.TryGet(id, out Ecs.InteractionOfferRuntime o) || o.isDisabled || !o.isOffered || e.OfferId != o.offerId ||
            !CanReadResidents || SelectResident(door, Survivors.List(), e.Guest) is not { } npc)
        {
            Manual(id);
            return;
        }
        if (ResidentAttempt(id, npc, e.OfferId, e.Step, ReadMode(door), dry)) e.Cancel();
    }

    internal bool ResidentAttempt(EntityId id, Opener npc, uint offer, ulong step, Mode mode, bool simulate)
    {
        if (!simulate && mode is Mode.Players or Mode.Barn)
        {
            denied.Add((id, npc.Entity, offer, step + 1));
            return true;
        }
        Manual(id, OpensForNpcs(mode) ? (npc, offer) : null);
        return false;
    }

    internal void Result(EntityId host, EntityId guest, uint offer, ulong step, bool accepted)
    {
        if (denied.Remove((host, guest, offer, step)) && !accepted) return;
        if (!doors.TryGetValue(host, out var entry) || entry.Direct?.Accept(guest, offer, step, accepted) != true)
            Manual(host);
    }

    internal void ExpireDenied(ulong step)
    {
        if (denied.Count != 0) denied.RemoveWhere(d => d.Due <= step);
    }

    internal void Manual(EntityId id, (Opener Resident, uint Offer)? attempt = null)
    {
        if (!manual.TryAdd(id, attempt)) manual[id] = null;
        if (doors.TryGetValue(id, out var entry)) entry.Direct = null;
        orders.Remove(id);
    }

    internal void Forget(EntityId id)
    {
        if (denied.Count != 0) denied.RemoveWhere(d => d.Host == id || d.Guest == id);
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
        door.Flags.HasFlag(PropFlags.Placed) && door.ItemId != 0 && door.Template != Guid.Empty &&
        (Watergate(door) || DoorModel(door.TemplateName));

    private static bool DoorModel(string name) =>
        name is "Prop_Door_Small_Quarters" or "Prop_Door_Large_Quarters"
            or "Prop_Door_Small_Vukah" or "Prop_Door_Large_Vukah"
            or "Prop_Door_Small_Iron" or "Prop_Door_Large_Iron"
            or "Prop_Door_Small_Nation01" or "Prop_Door_Large_Nation01"
            or "Prop_Door_Small_ColdHeights" or "Prop_Door_Pine_silver_Large_ColdHeights_Crafted"
            or "Prop_Door_Small_Wetland_Bamboo" or "Prop_Door_Large_Wetland_Temple"
            or "Prop_Door_Small_GardenFence_a" or "Prop_Door_Ancient_night_unlocked_PLAYER_CRAFTED"
            or "Prop_Door_Large_Ancient" or "Prop_Door_Huge_Ancient_01"
            or "Prop_Door_Round_Roughwood_Crafted" or "Prop_Door_Round_T1_Crafted"
            or "Prop_Door_Round_Ancient_Crafted" or "Prop_Door_Round_Vault_Crafted"
            or "_Prop_Door_HollowHalls_Fence" or "_Prop_Door_HollowHalls_Large" or "_Prop_Door_HollowHalls_Huge" ||
        (name.StartsWith("Prop_Door_Small_", StringComparison.Ordinal) ||
         name.StartsWith("Prop_Door_Large_", StringComparison.Ordinal)) &&
        name.EndsWith("_Crafted", StringComparison.Ordinal) &&
        !name.Contains("Locked", StringComparison.OrdinalIgnoreCase) &&
        !name.Contains("Secret", StringComparison.OrdinalIgnoreCase);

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

    private static bool Allowed(PlacedProp door) =>
        Build.TemplateOf(door.ItemId) == door.Template &&
        AllowedSite(Bases.At(door.Position) != null, World.Has(door.Entity, "LogicGraphNodeConnected"),
            Gameplay.Zones.Count, Gameplay.ProtectedObjects.Count);

    internal static bool Clear(VoxelSightResult sight) => sight.Ok && sight.Visible;

    internal static bool Expected(in Ecs.ServerToggleState toggle, Ecs.DirectionalState direction, long time, bool open,
        Ecs.DirectionalState opened = Ecs.DirectionalState.Back) =>
        toggle.lastChange.value == time && toggle.state == open &&
        direction == (open ? opened : Ecs.DirectionalState.Idle);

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
        ExpireDenied(tick.Step);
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
                foreach (var entry in doors.Values) entry.Stop(tick.Clock);
                return;
            }

            var players = Players.All;
            UpdateBuilders(players);
            var candidates = new HashSet<EntityId>(doors.Keys);
            candidates.UnionWith(manual.Keys);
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
                if (!Ecs.TryGet(id, out Ecs.SelectedTargets targets)) continue;
                var target = Target(targets);
                bool early = target.IsNone;
                if (!early) candidates.Add(target);
                else if (tick.Step % 3 != 0) continue;
                var state = PlayerStates.Read(id);
                if (state?.Check(PlayerStateId.InputContextualAction) != false ||
                    state.Check(PlayerStateId.InputContextualAction_Tap) != false ||
                    state.Check(PlayerStateId.InputContextualAction_Hold) != false ||
                    state.Check(PlayerStateId.ActionInteract) != false ||
                    state.Check(PlayerStateId.ActionInteractHold) != false)
                {
                    if (!early) Manual(target);
                    continue;
                }
                if (PausesOpening(player, state.Check(PlayerStateId.Sneaking))) continue;
                if (!Ecs.TryGet(id, out Ecs.ClientInteractionQuery query) || query.specialInteraction != 0 ||
                    !World.TryGetPosition(id, out var from) || !Finite(from)) continue;
                float speed = 0;
                if (early)
                {
                    if (query.nearestOfferedInteractionOfferId != 0 || !Capabilities.Is("players.aim") ||
                        !Ecs.Supports<Ecs.Velocity>() || !Ecs.TryGet(id, out Ecs.Velocity v) ||
                        player.Aim is not { } aim) continue;
                    var velocity = new Vector2(v.velocity.x, v.velocity.z);
                    target = Approach(from, velocity, new(aim.Direction.X, aim.Direction.Z),
                        static (a, b) => Queries.LineOfSightBetween(a, b, LineOfSight.Doors), Build.Prop);
                    if (target.IsNone) continue;
                    speed = velocity.Length();
                    candidates.Add(target);
                }
                if (HammerFocus(id, Held, HammerTarget) == target) continue;
                if (CanInteract(target, state.Check(PlayerStateId.AbilityCanInteract),
                        state.Check(PlayerStateId.Dead), query) && SamePlayer(player, players))
                    visitors.Add(new(player, from, target, early ? null : query.nearestOfferedInteractionOfferId, speed));
            }
            if (candidates.Count == 0) return;

            List<(EntityId Entity, WorldPosition Position)>? actors = null;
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
                    if (doors.TryGetValue(id, out var missing)) missing.Stop(tick.Clock);
                    continue;
                }

                var entry = Track(door, t.lastChange.value, offer.lastAcceptTime.value);
                var run = entry.Run;
                bool allowed = !offer.isDisabled && offer.isOffered && Allowed(door);
                bool handled = manual.TryGetValue(id, out var attempt);
                var direction = entry.Direct != null && t.state && Ecs.TryGet(id, out Ecs.DirectionalInteraction d)
                    ? d.state : Ecs.DirectionalState.Idle;
                bool safe = entry.Observe(tick.Step, allowed && !handled && (entry.Direct == null || Storage), t.state, t.lastChange.value,
                    offer.lastAcceptTime.value, direction);
                if (safe && direction != Ecs.DirectionalState.Idle)
                    Log.Info($"Tür {id} direkt von NPC {entry.Opener!.Entity} geöffnet bei {tick.Clock}");
                if (allowed && attempt is { } use && !t.state && use.Offer == offer.offerId)
                    entry.Begin(ReadMode(door), use.Resident, use.Offer, tick.Step, checked(tick.Clock * tick.ClockPeriod));
                entry.Changed = t.lastChange.value;
                entry.Accepted = offer.lastAcceptTime.value;
                var owner = entry.Opener;
                bool early = false;
                if (owner != null && !owner.Current(players)) safe = false;
                bool occupied = true;
                if (run.State != Phase.Ready)
                {
                    actors ??= Positions(players);
                    occupied = Occupied(actors, door);
                }
                bool paused = safe && Paused(door, Editable);
                if (safe && !paused && run.State == Phase.Ready && !t.state)
                {
                    var mode = ReadMode(door);
                    if (OpensForPlayers(mode) && Select(visitors, door, offer.offerId, Visible) is { } visitor)
                    {
                        owner = new(visitor.Player.Entity, visitor.Player, Swing: Swing(door, visitor.Position));
                        early = visitor.Offer == null;
                    }
                    if (owner == null && scan && OpensForNpcs(mode) && CanReadResidents)
                        owner = SelectResident(door, roster ??= Survivors.List());
                    if (owner == null && scan && OpensForAnimals(mode) && Animals.CanRead && Ecs.Supports<Ecs.AnimalSaved>())
                        owner = SelectAnimal(door, animals ??= Animals.List());
                }
                var requester = closeRequests.Count != 0 && safe && !occupied && !paused && run.State == Phase.Open
                    ? CloseRequester(Bases.At(door.Position)?.Id.Value, players, door, ReadMode) : EntityId.None;
                if (Plan(entry, tick.Clock, tick.ClockPeriod, safe, t.state, occupied || paused, owner, offer.offerId, early, !requester.IsNone) is { } order)
                {
                    order.Requester = requester;
                    if (!order.Open) order.Actors = actors;
                    orders[id] = order;
                }
                if (run.State == Phase.Ready) doors.Remove(id);
            }
        }
        catch
        {
            orders.Clear();
            foreach (var entry in doors.Values) entry.Stop(tick.Clock);
            throw;
        }
        finally
        {
            manual.Clear();
            closeRequests.Clear();
        }
    }

    private bool SneakEnabled(Player player) => sneak.TryGetValue(player.Entity, out var session) &&
        session == (player.AccountId, player.JoinedStep);

    internal bool ToggleSneak(Player player)
    {
        bool enable = !SneakEnabled(player);
        if (enable) sneak[player.Entity] = (player.AccountId, player.JoinedStep);
        else sneak.Remove(player.Entity);
        return enable;
    }

    internal bool PausesOpening(Player player, bool? sneaking) => sneaking != false && SneakEnabled(player);

    internal EntityId HammerFocus(EntityId id, Func<EntityId, string?> held, Func<EntityId, EntityId> target) =>
        builders.TryGetValue(id, out var b) ? b.LastTarget ?? EntityId.None :
            Hammer(held(id)) ? target(id) : EntityId.None;

    internal bool Paused(PlacedProp door, Func<Player, PlacedProp, bool> editable)
    {
        foreach (var b in builders.Values)
            if (b.LastTarget == door.Entity && editable(b.Player, door)) return true;
        return false;
    }

    internal virtual Guid? CurrentSite(Player player) =>
        Bases.Available && Bases.MayBuildAvailable && World.TryGetPosition(player.Entity, out var position) &&
        Finite(position) && Bases.At(position) is { } site && site.Id.Value != Guid.Empty &&
        MayManage(Bases.MayBuild(player, site).Answer) ? site.Id.Value : null;

    internal bool RequestClose(Player player)
    {
        if (CurrentSite(player) is not { } site) return false;
        closeRequests[site] = player;
        return true;
    }

    internal EntityId CloseRequester(Guid? site, IReadOnlyList<Player> players, PlacedProp door, Func<PlacedProp, Mode> mode) =>
        site is { } id && id != Guid.Empty && closeRequests.TryGetValue(id, out var player) &&
        BuilderRights(player, players) && CurrentSite(player) == id && mode(door) != Mode.Manual
            ? player.Entity : EntityId.None;

    internal Order? Plan(Entry entry, uint clock, long period, bool safe, bool open, bool occupied, Opener? owner, uint offer, bool early, bool immediate = false)
    {
        var run = entry.Run;
        var action = run.Plan(clock, safe, open || (dry && run.State == Phase.Open),
            owner != null && run.State == Phase.Ready, occupied, immediate ? 0 : delayTicks);
        if (run.State == Phase.Stopped)
        {
            entry.Opener = null;
            entry.Direction = null;
        }
        if (action == null || owner == null) return null;
        return new(entry, owner, offer, action.Value, checked(clock * period), early);
    }

    internal record struct Visitor(Player Player, WorldPosition Position, EntityId Target, uint? Offer, float Speed = 0);

    private double HugeRange(float speed) => Math.Clamp(speed * 1.2, settings.LargeOpenRadius, settings.HugeOpenRadius);

    private double Range(string name, Visitor visitor) =>
        name is "_Prop_Door_HollowHalls_Huge" or "Prop_Door_Huge_Ancient_01"
            ? visitor.Offer == null ? HugeRange(visitor.Speed) : settings.LargeOpenRadius
            : name.Contains("_Large_", StringComparison.Ordinal) || name == "_Prop_Door_HollowHalls_Large"
                ? settings.LargeOpenRadius : settings.OpenRadius;

    internal static Ecs.DirectionalState Swing(PlacedProp door, WorldPosition from)
    {
        var normal = Vector3.Transform(Vector3.UnitZ, door.Rotation);
        double side = (from.X - door.Position.X) * normal.X + (from.Z - door.Position.Z) * normal.Z;
        return side > 0 ? Ecs.DirectionalState.Front : Ecs.DirectionalState.Back;
    }

    internal EntityId Approach(WorldPosition from, Vector2 velocity, Vector2 look,
        Func<WorldPosition, WorldPosition, VoxelSightResult> ray, Func<EntityId, PlacedProp?>? prop = null)
    {
        if (velocity.LengthSquared() < 1 || look.LengthSquared() < 0.04f) return EntityId.None;
        var path = Vector2.Normalize(velocity);
        var view = Vector2.Normalize(look);
        if (!(Vector2.Dot(path, view) >= 0.94f)) return EntityId.None;

        var chest = new WorldPosition(from.X, from.Y + 1, from.Z);
        double reach = HugeRange(velocity.Length());
        EntityId Hit(Vector2 dir)
        {
            var result = ray(chest, new(chest.X + reach * dir.X, chest.Y, chest.Z + reach * dir.Y));
            if (result.Visible || result.Door is not { State: DoorOpenState.Closed } door) return EntityId.None;
            if (result.Ok) return door.Door;
            if (result.Reason != "DoorShapeUnknown" ||
                prop?.Invoke(door.Door) is not { TemplateName: "Prop_Door_Large_Iron" or "Prop_Door_Small_GardenFence_a" } gate ||
                gate.Entity != door.Door) return EntityId.None;

            var normal = Vector3.Transform(Vector3.UnitZ, gate.Rotation);
            double x = gate.Position.X - from.X, z = gate.Position.Z - from.Z;
            return Math.Abs(dir.X * normal.X + dir.Y * normal.Z) >= 0.7 &&
                x * dir.X + z * dir.Y > 0 && Math.Abs(x * dir.Y - z * dir.X) <= 0.5
                ? door.Door : EntityId.None;
        }
        var target = Hit(path);
        return !target.IsNone && Hit(view) == target ? target : EntityId.None;
    }

    internal static bool StillTargeted(EntityId door, EntityId target, uint offered, uint selected, bool early) =>
        Matches(door, target, offered, selected) || early && !door.IsNone && target.IsNone && selected == 0;

    internal Visitor? Select(List<Visitor> visitors, PlacedProp door, uint offer, Func<EntityId, EntityId, bool> visible)
    {
        foreach (var v in visitors)
            if (Matches(door.Entity, v.Target, offer, v.Offer ?? offer) && Inside(v.Position, door.Position, Range(door.TemplateName, v)) &&
                visible(v.Player.Entity, door.Entity)) return v;
        return null;
    }

    private static bool Visible(EntityId player, EntityId door) =>
        Capabilities.Is("queries.line_of_sight") && Clear(Queries.VoxelLineOfSight(player, door, new VoxelSightOptions { SeeDoors = true }));

    private static List<(EntityId Entity, WorldPosition Position)> Positions(IReadOnlyList<Player> players)
    {
        var actors = World.Find("Actor");
        var positions = new List<(EntityId, WorldPosition)>(actors.Count);
        foreach (var p in players)
            if (p.InGame && !actors.Contains(p.Entity)) return [];
        foreach (var actor in actors)
        {
            if (!World.TryGetPosition(actor, out var position) || !Finite(position)) return [];
            positions.Add((actor, position));
        }
        return positions;
    }

    internal bool Occupied(List<(EntityId Entity, WorldPosition Position)> actors, PlacedProp door) =>
        actors.Count == 0 || actors.Any(p => p.Entity != door.Entity && Inside(p.Position, door.Position, settings.CloseRadius));

    private static WorldPosition Position(in Ecs.CurrentTransform transform)
    {
        var p = transform.transform.position;
        return new(p.x / 4294967296d, p.y / 4294967296d, p.z / 4294967296d);
    }

    internal bool CanWrite(EcsProgramContext c, Order job, WorldPosition position,
        Func<EcsProgramContext, EntityId, WorldPosition?> read)
    {
        var door = job.Entry.Door;
        if (position != door.Position) return false;
        if (job.Open) return true;
        if (job.Actors is not { Count: > 0 } actors) return false;
        bool confirmed = job.Requester.IsNone;
        foreach (var actor in actors)
        {
            if (actor.Entity == door.Entity) continue;
            if (read(c, actor.Entity) is not { } current || !Finite(current) ||
                Inside(current, door.Position, settings.CloseRadius)) return false;
            // Basisrechte sind nur im Pre lesbar. Bei einem Ortswechsel gilt der Auftrag nicht mehr.
            if (actor.Entity == job.Requester) confirmed = current == actor.Position;
        }
        return confirmed;
    }

    private void Apply(EcsProgramContext c)
    {
        if (!orders.TryGetValue(c.Entity, out var job) || job.Applied ||
            !c.TryGetWritable(out Ecs.ServerToggleState t) || !c.TryGetWritable(out Ecs.DirectionalInteraction d) ||
            !c.TryGet(out Ecs.InteractionOfferRuntime o) || !c.TryGet(out Ecs.CurrentTransform transform) ||
            o.isDisabled || !o.isOffered || o.lastAcceptTime.value != job.Entry.Accepted || o.offerId != job.Offer ||
            !Expected(t, d.state, job.Entry.Changed, !job.Open && (!dry || job.Entry.Direction != null), job.Direction)) return;
        if (!CanWrite(c, job, Position(transform), static (ctx, id) =>
                ctx.TryGetOther(id, out Ecs.CurrentTransform current) ? Position(current) : null)) return;
        if (job.Owner.Animal is { } animal)
        {
            if (!c.TryGetOther(job.Owner.Entity, out Ecs.AnimalSaved saved) ||
                animal.Home != new WorldPosition(saved.spawnPosition.x, saved.spawnPosition.y, saved.spawnPosition.z)) return;
        }
        else if (job.Owner.Player == null && (!c.TryGetOther(job.Owner.Entity, out Ecs.ActiveNpcStateSaved npc) ||
            !npc.spawnPosition.Equals(job.Owner.Body.spawnPosition))) return;
        if (job.Open && job.Owner.Player != null && (!c.TryGetOther(job.Owner.Entity, out Ecs.SelectedTargets targets) ||
            !c.TryGetOther(job.Owner.Entity, out Ecs.ClientInteractionQuery query) || query.specialInteraction != 0 ||
            !StillTargeted(c.Entity, Target(targets), o.offerId, query.nearestOfferedInteractionOfferId, job.Early))) return;
        if (!dry)
        {
            t.state = job.Open;
            t.lastChange.value = job.Stamp;
            var original = d;
            d.state = job.Open ? job.Direction : Ecs.DirectionalState.Idle;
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
                Expected(t, d.state, dry ? entry.Changed : job.Stamp, dry ? entry.Direction != null : job.Open, job.Direction);
            entry.Run.Confirm(tick.Clock, verified, job.Open);
            entry.Opener = verified && job.Open ? job.Owner : null;
            entry.Direction = null;
            if (verified && !dry) entry.Changed = job.Stamp;
            Log.Info($"Tür {id}, Figur {job.Owner.Entity}, Angebot {job.Offer}: {(!verified ? "ungeklärt" : dry ? "würde" : "bestätigt")} {(job.Open ? "öffnen" : "schließen")} bei {tick.Clock}");
        }
        orders.Clear();
    }
}
