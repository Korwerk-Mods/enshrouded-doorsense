using Kiln;

namespace Korwerk.DoorSense;

internal enum Mode { Players = 0, All = 1, Survivors = 2, Manual = 3, Animals = 4, Barn = 5 }

internal sealed record DoorMenu(int Number, Mode? Current, Mode? Preset, long Request) : INetMessage<DoorMenu>
{
    internal static bool BeginRequest(ref long until, long now)
    {
        long previous = Interlocked.Read(ref until);
        return previous <= now && Interlocked.CompareExchange(ref until, now + 3000, previous) == previous;
    }

    internal bool Accept(ref long until, long now) =>
        Request > now && Interlocked.CompareExchange(ref until, 0, Request) == Request;

    private static byte Code(Mode? mode) => mode is { } m ? (byte)m : byte.MaxValue;

    private static Mode? Read(byte code) => code == byte.MaxValue ? null :
        Enum.IsDefined((Mode)code) ? (Mode)code : throw new InvalidDataException("Invalid door mode");

    public void Encode(NetWriter writer) => writer.Int32(Number).Byte(Code(Current)).Byte(Code(Preset)).Int64(Request);

    public static DoorMenu Decode(ref NetReader reader)
    {
        int number = reader.Int32();
        var mode = Read(reader.Byte());
        if (number < 0 || (number > 0) != mode.HasValue) throw new InvalidDataException("Invalid door selection");
        var preset = Read(reader.Byte());
        long request = reader.Int64();
        if (request <= 0) throw new InvalidDataException("Invalid menu request");
        return new(number, mode, preset, request);
    }
}

internal sealed record DoorHint(WorldPosition Position) : INetMessage<DoorHint>
{
    internal static NetChannel? Open(Action<DoorHint, NetContext>? receive = null, Action<DoorMenu, NetContext>? menu = null) =>
        Network.Available ? Network.Channel("korwerk-doorsense:hint", "5", required: false)
            .Register(receive, NetDirection.ToClient).Register(menu, NetDirection.ToClient) : null;

    public void Encode(NetWriter writer) => writer.Position(Position);
    public static DoorHint Decode(ref NetReader reader)
    {
        var p = reader.Position3();
        if (!double.IsFinite(p.X) || !double.IsFinite(p.Y) || !double.IsFinite(p.Z))
            throw new InvalidDataException("Invalid door position");
        return new(p);
    }

    internal static string[] Keys(string chord, string language) =>
        (language == "de-de" ? chord.Replace("Ctrl+", "Strg+") : chord).Split('+');
}
