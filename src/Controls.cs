using Kiln;

namespace Korwerk.DoorSense;

public partial class DoorSense
{
    private IDisposable? window;
    private NetChannel? hints;
    private bool HasKeys(Builder b) => b.Keys && hints != null &&
        Network.PeerOf(b.Player.Entity)?.HasChannel(hints.Name) == true;

    private void Feedback(Builder b, string text)
    {
        if (HasKeys(b) && Capabilities.Is("ui.notices") &&
            Notices.Show(b.Player.Entity, text, seconds: 2, chatFallback: false).Ok) return;
        Chat.Tell(b.Player.Entity, text);
    }

    private static readonly ServerChoice[] Modes = [
        new("players", "Nur Spieler / Players only"), new("all", "Spieler + NPCs / Players + NPCs"),
        new("survivors", "Nur NPCs / NPCs only"), new("manual", "Manuell / Manual"),
        new("animals", "Spieler + NPCs + zahme Tiere / Players + NPCs + tame animals"),
        new("barn", "Spieler + zahme Tiere / Players + tame animals")
    ];
    private const string Denied = "Tür, Sicht, Abstand oder Baurecht prüfen. / Check target, sight, range and build rights.";
    private const string Equip = "Bauhammer oder Tür auswählen. / Equip a hammer or door.";
    internal sealed record Preferences(bool Display, bool Keys);

    internal Builder GetBuilder(Player player)
    {
        if (builders.TryGetValue(player.Entity, out var b) && SamePlayer(b.Player, [player])) return b;
        b = new(player);
        if (Capabilities.Is("kiln.saves") && player.SteamId != 0 &&
            PlayerData.TryGet<Preferences>(player.SteamId, "controls", out var saved))
            (b.Display, b.Keys) = (saved.Display, saved.Keys);
        return builders[player.Entity] = b;
    }

    internal virtual (Player? Current, IReadOnlyList<Player> All) Roster(EntityId id) =>
        Players.Available ? (Players.Find(id), Players.All) : (null, []);

    private Builder? BuilderFor(EntityId id)
    {
        if (!Storage) return null;
        var (current, all) = Roster(id);
        return current != null && BuilderRights(current, all) ? GetBuilder(current) : null;
    }

    private void RegisterControls()
    {
        hints = DoorHint.Open();
        Commands.Register("ds", Command, description: "DoorSense: /ds sneak, /ds close, /ds door, /ds build, /ds display, /ds keys");
        if (!ServerUi.Available) return;
        window = ServerUi.Register(new ServerWindow
        {
            Id = "doorsense", Title = "DoorSense",
            Visible = v => BuilderFor(v.Player) != null,
            Page = v => BuilderFor(v.Player) is { } b ? Page(b) : new ServerPage([]) { Notice = Denied },
            Submit = s => ValueTask.FromResult(Submit(s.Viewer, s.Button,
                s.Toggle("display"), s.Toggle("keys"), s.Text("build")))
        });
    }

    private static ServerPage Page(Builder b) => new([
        new ServerChoiceRow { Id = "build", Label = "Neue Türen / New doors",
            Options = [new("off", "Keine Vorgabe / No preset"), .. Modes],
            Value = b.PresetAt(Environment.TickCount64) is { } m ? Modes[(int)m].Value : "off" },
        new ServerToggleRow { Id = "display", Label = "Hinweise / Prompts", Value = b.Display },
        new ServerToggleRow { Id = "keys", Label = "Tastenkürzel / Hotkeys", Value = b.Keys },
        new ServerTextRow { Id = "help", Text = "DoorSense Keys → Kiln · Tastenbelegung / Key bindings" },
        new ServerButtonRow { Id = "save", Label = "Übernehmen / Apply", Sends = ["build", "display", "keys"] }
    ]);

    internal ServerUiReply Submit(ServerUiViewer viewer, string button, bool? display, bool? keys, string? build)
    {
        if (button != "save" || BuilderFor(viewer.Player) is not { } b ||
            viewer.AccountId != b.Player.AccountId || display == null || keys == null || !ParsePreset(build, out var mode))
            return ServerUiReply.Refuse(Denied);
        if (mode != null && !Building(Held(b.Player.Entity))) return ServerUiReply.Refuse(Equip);
        b.Preset = mode;
        PreferencesFor(b, display.Value, keys.Value);
        return ServerUiReply.Done(Status(b)) with { Page = Page(b) };
    }

    private void PreferencesFor(Builder b, bool display, bool keys)
    {
        (b.Display, b.Keys) = (display, keys);
        b.NextHint = 0;
        if (Capabilities.Is("kiln.saves") && !dry && b.Player.SteamId != 0)
            PlayerData.Set(b.Player.SteamId, "controls", new Preferences(display, keys));
    }

    internal static bool ParsePreset(string? text, out Mode? mode)
    {
        int i = Array.FindIndex(Modes, m => m.Value == text);
        mode = i >= 0 ? (Mode)i : null;
        return i >= 0 || text == "off";
    }

    private static string Status(Builder b) =>
        $"DoorSense · build {(b.PresetAt(Environment.TickCount64) is { } m ? Modes[(int)m].Value : "off")} · display {(b.Display ? "on" : "off")} · keys {(b.Keys ? "on" : "off")}";

    internal virtual bool BuildAvailable => Build.Available;

    private void Command(CommandContext ctx)
    {
        if (!Chat.Available || !BuildAvailable || !ctx.Source.IsPlayer) return;
        var id = ctx.Source.Player;
        var args = ctx.Args;
        if (args is ["sneak"])
        {
            var (player, all) = Roster(id);
            if (player == null || !SamePlayer(player, all)) { ctx.Reply(Denied); return; }
            ctx.Reply(ToggleSneak(player) ? "DoorSense · sneak on · Beim Schleichen pausiert / Paused while sneaking"
                : "DoorSense · sneak off · Schleichen öffnet wieder / Sneaking can open doors");
            return;
        }
        if (BuilderFor(id) is not { } b) { ctx.Reply(Denied); return; }
        if (args is ["key", var action, ..])
        {
            long request = 0;
            if (!b.Keys || !(args is ["key", "quick" or "display"] ||
                args is ["key", "details", var token] && long.TryParse(token, out request) && request > 0)) return;
            if (action != "display")
            {
                var held = Held(id);
                var door = Hammer(held) && HammerTarget(id) is { IsNone: false } target ? Build.Prop(target) : null;
                if (door != null && Editable(b.Player, door))
                {
                    if (action == "quick") Change(b, door, Next(ReadMode(door)));
                    else Offer(b, door, true, HasKeys(b) ? request : 0);
                }
                else if (action == "details" && HasKeys(b) && Building(held))
                {
                    if (hints?.SendTo(id, new DoorMenu(0, null, b.PresetAt(Environment.TickCount64), request)) != true) Feedback(b, Equip);
                }
                else Feedback(b, Hammer(held) ? Denied : Equip);
                return;
            }
            args = ["display"];
        }
        switch (args)
        {
            case ["close"]:
                if (!RequestClose(b.Player)) { ctx.Reply(Denied); return; }
                Feedback(b, dry ? "Trockenlauf / Dry run" :
                    "Prüfe freie Türen dieser Basis. / Checking clear doors in this base.");
                return;
            case ["pick", var number, var text] when int.TryParse(number, out var n) &&
                ParsePreset(text, out var selected) && selected is { } mode:
                Pick(b, n, mode);
                return;
            case ["door"]:
                if (Hammer(Held(id)) && HammerTarget(id) is { IsNone: false } target &&
                    Build.Prop(target) is { } door && Editable(b.Player, door)) Offer(b, door, true);
                else Feedback(b, Denied);
                return;
            case ["build", var value] when ParsePreset(value, out var preset):
                if (preset != null && !Building(Held(id))) { Feedback(b, Equip); return; }
                b.Preset = preset;
                break;
            case ["display"]: PreferencesFor(b, !b.Display, b.Keys); break;
            case ["keys"]: PreferencesFor(b, b.Display, !b.Keys); break;
            default:
                Chat.Tell(id, "/ds sneak · /ds close · /ds door · /ds build players|all|barn|survivors|animals|manual|off · /ds display · /ds keys");
                break;
        }
        Feedback(b, Status(b));
    }

    internal static bool Repeat(Choice? prompt, PlacedProp door, long now) =>
        prompt is { Hammer: true } && prompt.Door == door && prompt.Expires - now > 25000;

    private void Offer(Builder b, PlacedProp door, bool hammer, long request = 0)
    {
        long now = Environment.TickCount64;
        if (!Chat.Available || (hammer && request == 0 && Repeat(b.Prompt, door, now))) return;
        var id = b.Player.Entity;
        var choice = new Choice(door, hammer, now + 30000, ++serial);
        b.Prompt = choice;
        var current = ReadMode(door);
        if (request > 0 && hints?.SendTo(id, new DoorMenu(choice.Number, current, b.PresetAt(Environment.TickCount64), request)) == true) return;
        var title = $"DoorSense · {Modes[(int)current].Label}\n";
        if (!Chat.ClientFeatures(id).HasFlag(ChatClientFeatures.Click))
        {
            Chat.Tell(id, $"{title}/ds pick {choice.Number} players|all|barn|survivors|animals|manual");
            return;
        }
        var line = ChatText.Of(title);
        foreach (var m in Enum.GetValues<Mode>())
            line = line.Append(ChatText.Of($"[{Modes[(int)m].Value}] ").OnClick(ClickAction.Callback(click =>
            {
                if (click.Player.Entity == id && BuilderFor(id) == b) Pick(b, choice.Number, m);
            }, ttl: TimeSpan.FromSeconds(30))));
        Chat.TellRich(id, line);
    }

    internal static bool ValidChoice(Choice choice, int number, long now, bool hammer, EntityId target) =>
        choice.Number == number && now < choice.Expires &&
        (!choice.Hammer || (hammer && !target.IsNone && target == choice.Door.Entity));

    private void Pick(Builder b, int number, Mode mode)
    {
        var id = b.Player.Entity;
        if (!Chat.Available) return;
        if (b.Prompt is not { } choice || number != choice.Number)
        {
            Feedback(b, "Auswahl veraltet. / Outdated choice.");
            return;
        }
        b.Prompt = null;
        if (!ValidChoice(choice, number, Environment.TickCount64, Hammer(Held(id)), HammerTarget(id)) ||
            !Editable(b.Player, choice.Door)) { Feedback(b, Denied); return; }
        Change(b, choice.Door, mode);
    }

    private void Change(Builder b, PlacedProp door, Mode mode)
    {
        SetMode(door, mode);
        Feedback(b, dry ? "Trockenlauf / Dry run" : $"DoorSense · {Modes[(int)mode].Label}");
    }
}
