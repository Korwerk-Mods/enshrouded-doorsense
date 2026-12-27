using Kiln;
using Kiln.TestKit;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Xunit;

namespace Korwerk.DoorSense;

[CollectionDefinition("Kiln", DisableParallelization = true)]
public class KilnCollection;

[Collection("Kiln")]
public class ControlTests
{
    // In Kiln 33.37 kann die Namenssuche im Hintergrund beim ersten Harness
    // mit MissCaches.Rearm auf die Initialisierung von Content warten und umgekehrt.
    static ControlTests() => _ = Kiln.Content.Available;

    // Das TestKit bietet weder Weltprogramme noch Bauereignisse oder kiln.build.
    public sealed class ControlsOnly : DoorSense
    {
        internal override void RegisterWorld() { }
        internal override bool BuildAvailable => true;
        internal Guid? Site;
        internal override Guid? CurrentSite(Player player) => Site;

        // Das TestKit lässt AccountId auf 0. Jedes Testkonto braucht eine eindeutige ID.
        internal override (Player? Current, IReadOnlyList<Player> All) Roster(EntityId id)
        {
            var all = Players.All.Select(p => p with { AccountId = p.SteamId }).ToArray();
            return (all.SingleOrDefault(p => p.Entity == id), all);
        }
    }

    [Fact]
    public void ServerConfigCreatesLauncherSlidersAndReloadsOnlyConsistentValues()
    {
        using var kiln = new KilnHarness();
        var mod = kiln.Load<ControlsOnly>(new("korwerk-doorsense"));
        kiln.Step();
        Assert.True(mod.IsLoaded, mod.Error ?? kiln.DumpLogs());
        const string id = "korwerk-doorsense-server";
        string path = Path.Combine(kiln.ConfigDirectory, id + ".json");
        Assert.True(File.Exists(path), "DoorSense server config missing");
        using var schema = JsonDocument.Parse(File.ReadAllText(Path.Combine(kiln.ConfigDirectory, ".schema", id + ".json")));
        var fields = schema.RootElement.GetProperty("entries").EnumerateArray().ToDictionary(e => e.GetProperty("path").GetString()!);
        Assert.Equal(6, fields.Count);
        foreach (var (key, value) in new Dictionary<string, double>
        {
            ["openRadius"] = 2.8, ["largeOpenRadius"] = 3.4, ["hugeOpenRadius"] = 6,
            ["residentOpenRadius"] = 2.2, ["closeRadius"] = 3, ["closeDelaySeconds"] = 1
        })
        {
            var field = fields[key];
            Assert.Equal(value, field.GetProperty("default").GetDouble());
            Assert.True(field.GetProperty("step").GetDouble() > 0);
        }
        kiln.As(mod, () =>
        {
            var file = Assert.IsAssignableFrom<ConfigFile>(Config.Find(id));
            Assert.Equal(ConfigKind.Server, file.Kind);
            Assert.False(file.TrySet("openRadius", 0.9, out _));
            Assert.False(file.TrySet("largeOpenRadius", 6.1, out _));
            Assert.False(file.TrySet("residentOpenRadius", -1, out _));
            Assert.False(file.TrySet("closeRadius", 10.1, out _));
            Assert.False(file.TrySet("closeDelaySeconds", 0, out _));
            Assert.False(file.TrySet("closeDelaySeconds", double.NaN, out _));
            Assert.False(file.TrySet("hugeOpenRadius", 6.1, out _));
            File.WriteAllText(path, """{"openRadius": 3.2, "closeRadius": 3, "closeDelaySeconds": 2}""");
            file.Reload();
            Assert.True(kiln.HasLog("Ungültige Türabstände", "korwerk-doorsense"), kiln.DumpLogs());
            Assert.True(file.TrySet("closeRadius", 4, out var error), error);
            Assert.True(kiln.HasLog("120 Ticks", "korwerk-doorsense"), kiln.DumpLogs());
            File.WriteAllText(path, """{"closeDelaySeconds": 31, "openRadius": 0.2}""");
            file.Reload();
            Assert.Equal(1d, file.Get("openRadius"));
            Assert.True(kiln.HasLog("1800 Ticks", "korwerk-doorsense"), kiln.DumpLogs());
            File.WriteAllText(path, "{");
            file.Reload();
            Assert.NotNull(file.LastError);
            Assert.Equal(30d, file.Get("closeDelaySeconds"));
        });
    }

    [Fact]
    public void MissingSavesKeepsDefaults()
    {
        using var kiln = new KilnHarness();
        var mod = kiln.Load<ControlsOnly>(new("korwerk-doorsense"));
        kiln.Step();
        var player = new Player { SteamId = 76561198000000001 };
        kiln.As(mod, () => PlayerData.Set(player.SteamId, "controls", new DoorSense.Preferences(false, false)));
        Assert.False(kiln.As(mod, () => new DoorSense().GetBuilder(player).Display));
        kiln.Capabilities.Override("kiln.saves", false);
        Assert.False(kiln.Capabilities.Is("kiln.saves"));
        var b = kiln.As(mod, () => new DoorSense().GetBuilder(player));
        Assert.True(b.Display);
        Assert.True(b.Keys);
        var ada = kiln.Players.Join("Ada", player.SteamId, PlayerPermissions.EditBase);
        kiln.Step();
        ada.Say("/ds display");
        kiln.Step();
        kiln.Capabilities.ClearOverride("kiln.saves");
        Assert.False(kiln.As(mod, () => new DoorSense().GetBuilder(player).Keys));
    }

    [Fact]
    public void SneakIsPersonalAndAGuestCannotCloseTheBase()
    {
        using var kiln = new KilnHarness();
        var mod = kiln.Load<ControlsOnly>(new("korwerk-doorsense"));
        var guest = kiln.Players.Join("Gast");
        var ada = kiln.Players.Join("Ada", rights: PlayerPermissions.EditBase);
        kiln.Step();
        guest.Say("/ds sneak");
        ada.Say("/ds sneak");
        kiln.Step();
        Assert.Contains(guest.Chat, line => line.Text.Contains("sneak on"));
        Assert.Contains(ada.Chat, line => line.Text.Contains("sneak on"));
        var controls = new ControlsOnly();
        var person = kiln.As(mod, () => controls.Roster(guest.Entity).Current!);
        Assert.False(controls.PausesOpening(person, true));
        Assert.True(controls.ToggleSneak(person));
        Assert.True(controls.PausesOpening(person, true));
        Assert.True(controls.PausesOpening(person, null));
        Assert.False(controls.PausesOpening(person, false));
        Assert.False(controls.PausesOpening(person with { JoinedStep = person.JoinedStep + 1 }, true));
        Assert.True(controls.Occupied([(person.Entity, ModeTests.Door.Position)], ModeTests.Door));
        guest.Say("/ds close");
        ada.Say("/ds sneak");
        kiln.Step();
        Assert.Contains(guest.Chat, line => line.Text.Contains("Baurecht"));
        Assert.DoesNotContain(guest.Chat, line => line.Text.Contains("sneak off"));
        Assert.Contains(ada.Chat, line => line.Text.Contains("sneak off"));
    }

    [Fact]
    public void CloseChecksTheCallersBaseAndRightsAgainAtEachDoor()
    {
        using var kiln = new KilnHarness();
        var mod = kiln.Load<ControlsOnly>(new("korwerk-doorsense"));
        var ada = kiln.Players.Join("Ada", rights: PlayerPermissions.EditBase);
        var guest = kiln.Players.Join("Gast");
        kiln.Step();
        var controls = new ControlsOnly();
        var site = Guid.NewGuid();
        var neighbour = Guid.NewGuid();
        var player = kiln.As(mod, () => controls.Roster(ada.Entity).Current!);
        ada.Say("/ds close");
        kiln.Step();
        Assert.Contains(ada.Chat, line => line.Text.Contains("Baurecht"));
        Assert.False(controls.RequestClose(player));
        controls.Site = site;
        guest.Say("/ds close");
        kiln.Step();
        Assert.Contains(guest.Chat, line => line.Text.Contains("Baurecht"));
        bool Requested(Guid? home, Player[] roster, Mode mode = Mode.Players) =>
            !controls.CloseRequester(home, roster, ModeTests.Door, _ => mode).IsNone;
        Assert.False(Requested(site, [player]));
        Assert.True(controls.RequestClose(player));
        Assert.True(Requested(site, [player]));
        Assert.False(Requested(site, [player], Mode.Manual));
        Assert.False(Requested(neighbour, [player]));
        Assert.False(Requested(Guid.Empty, [player]));
        Assert.False(Requested(null, [player]));
        Assert.False(Requested(site, []));
        Assert.False(Requested(site, [player with { Permissions = default }]));
        Assert.False(Requested(site, [player with { JoinedStep = player.JoinedStep + 1 }]));
        controls.Site = neighbour;
        Assert.False(Requested(site, [player]));
        Assert.False(Requested(neighbour, [player]));
    }

    [Fact]
    public void CommandsRespectRightsAndUnload()
    {
        using var kiln = new KilnHarness();
        var mod = kiln.Load<ControlsOnly>(new("korwerk-doorsense"));
        var ada = kiln.Players.Join("Ada", rights: PlayerPermissions.EditBase, userGroupId: 1);
        var guest = kiln.Players.Join("Gast");
        kiln.Step();
        Assert.True(mod.IsLoaded, mod.Error ?? kiln.DumpLogs());
        Assert.True(kiln.HasLog(Environment.GetEnvironmentVariable("DOORSENSE_DRY_RUN") == "1"
            ? "Trockenlauf" : "Automatik aktiv", "korwerk-doorsense"));
        ada.Say("/ds display");
        guest.Say("/ds display");
        kiln.Step();
        Assert.Contains(ada.Chat, line => line.Text.Contains("display off"));
        Assert.Contains(guest.Chat, line => line.Text.Contains("Baurecht"));
        Assert.DoesNotContain(guest.Chat, line => line.Text.Contains("display off"));

        ada.Leave();
        kiln.Step();
        var ben = kiln.Players.Join("Ben", rights: PlayerPermissions.EditBase);
        kiln.Step();
        Assert.Equal(ada.Entity, ben.Entity);
        Assert.NotEqual(ada.SteamId, ben.SteamId);
        ben.Say("/ds keys");
        kiln.Step();
        Assert.Contains(ben.Chat, line => line.Text.Contains("display on · keys off"));
        ben.Leave();
        kiln.Step();
        var back = kiln.Players.Join("Ada", ada.SteamId, PlayerPermissions.EditBase);
        kiln.Step();
        back.Say("/ds build off");
        kiln.Step();
        var expected = Environment.GetEnvironmentVariable("DOORSENSE_DRY_RUN") == "1"
            ? "display on · keys on" : "display off · keys on";
        Assert.Contains(back.Chat, line => line.Text.Contains(expected));
        kiln.Unload(mod);
        Assert.False(kiln.RunCommand("ds").Found);
    }

    [Fact]
    public void ReusedEntityRejectsStaleWindowAndDropsPrompt()
    {
        using var kiln = new KilnHarness();
        var mod = kiln.Load<ControlsOnly>(new("korwerk-doorsense"));
        var ada = kiln.Players.Join("Ada", rights: PlayerPermissions.EditBase);
        kiln.Step();
        var controls = new ControlsOnly();
        var viewer = new ServerUiViewer(ada.Entity, ada.Name, ada.SteamId, ada.SteamId, false);
        kiln.As(mod, () =>
        {
            var reply = controls.Submit(viewer, "save", false, true, "off");
            Assert.True(reply.Ok, reply.Message);
            Assert.Contains("display off", reply.Message);
            var b = controls.GetBuilder(controls.Roster(ada.Entity).Current!);
            b.Prompt = new(ModeTests.Door, true, Environment.TickCount64 + 30000, 7);
        });
        ada.Leave();
        kiln.Step();
        var ben = kiln.Players.Join("Ben", rights: PlayerPermissions.EditBase);
        kiln.Step();
        Assert.Equal(ada.Entity, ben.Entity);
        kiln.As(mod, () =>
        {
            Assert.False(controls.Submit(viewer, "save", false, false, "off").Ok);
            var b = controls.GetBuilder(controls.Roster(ben.Entity).Current!);
            Assert.Null(b.Prompt);
            Assert.True(b.Display);
            Assert.True(b.Keys);
        });
    }
}
