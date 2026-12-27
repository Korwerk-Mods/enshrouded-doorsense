using Kiln;

namespace Korwerk.DoorSense;

internal sealed record DoorSettings
{
    [Comment("Normale Türen (m) / Regular doors (m)"), Range(1, 6, 0.1)]
    public double OpenRadius { get; set; } = 2.8;

    [Comment("Große Türen (m), mindestens openRadius / Large doors (m), at least openRadius"), Range(1, 6, 0.1)]
    public double LargeOpenRadius { get; set; } = 3.4;

    [Comment("Riesentore (m), mindestens largeOpenRadius / Huge gate cap (m), at least largeOpenRadius"), Range(1, 6, 0.1)]
    public double HugeOpenRadius { get; set; } = 6;

    [Comment("NPCs und zahme Tiere (m) / NPCs and tame animals (m)"), Range(1, 6, 0.1)]
    public double ResidentOpenRadius { get; set; } = 2.2;

    [Comment("Freier Umkreis (m), größer als openRadius und residentOpenRadius / Clear radius (m), above openRadius and residentOpenRadius"),
        Range(1.5, 10, 0.1)]
    public double CloseRadius { get; set; } = 3;

    [Comment("Wartezeit bei freiem Durchgang (s) / Delay after everyone leaves (s)"), Range(0.25, 30, 0.25)]
    public double CloseDelaySeconds { get; set; } = 1;

    internal bool Consistent => OpenRadius <= LargeOpenRadius && LargeOpenRadius <= HugeOpenRadius &&
        CloseRadius > OpenRadius && CloseRadius > ResidentOpenRadius;
}

public partial class DoorSense
{
    private DoorSettings settings = new();
    private uint delayTicks = Passage.TicksPerSecond;

    private void RegisterSettings()
    {
        var file = Config.Register<DoorSettings>(ConfigKind.Server);
        void Update()
        {
            if (!TryApply(file.Value))
                Log.Warn("Ungültige Türabstände. Prüfe openRadius ≤ largeOpenRadius ≤ hugeOpenRadius. " +
                    "closeRadius muss größer sein als openRadius und residentOpenRadius. Die bisherigen Werte bleiben aktiv.");
            Log.Info($"DoorSense (m) Spieler {settings.OpenRadius}, groß {settings.LargeOpenRadius}, " +
                $"Riesentor bis {settings.HugeOpenRadius}, NPCs/Tiere {settings.ResidentOpenRadius}, " +
                $"frei {settings.CloseRadius}, Wartezeit {delayTicks} Ticks");
        }
        Update();
        file.Changed += _ => Update();
    }

    internal bool TryApply(DoorSettings next)
    {
        if (!next.Consistent) return false;
        if (settings == next) return true;
        // Kiln ändert dasselbe Objekt beim Nachladen. Nur geprüfte Werte übernehmen.
        settings = next with { };
        delayTicks = (uint)Math.Ceiling((decimal)settings.CloseDelaySeconds * Passage.TicksPerSecond);
        foreach (var entry in doors.Values) entry.Run.RestartCountdown();
        return true;
    }
}
