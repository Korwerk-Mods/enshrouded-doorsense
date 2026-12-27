using Kiln;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using Xunit;

namespace Korwerk.DoorSense;

public class ModeTests
{
    private static readonly Guid Home = Guid.NewGuid();
    private static readonly Player Builder = new() { Entity = new(3), AccountId = 3, State = PlayerState.InGame,
        Permissions = PlayerPermissions.EditBase, PermissionsKnown = true };
    internal static readonly PlacedProp Door = new(new(101), Guid.NewGuid(),
        "Prop_Door_Small_Wood_buildingset_Crafted", new(10, 0, 0), Quaternion.Identity,
        Vector3.One, 42, TemplateKind.Prop, PropFlags.Placed);

    private static readonly DoorSense.Opener Smith = new(new(1029), null, 7);

    [Theory]
    [InlineData("all", Ecs.DirectionalState.Front)]
    [InlineData("animals", Ecs.DirectionalState.Back)]
    [InlineData("survivors", Ecs.DirectionalState.Back)]
    public void DirectResidentOpeningWaitsForClearPassage(string command, Ecs.DirectionalState direction)
    {
        Assert.True(DoorSense.ParsePreset(command, out var mode));
        var mod = new DoorSense();
        var entry = mod.Track(Door, 12, 12);
        entry.Begin(mode!.Value, Smith, 916, 60823, 1065066687968);
        Assert.Null(entry.Run.Plan(1, false, false, false, true));
        Assert.True(entry.Direct!.Accept(Smith.Entity, 916, 60824, true));
        Assert.False(entry.Observe(60824, true, false, 12, 1065066687968, Ecs.DirectionalState.Idle));
        Assert.Null(entry.Opener);
        Assert.True(entry.Observe(60854, true, true, 1065066687968, 1065066687968, direction));
        Assert.Same(Smith, entry.Opener);
        Assert.Null(entry.Direct);
        Assert.Equal(Phase.Open, entry.Run.State);
        Ecs.ServerToggleState t = new() { state = true };
        t.lastChange.value = 1065066687968;
        Assert.True(DoorSense.Expected(t, direction, 1065066687968, true, entry.Direction!.Value));
        Assert.False(DoorSense.Expected(t, Ecs.DirectionalState.Idle, 1065066687968, true, entry.Direction.Value));
        Assert.Null(entry.Run.Plan(32, true, true, false, true));
        Assert.Null(entry.Run.Plan(100, true, true, false, false));
        Assert.Null(entry.Run.Plan(159, true, true, false, false));
        Assert.False(entry.Run.Plan(160, true, true, false, false));
    }

    [Fact]
    public void MissingOrConflictingEvidenceNeverAdoptsAnOpening()
    {
        var mod = new DoorSense();
        var entry = mod.Track(Door, 12, 12);
        entry.Begin(Mode.Manual, Smith, 7, 100, 25);
        entry.Begin(Mode.Players, Smith, 7, 100, 25);
        entry.Begin(Mode.Barn, Smith, 7, 100, 25);
        entry.Begin(Mode.All, new(Builder.Entity, Builder), 7, 100, 25);
        entry.Begin(Mode.All, Smith, 7, 100, 12);
        Assert.Null(entry.Direct);
        foreach (var (guest, offer, step, accepted) in new (EntityId, uint, ulong, bool)[] {
            (Builder.Entity, 7, 101, true), (Smith.Entity, 8, 101, true),
            (Smith.Entity, 7, 102, true), (Smith.Entity, 7, 101, false) })
        {
            entry.Begin(Mode.All, Smith, 7, 100, 25);
            Assert.False(entry.Direct!.Accept(guest, offer, step, accepted));
            Assert.False(entry.Observe(131, true, true, 25, 25, Ecs.DirectionalState.Front));
            Assert.Null(entry.Opener);
        }
        foreach (var (step, safe, changed, accepted, direction) in new (ulong, bool, long, long, Ecs.DirectionalState)[] {
            (161, true, 25, 25, Ecs.DirectionalState.Front), (131, false, 25, 25, Ecs.DirectionalState.Back),
            (131, true, 26, 25, Ecs.DirectionalState.Back), (131, true, 25, 26, Ecs.DirectionalState.Back),
            (131, true, 25, 25, Ecs.DirectionalState.Idle) })
        {
            entry.Begin(Mode.All, Smith, 7, 100, 25);
            Assert.True(entry.Direct!.Accept(Smith.Entity, 7, 101, true));
            Assert.False(entry.Observe(step, safe, true, changed, accepted, direction));
            Assert.Null(entry.Direct);
            Assert.Null(entry.Opener);
        }
        entry.Begin(Mode.All, Smith, 7, 100, 25);
        mod.Manual(Door.Entity);
        Assert.Null(entry.Direct);
        entry.Begin(Mode.All, Smith, 7, 100, 25);
        mod.ModeChanged(Door.Entity, Mode.Manual);
        entry = mod.Track(Door, 12, 12);
        Assert.Null(entry.Direct);
        entry.Begin(Mode.All, Smith, 7, 100, 25);
        Assert.True(entry.Direct!.Accept(Smith.Entity, 7, 101, true));
        Assert.True(entry.Observe(131, true, true, 25, 25, Ecs.DirectionalState.Front));
        mod.ModeChanged(Door.Entity, Mode.Manual);
        Assert.Null(mod.Track(Door, 25, 25).Opener);
    }

    [Fact]
    public void OnlyOneUncontestedResidentAttemptCanBeTracked()
    {
        var mod = new DoorSense();
        void Resident() => mod.ResidentAttempt(Door.Entity, Smith, 7, 100, Mode.All, false);
        void Other() => mod.Manual(Door.Entity);

        Resident();
        Assert.Equal((Smith, 7u), mod.manual[Door.Entity]);
        Other();
        Assert.Null(mod.manual[Door.Entity]);
        mod.manual.Clear();
        Other();
        Assert.Null(mod.manual[Door.Entity]);
        Resident();
        Assert.Null(mod.manual[Door.Entity]);
    }

    [Fact]
    public void NativeAttemptExcludesPlayersAndArtificialOrCanceledEvents()
    {
        Assert.True(DoorSense.NativeAttempt(false, false, false));
        Assert.False(DoorSense.NativeAttempt(true, false, false));
        Assert.False(DoorSense.NativeAttempt(false, true, false));
        Assert.False(DoorSense.NativeAttempt(false, false, true));
    }

    [Fact]
    public void OnlyTheConfirmedClosedCraftedDoorCanBeBlocked()
    {
        DoorStateResult closed = new(Door.Entity, DoorOpenState.Closed, null);
        Assert.True(DoorSense.ClosedDoor(Door, closed, false));
        Assert.False(DoorSense.ClosedDoor(Door, closed with { Door = new(102) }, false));
        Assert.False(DoorSense.ClosedDoor(Door, closed with { State = DoorOpenState.Unknown, Reason = "StateUnreadable" }, false));
        Assert.False(DoorSense.ClosedDoor(Door, closed with { State = DoorOpenState.Open }, true));
        Assert.False(DoorSense.ClosedDoor(Door, closed, true));
        Assert.False(DoorSense.ClosedDoor(Door with { TemplateName = "Prop_Door_Small_Secret_Crafted" }, closed, false));
        Assert.False(DoorSense.ClosedDoor(Door with { TemplateName = "Door_Collision_Small_Wooden" }, closed, false));
    }

    [Theory]
    [InlineData("players", true, false)]
    [InlineData("barn", true, false)]
    [InlineData("manual", false, false)]
    [InlineData("all", false, true)]
    [InlineData("animals", false, true)]
    [InlineData("survivors", false, true)]
    public void DirectAccessObeysTheDoorMode(string command, bool blocked, bool track)
    {
        Assert.True(DoorSense.ParsePreset(command, out var mode));
        var mod = new DoorSense();
        Assert.Equal(blocked, mod.ResidentAttempt(Door.Entity, Smith, 7, 100, mode!.Value, false));
        Assert.Equal(!blocked, mod.manual.ContainsKey(Door.Entity));
        Assert.Equal(track, mod.manual.GetValueOrDefault(Door.Entity).HasValue);
        Assert.False(mod.ResidentAttempt(Door.Entity, Smith, 7, 100, mode.Value, true));
    }

    [Fact]
    public void OnlyOurOwnDeclineLeavesPlayerAutomationAlone()
    {
        var mod = new DoorSense();
        void Block() => Assert.True(mod.ResidentAttempt(Door.Entity, Smith, 7, 100, Mode.Players, false));
        void Reply() => mod.Result(Door.Entity, Smith.Entity, 7, 101, false);
        Block();
        mod.ExpireDenied(100);
        Reply();
        Assert.Empty(mod.manual);
        Reply();
        Assert.True(mod.manual.Remove(Door.Entity));
        Block();
        mod.ExpireDenied(101);
        Reply();
        Assert.True(mod.manual.Remove(Door.Entity));
        Block();
        mod.Forget(Door.Entity);
        Reply();
        Assert.True(mod.manual.ContainsKey(Door.Entity));
    }

    [Theory]
    [InlineData(101, 1029, 7, 101, true)]
    [InlineData(101, 1029, 7, 102, false)]
    [InlineData(101, 1029, 8, 101, false)]
    [InlineData(101, 3, 7, 101, false)]
    [InlineData(102, 1029, 7, 101, false)]
    public void OtherResultsStillCountAsManual(uint host, uint guest, uint offer, ulong step, bool accepted)
    {
        var mod = new DoorSense();
        Assert.True(mod.ResidentAttempt(Door.Entity, Smith, 7, 100, Mode.Barn, false));
        mod.Result(new(host), new(guest), offer, step, accepted);
        Assert.True(mod.manual.ContainsKey(new(host)));
    }

    [Theory]
    [InlineData("players", true, false, false)]
    [InlineData("all", true, true, false)]
    [InlineData("barn", true, false, true)]
    [InlineData("animals", true, true, true)]
    [InlineData("survivors", false, true, false)]
    [InlineData("manual", false, false, false)]
    public void BuildSelectionControlsTriggers(string command, bool players, bool survivors, bool animals)
    {
        Assert.True(DoorSense.ParsePreset(command, out var mode));
        Assert.Equal(players, DoorSense.OpensForPlayers(mode!.Value));
        Assert.Equal(survivors, DoorSense.OpensForNpcs(mode.Value));
        Assert.Equal(animals, DoorSense.OpensForAnimals(mode.Value));
    }

    [Fact]
    public void ClearAndInvalidSelectionAreDifferent()
    {
        Assert.True(DoorSense.ParsePreset("off", out var off));
        Assert.Null(off);
        Assert.False(DoorSense.ParsePreset("1", out _));
        Assert.False(DoorSense.ParsePreset(null, out _));
        Assert.False(DoorSense.ParsePreset("wild", out _));
        Assert.False(DoorSense.OpensForPlayers((Mode)99));
        Assert.False(DoorSense.OpensForNpcs((Mode)99));
        Assert.False(DoorSense.OpensForAnimals((Mode)99));
    }

    [Fact]
    public void OnlyTheLiveResidentOfThisBaseCanTrigger()
    {
        var smith = new SurvivorInfo(new(4), "Smith", true, default, new(5), default, Home, default);
        Assert.True(DoorSense.Resident(smith, Home, 4));
        Assert.False(DoorSense.Resident(smith with { Unlocked = false }, Home, 4));
        Assert.False(DoorSense.Resident(smith with { Entity = default }, Home, 4));
        Assert.False(DoorSense.Resident(smith with { BaseId = null }, Home, 4));
        Assert.False(DoorSense.Resident(smith with { Id = default }, Home, 0));
        Assert.False(DoorSense.Resident(smith, Guid.NewGuid(), 4));
        Assert.False(DoorSense.Resident(smith, Home, 5));
    }

    [Fact]
    public void APlayerWhoWalkedOnCanFinishTheConfirmedPassageAfterLosingSight()
    {
        var entry = new DoorSense.Entry(Door, 0, 0);
        Assert.True(entry.Run.Plan(1, true, false, true, true));
        entry.Run.Confirm(1, true, true);
        entry.Opener = new(Builder.Entity, Builder);
        Assert.True(entry.Opener.Current([Builder]));
        Assert.False(entry.Opener.Current([]));
        Assert.False((Smith with { Npc = 0 }).Current([]));
        var mod = new DoorSense();
        Assert.Null(mod.Plan(entry, 2, 10, true, true, false, entry.Opener, 7, false));
        var order = mod.Plan(entry, 62, 10, true, true, false, entry.Opener, 7, false);
        Assert.NotNull(order);
        Assert.False(order.Open);
        Assert.Same(entry, order.Entry);
        Assert.Equal(Builder, order.Owner.Player);
        Assert.Equal(620, order.Stamp);
    }

    [Fact]
    public void OnlyAnIdentifiedCurrentBuilderCanEdit()
    {
        var p = new Player { Entity = new(3), AccountId = 3, State = PlayerState.InGame,
            Permissions = PlayerPermissions.EditBase, PermissionsKnown = true };
        Assert.True(DoorSense.BuilderRights(p, [p]));
        var guest = p with { Permissions = PlayerPermissions.AccessInventories };
        Assert.False(DoorSense.BuilderRights(guest, [guest]));
        Assert.False(DoorSense.BuilderRights(p, [guest]));
        Assert.False(DoorSense.BuilderRights(p, [p with { JoinedStep = 12 }]));
        Assert.False(DoorSense.BuilderRights(p, []));
        Assert.False(DoorSense.BuilderRights(p, [p, p]));
    }

    [Fact]
    public void OnlyTheObservedDoorMatchesAnUnexpiredHammerChoice()
    {
        var c = new DoorSense.Choice(Door, true, 100, 8);
        Assert.True(DoorSense.ValidChoice(c, 8, 99, true, Door.Entity));
        Assert.False(DoorSense.ValidChoice(c, 8, 100, true, Door.Entity));
        Assert.False(DoorSense.ValidChoice(c, 9, 90, true, Door.Entity));
        Assert.False(DoorSense.ValidChoice(c, 8, 90, false, Door.Entity));
        Assert.False(DoorSense.ValidChoice(c, 8, 90, true, new(102)));
        Assert.True(DoorSense.ValidChoice(c with { Hammer = false }, 8, 90, false, default));
    }

    [Fact]
    public void HammerDoesNotRepeatTheSamePromptWithinFiveSeconds()
    {
        var prompt = new DoorSense.Choice(Door, true, 30000, 1);
        Assert.True(DoorSense.Repeat(prompt, Door, 4999));
        Assert.False(DoorSense.Repeat(prompt, Door, 5000));
        Assert.False(DoorSense.Repeat(prompt, Door with { Entity = new(23) }, 100));
        Assert.False(DoorSense.Repeat(prompt with { Hammer = false }, Door, 100));
        Assert.False(DoorSense.Repeat(null, Door, 100));
    }

    [Fact]
    public void ConflictingDismantleTargetsAreRejected()
    {
        Ecs.SelectedTargets targets = default;
        targets.targets[(int)Ecs.TargetType.Dismantle].targetEntityId.id = 101;
        Assert.Equal(Door.Entity, DoorSense.Aimed(targets));
        targets.targets[(int)Ecs.TargetType.DismantleFallback].targetEntityId.id = 102;
        Assert.True(DoorSense.Aimed(targets).IsNone);
        Assert.True(DoorSense.Hammer("Tool_Quickbuilder_Hammer"));
        Assert.True(DoorSense.Hammer("Tool_Quickbuilder_Hammer_Improved"));
        Assert.False(DoorSense.Hammer("Weapon_Hammer"));
        Assert.False(DoorSense.Hammer(null));
        Assert.True(DoorSense.Building("Prop_Decoration_T2_Door_Fine_HardWood"));
        Assert.False(DoorSense.Building("Sword"));
        Assert.False(DoorSense.Building(null));
    }

    [Fact]
    public void OnlyMatchingLinksOnADoorColliderReferToTheDoor()
    {
        EntityId part = new(1045), door = new(1033);
        const string collider = "Door_Collision_Small_Wooden";
        Assert.Equal(door, DoorSense.ResolvePart(part, collider, door, door));
        Assert.Equal(part, DoorSense.ResolvePart(part, collider, door, new(1031)));
        Assert.Equal(part, DoorSense.ResolvePart(part, collider, default, default));
        Assert.Equal(part, DoorSense.ResolvePart(part, null, door, door));
        Assert.Equal(part, DoorSense.ResolvePart(part, "Prop_Wall", door, door));
        Assert.Equal(door, DoorSense.ResolvePart(door, Door.TemplateName, part, part));
    }

    [Fact]
    public void HintCarriesOnlyTheDoorPositionAndUsesTheCurrentKey()
    {
        var writer = new NetWriter();
        new DoorHint(new(3748.25, 843.5, 1414)).Encode(writer);
        Assert.Equal(24, writer.WrittenSpan.Length);
        var reader = new NetReader(writer.WrittenSpan);
        Assert.Equal(new WorldPosition(3748.25, 843.5, 1414), DoorHint.Decode(ref reader).Position);
        Assert.Equal(new[] { "Strg", "F7" }, DoorHint.Keys("Ctrl+F7", "de-de"));
        Assert.Equal(new[] { "F10" }, DoorHint.Keys("F10", "de-de"));
        Assert.Equal(new[] { "Ctrl", "R" }, DoorHint.Keys("Ctrl+R", "en-us"));
        Assert.Throws<System.IO.InvalidDataException>(() =>
        {
            var invalid = new NetWriter().Position(new(0, double.NaN, 0));
            var r = new NetReader(invalid.WrittenSpan);
            DoorHint.Decode(ref r);
        });
    }

    [Fact]
    public void ChangingModeAfterManualCloseStillRequiresAnEmptyThreshold()
    {
        var mod = new DoorSense();
        var run = mod.Track(Door, 0, 0).Run;
        Assert.True(run.Plan(1, true, false, true, true));
        run.Confirm(1, true, true);
        Assert.Null(run.Plan(2, false, false, false, true));
        Assert.Equal(Phase.Stopped, run.State);

        mod.ModeChanged(Door.Entity, Mode.All);
        var current = mod.Track(Door, 2, 0).Run;
        Assert.Null(current.Plan(3, true, false, true, true));
        Assert.Null(current.Plan(4, true, false, false, false));
        Assert.True(current.Plan(5, true, false, true, true));
    }

    [Fact]
    public void ChangingModeLetsAnAutomaticPassageFinish()
    {
        var mod = new DoorSense();
        var run = mod.Track(Door, 0, 0).Run;
        Assert.True(run.Plan(1, true, false, true, false));
        run.Confirm(1, true, true);
        mod.ModeChanged(Door.Entity, Mode.All);
        var current = mod.Track(Door, 1, 0).Run;
        Assert.Null(current.Plan(2, true, true, false, true));
        Assert.Null(current.Plan(3, true, true, false, false));
        Assert.False(current.Plan(63, true, true, false, false));
        mod.Forget(Door.Entity);
        Assert.Equal(Phase.Ready, mod.Track(Door, 0, 0).Run.State);
    }

    [Fact]
    public void QuickSelectionSkipsNpcOnlyAndPreservesSavedModes()
    {
        Assert.Equal(Mode.Players, DoorSense.Next(Mode.Manual));
        Assert.Equal(Mode.All, DoorSense.Next(Mode.Players));
        Assert.Equal(Mode.Barn, DoorSense.Next(Mode.All));
        Assert.Equal(Mode.Animals, DoorSense.Next(Mode.Barn));
        Assert.Equal(Mode.Manual, DoorSense.Next(Mode.Animals));
        Assert.Equal(Mode.Manual, DoorSense.Next(Mode.Survivors));
        Assert.Equal(1, (int)Mode.All);
        Assert.Equal(3, (int)Mode.Manual);
    }

    [Fact]
    public void OnlyRecognizedAnimalsWithAHomeInThisBaseQualify()
    {
        var goat = new AnimalInfo { DisplayName = "Goat", Entity = new(7), Kind = AnimalKind.Goat, Template = Guid.NewGuid(), Home = new(1, 2, 3) };
        Assert.True(DoorSense.LocalAnimal(goat, Home, Home));
        Assert.False(DoorSense.LocalAnimal(goat, Home, null));
        Assert.False(DoorSense.LocalAnimal(goat, Home, Guid.NewGuid()));
        Assert.False(DoorSense.LocalAnimal(goat, Guid.Empty, Guid.Empty));
        Assert.False(DoorSense.LocalAnimal(goat with { Home = null }, Home, Home));
        Assert.False(DoorSense.LocalAnimal(goat with { Home = new(double.NaN, 0, 0) }, Home, Home));
        Assert.False(DoorSense.LocalAnimal(goat with { Kind = AnimalKind.Unknown }, Home, Home));
        Assert.False(DoorSense.LocalAnimal(goat with { Kind = AnimalKind.None }, Home, Home));
        Assert.False(DoorSense.LocalAnimal(goat with { Template = null }, Home, Home));
        Assert.False(DoorSense.LocalAnimal(goat with { Template = Guid.Empty }, Home, Home));
        Assert.False(DoorSense.LocalAnimal(goat with { Entity = default }, Home, Home));
    }

    [Fact]
    public void DuplicateRequestsCannotReplaceThePendingChoice()
    {
        long until = 0;
        Assert.True(DoorMenu.BeginRequest(ref until, 100));
        Assert.False(DoorMenu.BeginRequest(ref until, 101));
        Assert.False(DoorMenu.BeginRequest(ref until, 3099));
        var old = new DoorMenu(0, null, null, until);
        Assert.True(DoorMenu.BeginRequest(ref until, 3100));
        var current = new DoorMenu(9, Mode.Manual, null, until);
        Assert.False(old.Accept(ref until, 3120));
        Assert.False((old with { Request = 6200 }).Accept(ref until, 3120));
        Assert.True(current.Accept(ref until, 3130));
        Assert.False(current.Accept(ref until, 3131));
    }

    [Fact]
    public void PopupCarriesADoorOrJustThePreset()
    {
        var writer = new NetWriter();
        new DoorMenu(17, Mode.Survivors, null, 21).Encode(writer);
        Assert.Equal(new byte[] { 17, 0, 0, 0, 2, 255, 21, 0, 0, 0, 0, 0, 0, 0 }, writer.WrittenSpan.ToArray());
        var reader = new NetReader(writer.WrittenSpan);
        var menu = DoorMenu.Decode(ref reader);
        Assert.Equal(17, menu.Number);
        Assert.Equal(Mode.Survivors, menu.Current);
        Assert.True(DoorSense.ParsePreset(menu.Current?.ToString().ToLowerInvariant(), out var parsed));
        Assert.Equal(Mode.Survivors, parsed);
        Assert.Throws<System.IO.InvalidDataException>(() => Read(0, 1));
        Assert.Throws<System.IO.InvalidDataException>(() => Read(-1, 0));
        Assert.Throws<System.IO.InvalidDataException>(() => Read(1, 6));
        Assert.Throws<System.IO.InvalidDataException>(() => Read(1, 255));
        Assert.Throws<System.IO.InvalidDataException>(() => Read(0, 255, 6));
        Assert.Throws<System.IO.InvalidDataException>(() => Read(0, 255, 255, 0));
        Assert.Equal(new DoorMenu(0, null, Mode.Animals, 21), Read(0, 255, 4));
        Assert.Equal(new DoorMenu(7, Mode.Manual, Mode.All, 21), Read(7, 3, 1));
        Assert.Equal(new DoorMenu(7, Mode.Barn, Mode.Barn, 21), Read(7, 5, 5));
        Assert.True(DoorSense.ParsePreset(Mode.Barn.ToString().ToLowerInvariant(), out var barn));
        Assert.Equal(Mode.Barn, barn);

        static DoorMenu Read(int number, byte mode, byte preset = 255, long request = 21)
        {
            var input = new NetWriter().Int32(number).Byte(mode).Byte(preset).Int64(request);
            var r = new NetReader(input.WrittenSpan);
            return DoorMenu.Decode(ref r);
        }
    }

    [Theory]
    [InlineData("Tool_Quickbuilder_Hammer", 1999, true)]
    [InlineData("Tool_Quickbuilder_Hammer", 2000, false)]
    [InlineData("Tool_Quickbuilder_Hammer", 2016, false)]
    [InlineData("Prop_Decoration_T0_Door_Crude_Wooden", 1999, true)]
    [InlineData("Prop_Decoration_T0_Door_Crude_Wooden", 2000, false)]
    [InlineData("Prop_Decoration_T0_Door_Crude_Wooden", 2016, false)]
    public void ReturningToBuildingChecksTheElapsedTime(string held, long elapsed, bool keep)
    {
        var b = new DoorSense.Builder(new Player()) { Preset = Mode.Barn };
        b.WatchTool("Sword", 100);
        b.WatchTool(held, 100 + elapsed);
        Assert.Equal(keep ? Mode.Barn : (Mode?)null, b.Preset);
    }

    [Theory]
    [InlineData("Prop_Door_Small_Watergate")]
    [InlineData("Prop_Door_Small_Watergate_02")]
    public void WatergatesRequireAnExplicitChoice(string template)
    {
        var gate = Door with { TemplateName = template };
        Assert.Equal(Mode.Manual, DoorSense.DefaultMode(gate));
        Assert.Equal(Mode.Players, DoorSense.Next(DoorSense.DefaultMode(gate)));
        Assert.Equal(Mode.Players, DoorSense.DefaultMode(Door));
        Assert.True(DoorSense.Standard(gate));
        var mod = new DoorSense();
        mod.GetBuilder(Builder).Preset = Mode.All;
        mod.placements.Add((7, 42, gate.Position, Builder));
        mod.joined.Add((7, gate.Entity));
        mod.FinishPlacements([Builder], 100, _ => gate, _ => { });
        Assert.Null(mod.pending[gate.Entity].Preset);
    }

    [Theory]
    [InlineData(2099, true)]
    [InlineData(2100, false)]
    public void PlacementChecksExpiryBeforeTheNextToolUpdate(long now, bool keep)
    {
        var mod = new DoorSense();
        var b = mod.GetBuilder(Builder);
        b.Preset = Mode.Barn;
        b.WatchTool("Sword", 100);
        mod.placements.Add((7, 42, Door.Position, Builder));
        mod.joined.Add((7, Door.Entity));
        mod.FinishPlacements([Builder], now, _ => Door, _ => { });
        Assert.Equal(keep ? Mode.Barn : (Mode?)null, mod.pending[Door.Entity].Preset);
    }

    [Fact]
    public void ANewPresetDoesNotInheritThePreviousDeadline()
    {
        var b = new DoorSense.Builder(new Player()) { Preset = Mode.Barn };
        b.WatchTool("Sword", 100);
        b.Preset = Mode.Manual;
        b.WatchTool("Sword", 2100);
        Assert.Equal(Mode.Manual, b.Preset);
    }

    [Fact]
    public void ScrollingPastToolsKeepsThePresetForTwoSeconds()
    {
        var b = new DoorSense.Builder(new Player()) { Preset = Mode.Manual };
        b.WatchTool("Tool_T0_Pickaxe_Stone_Grassland", 100);
        b.WatchTool(null, 2099);
        Assert.Equal(Mode.Manual, b.Preset);
        b.WatchTool("Prop_Decoration_T0_Door_Crude_Wooden", 2099);
        b.WatchTool("Sword", 2400);
        b.WatchTool("Tool_Quickbuilder_Hammer", 4300);
        Assert.Equal(Mode.Manual, b.Preset);
        b.WatchTool(null, 5000);
        b.WatchTool("Sword", 6999);
        Assert.Equal(Mode.Manual, b.Preset);
        b.WatchTool("Sword", 7000);
        Assert.Null(b.Preset);
    }

    [Fact]
    public void GuestHammerOnlyFiltersTheGuestsOwnTarget()
    {
        var guest = Builder with { Permissions = PlayerPermissions.AccessInventories };
        var mod = new DoorSense();
        Assert.False(DoorSense.BuilderRights(guest, [guest]));
        Assert.Equal(Door.Entity, mod.HammerFocus(guest.Entity, _ => "Tool_Quickbuilder_Hammer", _ => Door.Entity));
        Assert.True(mod.HammerFocus(guest.Entity, _ => "Weapon_Hammer", _ => Door.Entity).IsNone);
        Assert.False(mod.Paused(Door, (_, _) => true));
    }

    [Fact]
    public void HammerPausesJustTheEditableTargetEvenWithoutPrompts()
    {
        var mod = new DoorSense();
        var builder = mod.GetBuilder(Builder);
        builder.Display = false;
        Assert.False(mod.Paused(Door, (_, _) => true));
        builder.LastTarget = EntityId.None;
        Assert.False(mod.Paused(Door, (_, _) => true));
        builder.LastTarget = Door.Entity;
        Assert.True(mod.Paused(Door, (p, d) => p == Builder && d == Door));
        Assert.False(mod.Paused(Door, (_, _) => false));
        Assert.False(mod.Paused(Door with { Entity = new(7314) }, (_, _) => true));
        builder.LastTarget = null;
        Assert.False(mod.Paused(Door, (_, _) => true));
    }

    [Fact]
    public void TheSelectedShapeCountsAsAHammerEvenWithoutAnItemEntity()
    {
        var shape = new ItemInfo(new(81726253), "Blueprint_Voxel_Block_Ceiling_4m", null, 1,
            ItemCategory.Blueprints, ItemRarity.Common, false, 1, 1, 3, 8, Guid.Empty);
        Assert.True(DoorSense.Hammer(DoorSense.Tool(shape)));
        Assert.False(DoorSense.Hammer(DoorSense.Tool(shape with { Flags = 0 })));
        Assert.False(DoorSense.Hammer(DoorSense.Tool(null)));
    }

    [Fact]
    public void DelayedPlacementStillRequiresTheSameDoorAndBuilder()
    {
        var p = new Player { Entity = new(3), AccountId = 3, State = PlayerState.InGame,
            Permissions = PlayerPermissions.EditBase, PermissionsKnown = true };
        var placement = new DoorSense.Placement(Door, p, Mode.Manual, 500);
        Assert.True(placement.Current(Door, [p], 499));
        Assert.False(placement.Current(Door, [p], 500));
        Assert.False(placement.Current(null, [p], 30));
        Assert.False(placement.Current(Door with { Entity = new(102) }, [p], 30));
        Assert.False(placement.Current(Door, [p with { Permissions = default }], 30));
        Assert.False(placement.Current(Door, [], 30));
    }

    [Theory]
    [InlineData(7, false, false)]
    [InlineData(8, true, false)]
    [InlineData(8, false, true)]
    public void OnlyAnUnambiguousReplacementCanLoseItsSavedMode(int otherStep, bool duplicateBuild, bool replaced)
    {
        var mod = new DoorSense();
        var other = Door with { Entity = new(102), Position = new(10.05, 0, 0) };
        var saved = new Dictionary<EntityId, Mode>
            { [Door.Entity] = Mode.Barn, [other.Entity] = Mode.Manual };
        mod.placements.Add((7, 42, Door.Position, Builder));
        if (duplicateBuild) mod.placements.Add(mod.placements[0]);
        mod.joined.Add((7, Door.Entity));
        mod.joined.Add(((ulong)otherStep, other.Entity));
        PlacedProp? Prop(EntityId id) => id == Door.Entity ? Door : id == other.Entity ? other : null;

        mod.FinishPlacements([Builder], 100, Prop, id => saved.Remove(id));
        Assert.Equal(Mode.Manual, saved.GetValueOrDefault(other.Entity));
        if (replaced)
        {
            Assert.DoesNotContain(Door.Entity, saved);
            Assert.Equal(Door, Assert.Single(mod.pending).Value.Door);
        }
        else
        {
            Assert.Equal(Mode.Barn, saved.GetValueOrDefault(Door.Entity));
            Assert.Empty(mod.pending);
        }
    }

    [Fact]
    public void PlacementRequiresItemAndPosition()
    {
        Assert.True(DoorSense.MatchesBuild(42, Door.Position, Door));
        Assert.False(DoorSense.MatchesBuild(41, Door.Position, Door));
        Assert.False(DoorSense.MatchesBuild(42, new(10.2, 0, 0), Door));
        Assert.False(DoorSense.MatchesBuild(42, new(10, 0.2, 0), Door));
        Assert.False(DoorSense.MatchesBuild(42, new(double.NaN, 0, 0), Door));
    }

    [Fact]
    public void EditRequiresSightAndPermissionInThisBase()
    {
        Assert.True(DoorSense.CanEdit(BaseBuildAnswer.Unowned, new(6, 0, 0), Door.Position, true));
        Assert.False(DoorSense.CanEdit(BaseBuildAnswer.NotInBase, Door.Position, Door.Position, true));
        Assert.False(DoorSense.CanEdit(BaseBuildAnswer.NotMember, Door.Position, Door.Position, true));
        Assert.False(DoorSense.CanEdit(BaseBuildAnswer.GroupRightUnknown, Door.Position, Door.Position, true));
        Assert.False(DoorSense.CanEdit(BaseBuildAnswer.NoGroupRight, Door.Position, Door.Position, true));
        Assert.False(DoorSense.CanEdit(BaseBuildAnswer.Member, Door.Position, Door.Position, false));
        Assert.False(DoorSense.CanEdit(BaseBuildAnswer.Owner, new(5.99, 0, 0), Door.Position, true));
        Assert.False(DoorSense.CanEdit(BaseBuildAnswer.Owner, new(10, 1.81, 0), Door.Position, true));
    }

    [Fact]
    public void SavedModeRequiresSameWorldGenerationAndExactDoor()
    {
        var data = Setting.For(Door, Home, Mode.Survivors);
        var options = new JsonSerializerOptions { IncludeFields = true };
        var saved = JsonSerializer.Deserialize<Setting>(JsonSerializer.Serialize(data, options), options)!;
        Assert.Equal(Mode.Survivors, saved.Mode);
        Assert.True(saved.Fits(Door with { Entity = new(22) }, Home));
        Assert.False(saved.Fits(Door with { Template = Guid.NewGuid() }, Home));
        Assert.False(saved.Fits(Door with { ItemId = 8 }, Home));
        Assert.False(saved.Fits(Door with { Position = new(10.01, 0, 0) }, Home));
        Assert.False(saved.Fits(Door with { Rotation = default }, Home));
        Assert.False(saved.Fits(Door, Guid.NewGuid()));
        Assert.True((saved with { Spawn = 83 }).Fits(Door, Home));
        Assert.False((saved with { Spawn = 83 }).Fits(Door, Home, 85));
        Assert.False(saved.Fits(Door, Home, 85));
        Assert.True((saved with { Spawn = 83 }).Fits(Door, Home, 83));
    }

    [Fact]
    public void AutosaveDoesNotReviveModesAfterAnUnobservedReplacement()
    {
        var old = new DoorSense.History(10, Guid.NewGuid());
        var saved = Setting.For(Door, Home, Mode.All, null, old.Generation);
        Assert.Equal(old.Generation, old.AtLoad(10, DataMatch.Staged));
        Assert.NotEqual(old.Generation, old.AtLoad(11, DataMatch.Exact));
        var afterGap = old.AtLoad(10, DataMatch.Older);
        var autosave = new DoorSense.History(11, afterGap);
        var current = autosave.AtLoad(11, DataMatch.Exact);
        Assert.False(saved.Fits(Door, Home, null, current));
        Assert.True((saved with { Generation = afterGap }).Fits(Door, Home, null, current));
    }
}
