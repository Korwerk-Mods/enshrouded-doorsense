namespace Korwerk.DoorSense;

internal enum Phase { Ready, Opening, Open, Closing, Stopped }

internal sealed class Passage
{
    internal const uint TicksPerSecond = 60;
    internal Phase State { get; private set; }
    private uint requested;
    private uint? emptySince;

    internal void RestartCountdown() => emptySince = null;

    internal void Adopt()
    {
        emptySince = null;
        State = Phase.Open;
    }

    internal bool? Plan(uint clock, bool safe, bool open, bool near, bool occupied, uint delayTicks = TicksPerSecond)
    {
        if (State == Phase.Stopped)
        {
            if (safe && !open && !occupied && !near) State = Phase.Ready;
            return null;
        }
        if (!safe || State is Phase.Opening or Phase.Closing)
        {
            if (!safe || clock != requested) State = Phase.Stopped;
            return null;
        }
        if (open != (State == Phase.Open))
        {
            State = Phase.Stopped;
            return null;
        }
        if (!open && !near) return null;
        if (open)
        {
            if (occupied) emptySince = null;
            else emptySince ??= clock;
            if (emptySince is null || clock - emptySince.Value < delayTicks) return null;
        }
        requested = clock;
        State = open ? Phase.Closing : Phase.Opening;
        return !open;
    }

    internal void Confirm(uint clock, bool written, bool open)
    {
        if (State is not (Phase.Opening or Phase.Closing)) return;
        emptySince = null;
        State = written && clock == requested && open == (State == Phase.Opening)
            ? open ? Phase.Open : Phase.Ready
            : Phase.Stopped;
    }
}
