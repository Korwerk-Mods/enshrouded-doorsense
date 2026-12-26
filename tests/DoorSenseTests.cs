using Kiln;
using Xunit;

namespace Korwerk.DoorSense;

public class DoorSenseTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SimultaneousApproachesStayWithTheirOwnDoor(bool reverse)
    {
        var a = new Player { Entity = new(1), State = PlayerState.InGame, AccountId = 1, PermissionsKnown = true };
        var b = a with { Entity = new(2), AccountId = 2 };
        var door = new PlacedProp(new(100), System.Guid.NewGuid(),
            "Prop_Door_Small_Wood_buildingset_Crafted", default, default, default, 1,
            TemplateKind.Prop, PropFlags.Placed);
        DoorSense.Visitor left = new(a, new(-2, 0, 0), door.Entity, 7);
        DoorSense.Visitor right = new(b, new(2, 0, 0), door.Entity, 7);
        System.Collections.Generic.List<DoorSense.Visitor> both = reverse ? [left, right] : [right, left];
        Assert.Equal(b, DoorSense.Select(both, door, 7, (id, _) => id == b.Entity));
        Assert.Null(DoorSense.Select(both, door, 7, (_, _) => false));
        Assert.Null(DoorSense.Select(both, door, 8, (_, _) => true));
        Assert.Null(DoorSense.Select(both, door with { Entity = new(101) }, 7, (_, _) => true));
        Assert.Null(DoorSense.Select([left with { Position = new(-2.21, 0, 0) }], door, 7, (_, _) => true));
        var second = door with { Entity = new(101) };
        both = [left, right with { Target = second.Entity }];
        Assert.Equal(a, DoorSense.Select(both, door, 7, (_, _) => true));
        Assert.Equal(b, DoorSense.Select(both, second, 7, (_, _) => true));
    }

    [Fact]
    public void ThePlayersOwnTargetAndOfferMustAgree()
    {
        Ecs.SelectedTargets targets = default;
        targets.targets[2].targetEntityId.id = 100;
        var id = DoorSense.Target(targets);
        Assert.True(DoorSense.Matches(new(100), id, 7, 7));
        Assert.False(DoorSense.Matches(new(101), id, 7, 7));
        Assert.False(DoorSense.Matches(new(100), id, 7, 8));
        Assert.False(DoorSense.Matches(default, default, 7, 7));
        Assert.True(DoorSense.Matches(id, id, 0, 0));
        Assert.False(DoorSense.Matches(id, default, 0, 0));
        Assert.False(DoorSense.Matches(id, id, 1, 0));
    }

    [Fact]
    public void MissingOrSpecialInteractionsNeverAuthorizeADoor()
    {
        EntityId door = new(100);
        Ecs.ClientInteractionQuery query = new() { nearestOfferedInteractionOfferId = 7 };
        Assert.True(DoorSense.CanInteract(door, true, false, query));
        Assert.False(DoorSense.CanInteract(default, true, false, query));
        Assert.False(DoorSense.CanInteract(door, false, false, query));
        Assert.False(DoorSense.CanInteract(door, null, false, query));
        Assert.False(DoorSense.CanInteract(door, true, true, query));
        Assert.False(DoorSense.CanInteract(door, true, null, query));
        Assert.False(DoorSense.CanInteract(door, true, false, null));
        query.specialInteraction = (Ecs.SpecialInteraction)1;
        Assert.False(DoorSense.CanInteract(door, true, false, query));
    }

    [Fact]
    public void ReplacementAtTheSamePositionCannotInheritAnOrder()
    {
        var mod = new DoorSense();
        var door = new PlacedProp(new(100), System.Guid.NewGuid(),
            "Prop_Door_Small_Wood_buildingset_Crafted", default, default, default, 1,
            TemplateKind.Prop, PropFlags.Placed);
        var original = mod.Track(door, 1, 0);
        Assert.True(original.Run.Plan(1, true, false, true, true));
        var other = mod.Track(door with { Entity = new(101) }, 1, 0);
        Assert.True(other.Run.Plan(1, true, false, true, true));
        other.Run.Confirm(1, true, true);
        Assert.Equal(Phase.Opening, mod.Track(door, 1, 0).Run.State);
        var rebuilt = mod.Track(door with { Template = System.Guid.NewGuid(), ItemId = 2 }, 1, 0);
        original.Run.Confirm(1, true, true);
        Assert.Equal(Phase.Ready, rebuilt.Run.State);
        Assert.Null(rebuilt.Opener);
        Assert.Equal(Phase.Open, other.Run.State);
        mod.Forget(other.Door.Entity);
        Assert.Equal(Phase.Ready, mod.Track(other.Door, 1, 0).Run.State);
    }

    [Fact]
    public void RejectsUnknownRightsNewSessionsAndOtherPlayers()
    {
        var p = new Player { Entity = new(1), State = PlayerState.InGame, AccountId = 1,
            JoinedStep = 12, Handle = 64, PermissionsKnown = true };
        Assert.True(DoorSense.SamePlayer(p, [p]));
        Assert.False(DoorSense.SamePlayer(p, []));
        var other = p with { Entity = new(2), AccountId = 2, Handle = 65, Slot = 1 };
        Assert.True(DoorSense.SamePlayer(p, [p, other]));
        Assert.True(DoorSense.SamePlayer(p, [other, p]));
        Assert.False(DoorSense.SamePlayer(p, [p, p]));
        Assert.False(DoorSense.SamePlayer(p, [p with { UserGroupId = 2 }]));
        Assert.False(DoorSense.SamePlayer(p, [other]));
        Assert.False(DoorSense.SamePlayer(p, [p with { PermissionsKnown = false }]));
        Assert.False(DoorSense.SamePlayer(p, [p with { Permissions = PlayerPermissions.EditBase }]));
        Assert.False(DoorSense.SamePlayer(p, [p with { AccountId = 0 }]));
        Assert.False(DoorSense.SamePlayer(p, [p with { Handle = 128 }]));
        Assert.False(DoorSense.SamePlayer(p, [p with { JoinedStep = 13 }]));
    }

    [Fact]
    public void RejectsProtectedWiredOrUnplacedSitesAndUnknownSight()
    {
        Assert.True(DoorSense.AllowedSite(true, false, 0, 0));
        Assert.False(DoorSense.AllowedSite(false, false, 0, 0));
        Assert.False(DoorSense.AllowedSite(true, true, 0, 0));
        Assert.False(DoorSense.AllowedSite(true, false, 1, 0));
        Assert.False(DoorSense.AllowedSite(true, false, 0, 1));
        Assert.True(DoorSense.Clear(new(true, null, true, null)));
        Assert.False(DoorSense.Clear(new(false, "NotLoaded", false, null)));
        Assert.False(DoorSense.Clear(new(true, null, false, null)
            { Door = new(new(101), DoorOpenState.Closed, null) }));
    }

    [Fact]
    public void StateMustMatchTimeToggleAndDirectionBeforeAndAfterWriting()
    {
        var t = new Ecs.ServerToggleState();
        t.lastChange.value = 25;
        Assert.True(DoorSense.Expected(t, Ecs.DirectionalState.Idle, 25, false));
        Assert.False(DoorSense.Expected(t, Ecs.DirectionalState.Idle, 26, false));
        Assert.False(DoorSense.Expected(t, Ecs.DirectionalState.Idle, 25, true));
        t.state = true;
        Assert.False(DoorSense.Expected(t, Ecs.DirectionalState.Idle, 25, true));
        Assert.True(DoorSense.Expected(t, Ecs.DirectionalState.Back, 25, true));
    }

    [Fact]
    public void OnlyTheMeasuredCraftedDoorWithAnItemQualifies()
    {
        var door = new PlacedProp(new(100), System.Guid.NewGuid(),
            "Prop_Door_Small_Wood_buildingset_Crafted", default, default, default, 1,
            TemplateKind.Prop, PropFlags.Placed | PropFlags.Saved);
        Assert.True(DoorSense.Standard(door));
        Assert.False(DoorSense.Standard(door with { TemplateName = "Prop_Door_Small_Wood_Locked_Pickable_T0-T4" }));
        Assert.False(DoorSense.Standard(door with { TemplateName = "Prop_Door_Small_Wood_Locked_Crafted" }));
        Assert.False(DoorSense.Standard(door with { TemplateName = "Prop_Door_Small_Secret_Crafted" }));
        Assert.False(DoorSense.Standard(door with { TemplateName = "Prop_Door_Small_Wood" }));
        Assert.False(DoorSense.Standard(door with { TemplateName = "Prop_Trapdoor_Crafted" }));
        Assert.True(DoorSense.Standard(door with { TemplateName = "Prop_Door_Large_Wood_Crafted" }));
        Assert.False(DoorSense.Standard(door with { TemplateName = "" }));
        Assert.False(DoorSense.Standard(door with { Flags = PropFlags.Saved }));
        Assert.False(DoorSense.Standard(door with { ItemId = 0 }));
        Assert.False(DoorSense.Standard(door with { Template = System.Guid.Empty }));
    }

    [Fact]
    public void RadiusAndHeightIncludeTheirBoundaries()
    {
        Assert.True(DoorSense.Inside(new(0, -1.8, 2.2), default, 2.2));
        Assert.True(DoorSense.Inside(new(-3, 0, 0), default, 3));
        Assert.False(DoorSense.Inside(new(0, 1.81, 0), default, 2.2));
        Assert.False(DoorSense.Inside(new(2, 0, 1), default, 2.2));
    }
}
