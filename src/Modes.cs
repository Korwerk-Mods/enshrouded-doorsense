using Kiln;
using System.Numerics;

namespace Korwerk.DoorSense;

internal sealed record Setting(Mode Mode, Guid Template, uint Item, WorldPosition Position, Quaternion Rotation, Guid Base, long? Spawn, Guid Generation)
{
    internal static Setting For(PlacedProp door, Guid home, Mode mode, long? spawn = null, Guid generation = default) =>
        new(mode, door.Template, door.ItemId, door.Position, door.Rotation, home, spawn, generation);

    internal bool Fits(PlacedProp door, Guid home, long? spawn = null, Guid generation = default) =>
        home != Guid.Empty && Enum.IsDefined(Mode) && (spawn == null || spawn == Spawn) &&
        this == For(door, home, Mode, Spawn, generation);
}

public partial class DoorSense
{
    private const string Key = "mode_v1";
    private static bool Storage => Saves.WorldDataReady && EntityData.Available;
    private const string HistoryKey = "door_history";
    internal sealed record History(uint Revision, Guid Generation)
    {
        internal Guid AtLoad(uint revision, DataMatch match) =>
            match == DataMatch.Older || Revision != revision ? Guid.NewGuid() : Generation;
    }

    private Guid? generation;
    private Guid Generation => generation ??= LoadGeneration(Saves.Status?.Revision ?? 0, WorldData.Loaded);
    private uint lastScan;

    internal static bool OpensForPlayers(Mode mode) => mode is Mode.Players or Mode.All or Mode.Barn or Mode.Animals;
    internal static bool OpensForNpcs(Mode mode) => mode is Mode.Survivors or Mode.All or Mode.Animals;
    internal static bool OpensForAnimals(Mode mode) => mode is Mode.Barn or Mode.Animals;

    internal static Mode Next(Mode mode) => mode switch
    {
        Mode.Manual => Mode.Players,
        Mode.Players => Mode.All,
        Mode.All => Mode.Barn,
        Mode.Barn => Mode.Animals,
        _ => Mode.Manual
    };

    private Guid LoadGeneration(uint revision, DataMatch match)
    {
        if (!Saves.Available || !Saves.WorldDataReady) return Guid.NewGuid();
        var history = WorldData.TryGet<History>(HistoryKey, out var saved) ? saved : new(revision, Guid.Empty);
        var current = history.AtLoad(revision, match);
        if (current != history.Generation) WorldData.Set(HistoryKey, new History(revision, current));
        return current;
    }

    private static long? Born(EntityId id) =>
        Ecs.TryGet(id, out Ecs.SpawnTime stamp) ? stamp.spawnTime.value : null;

    internal static bool Watergate(PlacedProp door) =>
        door.TemplateName is "Prop_Door_Small_Watergate" or "Prop_Door_Small_Watergate_02";

    internal static Mode DefaultMode(PlacedProp door) => Watergate(door) ? Mode.Manual : Mode.Players;

    private Mode ReadMode(PlacedProp door)
    {
        if (!Storage || !Bases.Available) return Mode.Manual;
        if (!EntityData.TryGet<Setting>(door.Entity, Key, out var saved)) return DefaultMode(door);
        // Kiln ordnet nach Nähe zu. Eine neu erzeugte Tür darf dabei keinen alten Modus erben.
        if (Bases.At(door.Position) is not { } site) return Mode.Manual;
        var spawn = Born(door.Entity);
        if (spawn == null && World.Has(door.Entity, "SpawnTime")) return Mode.Manual;
        if (!saved.Fits(door, site.Id.Value, spawn, Generation))
        {
            if (!dry) EntityData.Remove(door.Entity, Key);
            return DefaultMode(door);
        }
        return saved.Mode;
    }

    internal sealed record Opener(EntityId Entity, Player? Player, uint Npc = 0, Ecs.ActiveNpcStateSaved Body = default,
        AnimalInfo? Animal = null, Ecs.DirectionalState Swing = Ecs.DirectionalState.Back)
    {
        internal bool Current(IReadOnlyList<Player> players) => Player != null ? SamePlayer(Player, players) :
            Animal != null ? Animals.CanRead && Animals.Find(Entity) is { } current &&
                current.Template == Animal.Template && current.Home == Animal.Home :
            Npc != 0 && Villagers.Of(Entity)?.NpcId == Npc;
    }

    internal static bool LocalAnimal(AnimalInfo animal, Guid site, Guid? home) =>
        !animal.Entity.IsNone && animal.Kind is not (AnimalKind.Unknown or AnimalKind.None) &&
        animal.Template is { } template && template != Guid.Empty && animal.Home is { } at && Finite(at) &&
        site != Guid.Empty && site == home;

    internal bool ResidentNear(WorldPosition position, PlacedProp door) => Inside(position, door.Position, settings.ResidentOpenRadius);

    private Opener? SelectAnimal(PlacedProp door, IReadOnlyList<AnimalInfo> animals)
    {
        if (Bases.At(door.Position) is not { } site) return null;
        foreach (var animal in animals)
            if (animal.Home is { } home && Finite(home) &&
                World.TryGetPosition(animal.Entity, out var pos) && ResidentNear(pos, door) &&
                LocalAnimal(animal, site.Id.Value, Bases.At(home)?.Id.Value) && Visible(animal.Entity, door.Entity))
                return new(animal.Entity, null, Animal: animal);
        return null;
    }

    internal static bool Resident(SurvivorInfo npc, Guid home, uint activeId) =>
        npc.Unlocked && !npc.Entity.IsNone && activeId != 0 && npc.Id.Value == activeId &&
        home != Guid.Empty && npc.BaseId == home;

    private static bool CanReadResidents => Capabilities.Is(Survivors.ReadCapability) &&
        Villagers.Available && Ecs.Supports<Ecs.ActiveNpcStateSaved>();

    private Opener? SelectResident(PlacedProp door, IReadOnlyList<SurvivorInfo> roster, EntityId? guest = null)
    {
        if (Bases.At(door.Position) is not { } site) return null;
        foreach (var npc in roster)
            if (!npc.Entity.IsNone && npc.Unlocked && npc.BaseId == site.Id.Value &&
                (guest != null ? npc.Entity == guest :
                    World.TryGetPosition(npc.Entity, out var pos) && ResidentNear(pos, door) && Visible(npc.Entity, door.Entity)) &&
                Villagers.Of(npc.Entity) is { } villager && Resident(npc, site.Id.Value, villager.NpcId) &&
                Ecs.TryGet(npc.Entity, out Ecs.ActiveNpcStateSaved body))
                return new(npc.Entity, null, npc.Id.Value, body);
        return null;
    }
}
