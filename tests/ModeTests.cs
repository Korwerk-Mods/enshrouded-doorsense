using Kiln;
using System;
using System.Numerics;
using System.Text.Json;
using Xunit;

namespace Korwerk.DoorSense;

public class ModeTests
{
    private static readonly Guid Home = Guid.NewGuid();
    private static readonly PlacedProp Door = new(new(101), Guid.NewGuid(),
        "Prop_Door_Small_Wood_buildingset_Crafted", new(10, 0, 0), Quaternion.Identity,
        Vector3.One, 42, TemplateKind.Prop, PropFlags.Placed);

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
    public void AResidentWalkingAroundACornerCanFinishItsOwnPassage()
    {
        var smith = new DoorSense.Opener(new(1028), null, 4);
        Assert.True(smith.CanClose(false));
        Assert.False((smith with { Npc = 0 }).CanClose(false));
        var player = new DoorSense.Opener(new(1), new Player());
        Assert.False(player.CanClose(false));
        Assert.True(player.CanClose(true));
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
    public void ChangingModeLetsAnAutomaticPassageFinish()
    {
        var mod = new DoorSense();
        var run = mod.Track(Door, 0, 0).Run;
        Assert.True(run.Plan(1, true, false, true, false));
        run.Confirm(1, true, true);
        mod.ModeChanged(Door.Entity);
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
    public void HammerPausesAutomaticOpeningEvenBetweenTargets()
    {
        var builder = new DoorSense.Builder(new Player());
        Assert.False(builder.HoldingHammer);
        builder.LastTarget = EntityId.None;
        Assert.True(builder.HoldingHammer);
        builder.LastTarget = new(7314);
        Assert.True(builder.HoldingHammer);
        builder.LastTarget = null;
        Assert.False(builder.HoldingHammer);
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
