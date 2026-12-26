using Kiln;

namespace Korwerk.DoorSense;

public sealed class DoorSenseKeys : Mod
{
    private sealed record Hint(WorldPosition At, string[] Quick, string[] Details, bool German, long Expires);
    private volatile Hint? hint;
    private volatile DoorMenu? menu;
    private long requestedUntil;
    private long expires;
    private bool building;

    public override void OnLoad()
    {
        var quick = Bind("quick", "Ctrl+F7", "Modus wechseln / Cycle mode");
        var details = Bind("details", "Ctrl+F8", "Details und Bauvorgabe / Details and preset");
        Bind("display", "Ctrl+F9", "Hinweise umschalten / Toggle prompts");
        if (!Render.Available || !Render.CameraAvailable || !Ui.Available) return;
#pragma warning disable KILNX033
        var screen = Ui.Screen(UiText.Of(("de", "DoorSense · Türmodus"), ("en", "DoorSense · Door mode")),
            DrawMenu, new UiScreenOptions { Style = UiStyle.Game, ClassicLook = false,
                Width = 490, Height = 540, Resizable = false });
#pragma warning restore KILNX033
        DoorHint.Open((message, _) =>
        {
            var language = GameLanguage.Current;
            string[] Keys(KeyChord key) => key.IsNone ? [] : DoorHint.Keys(key.ToString(), language);
            hint = new(message.Position, Keys(quick.Key), Keys(details.Key), language == "de-de", Environment.TickCount64 + 500);
        }, (choice, _) =>
        {
            if (!choice.Accept(ref requestedUntil, Environment.TickCount64)) return;
            expires = Environment.TickCount64 + 30000;
            building = choice.Current == null;
            menu = choice;
            screen.Open();
        });
        Events.On<RenderFrameEvent>(DrawHint);
    }

    private void DrawHint(RenderFrameEvent frame)
    {
        if (frame.Capturing || hint is not { } current || Environment.TickCount64 >= current.Expires ||
            !frame.World.ToScreen(current.At, out var point)) return;
        float size = Math.Clamp(frame.Height / 50, 16, 40);
        float x = point.X + size, y = point.Y - size;
        if (current.Quick.Length > 0)
        {
            DrawKeys(frame.PlayHud, x, y, size, current.Quick, current.German ? "Modus" : "Mode");
            y += 1.4f * size;
        }
        if (current.Details.Length > 0) DrawKeys(frame.PlayHud, x, y, size, current.Details, "Details");
    }

    private static void DrawKeys(RenderDraw hud, float x, float y, float size, string[] keys, string label)
    {
        hud.GameText(x, y, label, GameTextStyle.Hint, size);
        for (int i = keys.Length - 1; i >= 0; i--)
        {
            var key = keys[i];
            float width = Math.Max(size, hud.MeasureText(key, size * .82f).Width + size * .46f);
            x -= width + size * .19f;
            hud.FillRect(x, y + 2, x + width, y + size + 2, new Color(10, 14, 25, 180), size * .18f);
            hud.FillRect(x, y, x + width, y + size, Color.White, size * .18f);
            hud.Text(x + width / 2, y + size / 2, key, new Color(15, 20, 33), size * .82f,
                TextAlign.Center, TextStyle.Plain, middle: true);
        }
    }

    private void DrawMenu(UiDraw ui)
    {
        if (menu is not { } choice || Environment.TickCount64 >= expires) { ui.CloseScreen(); return; }
        bool de = GameLanguage.Current == "de-de";
        string preset = de ? "Neue Türen" : "New doors";
        if (choice.Current != null)
        {
            float width = ui.Cursor.AvailWidth * .46f;
            if (ui.Selectable(de ? "Diese Tür" : "This door", !building, width)) building = false;
            ui.SameLine();
            if (ui.Selectable(preset, building, width)) building = true;
        }
        else ui.Text(preset);
        ui.Spacing();
        ui.Separator(building ? (de ? "Meine Bauvorgabe" : "My build preset") :
            (de ? "Wer öffnet automatisch?" : "Who opens automatically?"));
        if (building) Row(null, de ? "Keine Vorgabe" : "No preset");
        Row(Mode.Manual, de ? "Manuell" : "Manual");
        Row(Mode.Players, de ? "Nur Spieler" : "Players only");
        Row(Mode.All, de ? "Spieler + NPCs" : "Players + NPCs");
        Row(Mode.Barn, de ? "Spieler + zahme Tiere" : "Players + tame animals");
        Row(Mode.Animals, de ? "Spieler + NPCs + zahme Tiere" : "Players + NPCs + tame animals");
        Row(Mode.Survivors, de ? "Nur NPCs" : "NPCs only");
        ui.Separator();
        if (ui.Button(de ? "Abbrechen" : "Cancel", ui.Cursor.AvailWidth)) ui.CloseScreen();

        void Row(Mode? mode, string label)
        {
            bool active = mode == (building ? choice.Preset : choice.Current);
            if (!ui.Selectable(label + (active ? (de ? "   ·   aktiv" : "   ·   active") : ""),
                    active, 0, 40 * ui.Scale)) return;
            if (!active && Capabilities.Is("ui.command.server"))
            {
                string action = building ? "build" : $"pick {choice.Number}";
                _ = BlockUi.ExecuteOnServer($"ds {action} {mode?.ToString().ToLowerInvariant() ?? "off"}");
            }
            ui.CloseScreen();
        }
    }

    private KeyBinding Bind(string action, string key, string label) =>
        KeyBindings.Register("doorsense." + action, key, () =>
        {
            if (!Capabilities.Is("ui.command.server")) return;
            string command = "ds key " + action;
            if (action == "details")
            {
                if (!DoorMenu.BeginRequest(ref requestedUntil, Environment.TickCount64)) return;
                command += $" {Interlocked.Read(ref requestedUntil)}";
            }
            _ = BlockUi.ExecuteOnServer(command);
        }, label, "DoorSense");
}
