using Kiln;
using Xunit;

namespace Korwerk.DoorSense;

public class SettingsTests
{
    private readonly DoorSense mod = new();
    private static readonly PlacedProp Door = ModeTests.Door with { Position = default };

    [Theory]
    [InlineData("Prop_Door_Small_Iron", 2, 7)]
    [InlineData("Prop_Door_Large_Iron", 4, 7)]
    [InlineData("Prop_Door_Huge_Ancient_01", 4, 7)]
    [InlineData("_Prop_Door_HollowHalls_Huge", 5, null)]
    public void PlayerUsesConfiguredRadius(string model, double boundary, int? offer)
    {
        Assert.True(mod.TryApply(new() { OpenRadius = 2, LargeOpenRadius = 4, HugeOpenRadius = 5 }));
        bool Opens(double x)
        {
            DoorSense.Visitor visitor = new(new Player(), new(x, 0, 0), Door.Entity, (uint?)offer, 7);
            return mod.Select([visitor], Door with { TemplateName = model }, 7, (_, _) => true) != null;
        }
        Assert.True(Opens(-boundary));
        Assert.False(Opens(boundary + 0.01));
    }

    [Theory]
    [InlineData(1, 4)]
    [InlineData(7, 5)]
    public void ApproachRaysUseTheSameLimits(float speed, double distance)
    {
        Assert.True(mod.TryApply(new() { LargeOpenRadius = 4, HugeOpenRadius = 5 }));
        VoxelSightResult hit = new(true, null, false, null) { Door = new DoorStateResult(Door.Entity, DoorOpenState.Closed, null) };
        EntityId At(double x) => mod.Approach(default, new(speed, 0), new(1, 0),
            (_, to) => to.X >= x ? hit : new(true, null, true, null));
        Assert.Equal(Door.Entity, At(distance));
        Assert.True(At(distance + 0.01).IsNone);
    }

    [Fact]
    public void ResidentsAndOccupantsKeepTheLastValidRadii()
    {
        Assert.True(mod.ResidentNear(new(2.2, 0, 0), Door));
        Assert.False(mod.ResidentNear(new(2.21, 0, 0), Door));
        var config = new DoorSettings { ResidentOpenRadius = 2.5, CloseRadius = 4 };
        Assert.True(mod.TryApply(config));
        config.CloseRadius = 2.5;
        Assert.False(mod.TryApply(config));
        Assert.True(mod.ResidentNear(new(2.5, 0, 0), Door));
        Assert.False(mod.ResidentNear(new(2.51, 0, 0), Door));
        Assert.True(mod.Occupied([(new(9), new(4, 0, 0))], Door));
        Assert.False(mod.Occupied([(new(9), new(4.01, 0, 0))], Door));
        Assert.True(mod.Occupied([], Door));
    }

    [Theory]
    [InlineData(2.8, 3.4, 6, 2.2, 2.8)]
    [InlineData(2.8, 3.4, 6, 3, 3)]
    [InlineData(2.8, 2.7, 6, 2.2, 3)]
    [InlineData(2.8, 3.4, 3.3, 2.2, 3)]
    public void ConflictingRadiiAreRejected(double regular, double large, double huge, double residents, double close)
    {
        Assert.False(mod.TryApply(new() { OpenRadius = regular, LargeOpenRadius = large, HugeOpenRadius = huge,
            ResidentOpenRadius = residents, CloseRadius = close }));
    }

    [Fact]
    public void InvalidEditDoesNotChangeTheRunningDelay()
    {
        var config = new DoorSettings { CloseDelaySeconds = 0.25 };
        Assert.True(mod.TryApply(config));
        var entry = mod.Track(Door, 0, 0);
        entry.Run.Adopt();
        var owner = new DoorSense.Opener(new(1), new Player());
        Assert.Null(mod.Plan(entry, 1, 1, true, true, false, owner, 7, false));
        config.CloseRadius = 2;
        config.CloseDelaySeconds = 30;
        Assert.False(mod.TryApply(config));
        Assert.Null(mod.Plan(entry, 15, 1, true, true, false, owner, 7, false));
        Assert.False(mod.Plan(entry, 16, 1, true, true, false, owner, 7, false)?.Open);
    }

    [Fact]
    public void ReloadAndReturningActorRestartTheFullDelay()
    {
        var entry = mod.Track(Door, 0, 0);
        entry.Run.Adopt();
        DoorSense.Order? Plan(uint clock, bool occupied = false) =>
            mod.Plan(entry, clock, 1, true, true, occupied, new(new(1), new Player()), 7, false);
        Assert.Null(Plan(1));
        Assert.True(mod.TryApply(new() { CloseDelaySeconds = 1.51 }));
        Assert.Null(Plan(60));
        Assert.Null(Plan(149));
        Assert.Null(Plan(150, true));
        Assert.Null(Plan(151));
        Assert.Null(Plan(241));
        Assert.False(Plan(242)?.Open);
    }
}
