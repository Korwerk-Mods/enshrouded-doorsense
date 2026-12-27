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
        Assert.Equal(right, DoorSense.Select(both, door, 7, (id, _) => id == b.Entity));
        Assert.Null(DoorSense.Select(both, door, 7, (_, _) => false));
        Assert.Null(DoorSense.Select(both, door, 8, (_, _) => true));
        Assert.Null(DoorSense.Select(both, door with { Entity = new(101) }, 7, (_, _) => true));
        var early = left with { Position = new(-2.8, 0, 0), Offer = null };
        Assert.Equal(early, DoorSense.Select([early], door, 7, (_, _) => true));
        Assert.Null(DoorSense.Select([early], door, 7, (_, _) => false));
        Assert.Null(DoorSense.Select([early with { Position = new(-2.81, 0, 0) }], door, 7, (_, _) => true));
        var second = door with { Entity = new(101) };
        both = [left, right with { Target = second.Entity }];
        Assert.Equal(left, DoorSense.Select(both, door, 7, (_, _) => true));
        Assert.Equal(right with { Target = second.Entity }, DoorSense.Select(both, second, 7, (_, _) => true));
    }

    [Fact]
    public void OnlyLargeAndHugeDoorsHaveExtraLeadTime()
    {
        var door = new PlacedProp(new(100), System.Guid.NewGuid(),
            "Prop_Door_Large_Wood_Crafted", default, System.Numerics.Quaternion.Identity,
            System.Numerics.Vector3.One, 1, TemplateKind.Prop, PropFlags.Placed);
        DoorSense.Visitor early = new(new Player { Entity = new(1) }, new(3.4, 0, 0), door.Entity, null);
        bool Opens(string name) => DoorSense.Select([early], door with { TemplateName = name }, 7, (_, _) => true) != null;
        Assert.True(Opens(door.TemplateName));
        Assert.True(Opens("Prop_Door_Pine_silver_Large_ColdHeights_Crafted"));
        Assert.True(Opens("_Prop_Door_HollowHalls_Huge"));
        Assert.True(Opens("Prop_Door_Huge_Ancient_01"));
        Assert.False(Opens("Prop_Door_Small_Wood_Crafted"));
        Assert.False(Opens("Prop_Door_Small_GardenFence_a"));
        Assert.False(Opens("Prop_Door_Small_Watergate_02"));
        Assert.False(Opens("Prop_Door_Small_Watergate"));
        early = early with { Position = new(3.41, 0, 0) };
        Assert.False(Opens(door.TemplateName));
    }

    [Fact]
    public void OnlyHugeGatesGetSpeedDependentLeadOnAnEarlyApproach()
    {
        var door = new PlacedProp(new(100), System.Guid.NewGuid(),
            "Prop_Door_Huge_Ancient_01", default, System.Numerics.Quaternion.Identity,
            System.Numerics.Vector3.One, 1, TemplateKind.Prop, PropFlags.Placed);
        bool Opens(string name, double metres, float speed, uint? offer = null)
        {
            DoorSense.Visitor visitor = new(new Player { Entity = new(1) }, new(metres, 0, 0), door.Entity, offer, speed);
            return DoorSense.Select([visitor], door with { TemplateName = name }, 7, (_, _) => true) != null;
        }
        foreach (var name in new[] { door.TemplateName, "_Prop_Door_HollowHalls_Huge" })
        {
            Assert.True(Opens(name, 6, 5));
            Assert.False(Opens(name, 6.01, 8));
            Assert.True(Opens(name, 4.8, 4));
            Assert.False(Opens(name, 4.81, 4));
            Assert.True(Opens(name, 3.4, 1));
            Assert.False(Opens(name, 3.41, 1));
            Assert.False(Opens(name, 3.41, 5, 7));
        }
        Assert.False(Opens("Prop_Door_Large_Iron", 3.41, 5));
        Assert.False(Opens("Prop_Door_Small_GardenFence_a", 2.81, 5));
        Assert.False(Opens("Prop_Door_Small_Watergate", 2.81, 5));
    }

    [Fact]
    public void BothRaysCanReachSixMetresButNoFurther()
    {
        EntityId door = new(100);
        VoxelSightResult hit = new(true, null, false, null) { Door = new DoorStateResult(door, DoorOpenState.Closed, null) };
        EntityId At(double distance) => DoorSense.Approach(default, new(7, 0), new(1, 0),
            (_, to) => to.X >= distance ? hit : new(true, null, true, null));
        Assert.Equal(door, At(6));
        Assert.True(At(6.01).IsNone);
    }

    [Fact]
    public void SwingFollowsTheSideUsedByThePlayerAtARotatedDoor()
    {
        var door = new PlacedProp(new(100), System.Guid.NewGuid(),
            "Prop_Door_Small_Iron", new(3724.25, 848.5, 1412), new(0, 0.7071068f, 0, 0.7071068f),
            System.Numerics.Vector3.One, 1, TemplateKind.Prop, PropFlags.Placed);
        Assert.Equal(Ecs.DirectionalState.Front, DoorSense.Swing(door, new(3725.4, 848.5, 1412.2)));
        Assert.Equal(Ecs.DirectionalState.Back, DoorSense.Swing(door, new(3723.7, 848.5, 1412)));
        door = door with { Rotation = System.Numerics.Quaternion.Identity };
        Assert.Equal(Ecs.DirectionalState.Front, DoorSense.Swing(door, new(3724, 848.5, 1413)));
        Assert.Equal(Ecs.DirectionalState.Back, DoorSense.Swing(door, new(3724, 848.5, 1411)));
        Assert.Equal(Ecs.DirectionalState.Back, DoorSense.Swing(door, door.Position));
    }

    [Fact]
    public void EarlyOpeningRequiresBothRaysToHitTheSameClosedDoor()
    {
        EntityId door = new(100);
        VoxelSightResult hit = new(true, null, false, null) { Door = new DoorStateResult(door, DoorOpenState.Closed, null) };
        EntityId Approach(float x, float z, VoxelSightResult camera) =>
            DoorSense.Approach(default, new(x, z), new(1, 0.1f), (_, to) => to.Z == 0 ? hit : camera);
        Assert.Equal(door, Approach(5, 0, hit));
        Assert.Equal(door, DoorSense.Approach(default, new(5, 0), new(1, 0),
            (_, to) => to.X >= 3.4 ? hit : new(true, null, true, null)));
        Assert.True(Approach(0, 0, hit).IsNone);
        Assert.True(Approach(-5, 0, hit).IsNone);
        Assert.True(Approach(0, 5, hit).IsNone);
        Assert.True(Approach(float.NaN, 0, hit).IsNone);
        Assert.True(Approach(5, 0, hit with { Door = new DoorStateResult(new(101), DoorOpenState.Closed, null) }).IsNone);
        Assert.True(Approach(5, 0, new(false, "DoorIndexUnavailable", false, null)).IsNone);
        Assert.True(Approach(5, 0, new(true, null, true, null)).IsNone);
    }

    [Theory]
    [InlineData("Prop_Door_Large_Iron")]
    [InlineData("Prop_Door_Small_GardenFence_a")]
    public void GatesNeedTwoCentralApproachesWhenOnlyTheirShapeIsUnknown(string template)
    {
        var gate = new PlacedProp(new(100), System.Guid.NewGuid(), template, default,
            System.Numerics.Quaternion.Identity, System.Numerics.Vector3.One, 1, TemplateKind.Prop, PropFlags.Placed);
        VoxelSightResult unknown = new(false, "DoorShapeUnknown", false, null)
            { Door = new DoorStateResult(gate.Entity, DoorOpenState.Closed, null) };
        EntityId Aim(WorldPosition from, float dz, VoxelSightResult result, float cameraX = 0) =>
            DoorSense.Approach(from, new(0, dz), new(cameraX, dz), (_, _) => result, _ => gate);
        Assert.Equal(gate.Entity, Aim(new(0.1, 0, -3.2), 1, unknown));
        Assert.Equal(gate.Entity, Aim(new(0, 0, 3.2), -1, unknown));
        Assert.True(Aim(new(0, 0, -3), -1, unknown).IsNone);
        Assert.True(Aim(new(1, 0, -3), 1, unknown).IsNone);
        Assert.True(Aim(new(0, 0, -3), 1, unknown, 0.3f).IsNone);
        Assert.True(Aim(new(0, 0, -3), 1, unknown with { Reason = "DoorIndexUnavailable" }).IsNone);
        Assert.True(Aim(new(0, 0, -3), 1, unknown with { Door = null }).IsNone);
        Assert.True(Aim(new(0, 0, -3), 1, unknown with { Door = new DoorStateResult(gate.Entity, DoorOpenState.Unknown, "StateUnreadable") }).IsNone);
        Assert.True(Aim(new(0, 0, -3), 1, unknown with { Door = new DoorStateResult(new(101), DoorOpenState.Closed, null) }).IsNone);
        Assert.True(DoorSense.Approach(new(-3, 0, 0), new(1, 0), new(1, 0), (_, _) => unknown, _ => gate).IsNone);
        gate = gate with { TemplateName = "Prop_Door_Large_Wood_Crafted" };
        Assert.True(Aim(new(0, 0, -3), 1, unknown).IsNone);
    }

    [Fact]
    public void OnlyAnEarlyOrderCanProceedWithoutAnETarget()
    {
        EntityId door = new(100);
        Assert.True(DoorSense.StillTargeted(door, default, 7, 0, true));
        Assert.False(DoorSense.StillTargeted(door, default, 7, 0, false));
        Assert.False(DoorSense.StillTargeted(door, default, 7, 8, true));
        Assert.False(DoorSense.StillTargeted(door, new(101), 7, 7, true));
        Assert.False(DoorSense.StillTargeted(door, door, 7, 8, true));
        Assert.True(DoorSense.StillTargeted(door, door, 7, 7, true));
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
        Assert.True(DoorSense.Standard(door with { TemplateName = "Prop_Door_Large_Quarters" }));
        Assert.True(DoorSense.Standard(door with { TemplateName = "Prop_Door_Small_Wetland_Bamboo" }));
        Assert.True(DoorSense.Standard(door with { TemplateName = "Prop_Door_Round_Roughwood_Crafted" }));
        Assert.True(DoorSense.Standard(door with { TemplateName = "_Prop_Door_HollowHalls_Huge" }));
        Assert.False(DoorSense.Standard(door with { TemplateName = "Prop_Door_Small_Watergate_03" }));
        Assert.False(DoorSense.Standard(door with { TemplateName = "Prop_Door_Large_Quarters_Locked" }));
        Assert.False(DoorSense.Standard(door with { TemplateName = "Prop_Door_Large_Quarters", ItemId = 0 }));
        Assert.False(DoorSense.Standard(door with { TemplateName = "Prop_Door_Large_Quarters", Flags = PropFlags.Saved }));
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
