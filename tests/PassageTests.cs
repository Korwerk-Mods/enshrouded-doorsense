using Kiln;
using Xunit;

namespace Korwerk.DoorSense;

public class PassageTests
{
    private readonly DoorSense mod = new();

    private static readonly PlacedProp Door = new(new(8478), System.Guid.NewGuid(),
        "Prop_Door_Pine_silver_Large_ColdHeights_Crafted", default, System.Numerics.Quaternion.Identity,
        System.Numerics.Vector3.One, 183, TemplateKind.Prop, PropFlags.Placed);

    [Fact]
    public void TheDoorItselfIsNotAnOccupantButAnActorAtTheSamePositionIs()
    {
        var self = (Door.Entity, Door.Position);
        Assert.False(mod.Occupied([self], Door));
        Assert.False(mod.Occupied([self, (new(1), new(0, 0, 4))], Door));
        Assert.True(mod.Occupied([self, (new(1), Door.Position)], Door));
        Assert.True(mod.Occupied([], Door));
    }

    [Fact]
    public void CloseOnlySkipsTheTimerForAConfirmedEmptyPassage()
    {
        var entry = new DoorSense.Entry(Door, 0, 0);
        var owner = new DoorSense.Opener(new(7), new Player { Entity = new(7) });
        Assert.True(entry.Run.Plan(1, true, false, true, true));
        entry.Run.Confirm(1, true, true);
        entry.Opener = owner;
        Assert.Null(mod.Plan(entry, 2, 10, true, true, true, owner, 7, false, true));
        Assert.Null(mod.Plan(entry, 3, 10, true, true, false, owner, 7, false));
        var close = mod.Plan(entry, 4, 10, true, true, false, owner, 7, false, true);
        Assert.NotNull(close);
        Assert.False(close.Open);
        Assert.Null(mod.Plan(entry, 4, 10, true, true, false, owner, 7, false, true));

        var manual = new DoorSense.Entry(Door, 4, 4);
        Assert.Null(mod.Plan(manual, 5, 10, true, true, false, null, 7, false, true));
        Assert.Equal(Phase.Stopped, manual.Run.State);
        var changed = new DoorSense.Entry(Door, 1, 1);
        changed.Run.Adopt();
        Assert.Null(mod.Plan(changed, 5, 10, false, true, false, owner, 7, false, true));
    }

    [Fact]
    public void RecheckJustBeforeWritingDetectsReturningOrMissingActorsAndAMovingCaller()
    {
        var entry = new DoorSense.Entry(Door, 0, 0);
        var caller = new EntityId(7);
        var visitor = new EntityId(8);
        var far = new WorldPosition(5, 0, 0);
        var close = new DoorSense.Order(entry, new(visitor, new Player { Entity = visitor }), 7, false, 10, false)
        {
            Requester = caller,
            Actors = [(Door.Entity, Door.Position), (caller, far), (visitor, far)]
        };
        bool Clear(WorldPosition? person, WorldPosition? builder) => mod.CanWrite(default, close, Door.Position,
            (_, id) => id == caller ? builder : id == visitor ? person : null);
        Assert.True(Clear(far, far));
        Assert.False(Clear(Door.Position, far));
        Assert.False(Clear(new(3, 0, 0), far));
        Assert.False(Clear(null, far));
        Assert.False(Clear(new(double.NaN, 0, 0), far));
        Assert.False(Clear(far, null));
        Assert.False(Clear(far, new(5.1, 0, 0)));
        Assert.False(mod.CanWrite(default, close, far, (_, _) => far));
        close.Actors = [(visitor, far)];
        Assert.False(Clear(far, far));
        close.Requester = EntityId.None;
        Assert.True(Clear(far, far));
        Assert.False(Clear(Door.Position, far));
        close.Actors = [];
        Assert.False(Clear(far, far));
        close.Actors = null;
        Assert.False(Clear(far, far));
        Assert.True(mod.CanWrite(default, close with { Open = true }, Door.Position, (_, _) => null));
    }

    [Fact]
    public void ManualCloseRequiresAnEmptyThresholdBeforeTheNextApproach()
    {
        var p = new Passage();
        Assert.True(p.Plan(1, true, false, true, true));
        p.Confirm(1, true, true);
        Assert.Null(p.Plan(2, false, true, false, true));
        Assert.Null(p.Plan(3, true, false, true, true));
        Assert.Null(p.Plan(70, true, false, false, true));
        Assert.Null(p.Plan(71, true, false, true, true));
        Assert.Null(p.Plan(72, true, false, false, false));
        Assert.True(p.Plan(73, true, false, true, true));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReturningActorWithoutPermissionCancelsTheDeadlineInEitherOrder(bool reverse)
    {
        var p = new Passage();
        Assert.True(p.Plan(2, true, false, true, true));
        p.Confirm(2, true, true);
        Assert.Null(p.Plan(3, true, true, false, false));
        var far = (new EntityId(1), new WorldPosition(0, 0, 4));
        var near = (new EntityId(2), new WorldPosition(-1, 0, 0));
        bool occupied = mod.Occupied(reverse ? [near, far] : [far, near], Door);
        Assert.Null(p.Plan(62, true, true, false, occupied));
        Assert.Null(p.Plan(63, true, true, false, occupied));
        Assert.Null(p.Plan(64, true, true, false, false));
        Assert.Null(p.Plan(123, true, true, false, false));
        Assert.False(p.Plan(124, true, true, false, false));
    }

    [Fact]
    public void OneRequestAndOneSecondAfterLastDeparture()
    {
        var p = new Passage();
        Assert.Null(p.Plan(1, true, false, false, true));
        Assert.True(p.Plan(2, true, false, true, true));
        Assert.Null(p.Plan(2, true, false, true, true));
        p.Confirm(2, true, true);
        Assert.Null(p.Plan(3, true, true, false, false));
        Assert.Null(p.Plan(63, true, true, false, true));
        Assert.Null(p.Plan(64, true, true, false, false));
        Assert.Null(p.Plan(123, true, true, false, false));
        Assert.False(p.Plan(124, true, true, false, false));
        Assert.Null(p.Plan(124, true, true, false, false));
        p.Confirm(124, true, false);
        Assert.True(p.Plan(125, true, false, true, true));
        p.Confirm(125, true, true);
        Assert.Null(p.Plan(126, true, true, false, false));
        Assert.Null(p.Plan(185, true, true, false, false));
        Assert.False(p.Plan(186, true, true, false, false));
    }

    [Theory]
    [InlineData(0, false, true)]
    [InlineData(0, true, false)]
    [InlineData(1, true, true)]
    [InlineData(-1, true, true)]
    public void NoCloseAfterFailedMissingOrLateOpen(int offset, bool written, bool open)
    {
        var p = new Passage();
        Assert.True(p.Plan(5, true, false, true, true));
        if (offset >= 0) p.Confirm((uint)(5 + offset), written, open);
        Assert.Null(p.Plan(7, true, true, false, false));
        p.Confirm(5, true, true);
        Assert.Null(p.Plan(67, true, true, false, false));
        Assert.Equal(Phase.Stopped, p.State);
    }

    [Fact]
    public void NoRequestWhenUnknownAndNoRetryAfterUnconfirmedClose()
    {
        var p = new Passage();
        Assert.Null(p.Plan(1, false, false, true, true));
        Assert.Equal(Phase.Stopped, p.State);
        p = new Passage();
        Assert.True(p.Plan(1, true, false, true, true));
        p.Confirm(1, true, true);
        Assert.Null(p.Plan(2, true, true, false, false));
        Assert.False(p.Plan(62, true, true, false, false));
        p.Confirm(63, true, false);
        Assert.Equal(Phase.Stopped, p.State);
        Assert.Null(p.Plan(64, true, true, false, false));
    }

    [Fact]
    public void ManualOrUnknownStopsEvenDuringCountdown()
    {
        var p = new Passage();
        Assert.Null(p.Plan(1, true, true, true, true));
        Assert.Equal(Phase.Stopped, p.State);
        foreach (bool manualClose in new[] { true, false })
        {
            p = new Passage();
            Assert.True(p.Plan(1, true, false, true, true));
            p.Confirm(1, true, true);
            Assert.Null(p.Plan(2, true, true, false, false));
            Assert.Null(p.Plan(62, manualClose, !manualClose, false, false));
            Assert.Equal(Phase.Stopped, p.State);
            Assert.Null(p.Plan(63, true, false, true, true));
        }
    }
}
