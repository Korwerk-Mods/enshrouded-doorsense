using Kiln;
using Kiln.TestKit;
using System;
using System.Collections.Generic;
using System.Linq;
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

        // Das TestKit lässt AccountId auf 0. Jedes Testkonto braucht eine eindeutige ID.
        internal override (Player? Current, IReadOnlyList<Player> All) Roster(EntityId id)
        {
            var all = Players.All.Select(p => p with { AccountId = p.SteamId }).ToArray();
            return (all.SingleOrDefault(p => p.Entity == id), all);
        }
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
