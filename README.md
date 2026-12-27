<img src="doorsense.svg" width="112" alt="Korwerk DoorSense">

# DoorSense – Smart Automatic Doors

[Deutsch](README.de.md) · [Release notes / Versionshinweise](RELEASE.md) · [MIT](LICENSE)

Walk straight towards a door you built and look at it. DoorSense can open it before the **E** prompt appears. By default, large doors open from up to 3.4 metres away. Small doors and enabled irrigation gates use a range of 2.8 metres. For the Huge Crypt Door and Huge Ancient Door, the range increases with your running speed up to 6 metres. Once everyone has moved away, the door closes behind you. Players join with the unmodified game.

An unofficial Enshrouded community mod by Korwerk for Windows dedicated servers. Not affiliated with Keen Games.

## Before you install

Both **DoorSense 0.6.0** packages require mod API 0.2.79 or later. We checked the server configuration in a dry run with 0.5.0-alpha.1 and [Kiln 33.37](https://github.com/frostdev-ops/kiln/releases/tag/v0.2.0-dev.33.37). Multiplayer remains unverified. Try the update on a separate copy first. Back up the world together with `enshrouded_server.json`, `kiln/config/`, `kiln/mods/` and `kiln/data/`. Saved door modes belong to the matching world revision.

1. Stop the empty test server and back up the world, configuration and mods. Install the matching Kiln runtime on the server following the [Kiln instructions](https://frostdev.io/kiln/wiki/servers).
2. Compare the ZIP's SHA-256 with the published checksum. Extract the ZIP once. Put the unopened `.kiln` file in `kiln/mods/` on the server. Remove older versions and other door controllers first.
3. For a dry run, start the server with `DOORSENSE_DRY_RUN=1` in its environment. Approach a closed door, then step back several metres. Look for “würde öffnen” and “würde schließen” in the German server log. The door should stay closed. Kiln still tracks the world revision during a dry run. Replacing a door clears its old mode.
4. Stop the empty server, unset the variable and restart. Check for “Automatik aktiv”. Walk through a door, move away and try manual interaction with **E**.

## Server distances and closing delay

After the first start, look for `korwerk-doorsense-server` in your server's configs in the Kiln launcher. [Kiln](https://github.com/frostdev-ops/kiln/blob/v0.2.0-dev.33.37/docs/kiln/config.md) generates the form schema. You can also edit `kiln/config/korwerk-doorsense-server.json` directly. If your profile uses a custom config directory, look there instead. These settings apply to everyone.

| Field | Effect | Default | Range |
| --- | --- | ---: | ---: |
| `openRadius` | Players at regular doors | 2.8 m | 1–6 m |
| `largeOpenRadius` | Large doors and base range for huge gates | 3.4 m | 1–6 m |
| `hugeOpenRadius` | Maximum lead distance when running towards huge gates | 6 m | 1–6 m |
| `residentOpenRadius` | Automatic opening for NPCs and tame animals | 2.2 m | 1–6 m |
| `closeRadius` | Area that must be clear before closing | 3 m | 1.5–10 m |
| `closeDelaySeconds` | Wait after the last occupant leaves | 1 s | 0.25–30 s |

Keep `openRadius ≤ largeOpenRadius ≤ hugeOpenRadius`. The closing radius must exceed both `openRadius` and `residentOpenRadius`. Large doors and huge gates can open earlier. If a gate closes while you are approaching it, increase the closing radius or delay.

Kiln reloads the file while the server runs and clamps numbers to their allowed ranges. If the radii conflict, DoorSense keeps the last valid set or uses the defaults at startup. Check the server log for the active values. After a change or someone returning, the full delay starts again once the area is clear. DoorSense rounds up to whole game ticks (60 per second).

Set `"closeDelaySeconds": 2` for a two-second delay. To reset all values, stop the server and move the file out of the config directory. Kiln recreates it at the next start. Saved door modes are unaffected.

## Choose a door mode

You need permission to build, text chat enabled and a clear view of the door from within four metres. The mode controls who can trigger automatic opening. You can still use **E**. Wild animals and enemies never trigger a door.

| Mode | Who opens the door automatically? |
| --- | --- |
| `players` | Players only. This is the default for supported doors except irrigation gates. |
| `all` | Those players and the base’s survivors, including crafters |
| `barn` | Players and tame animals whose home is in this base. Passing NPCs do not trigger the door. |
| `animals` | Players, survivors and [tame animals](https://github.com/frostdev-ops/kiln/blob/v0.2.0-dev.33.34/docs/kiln/services/animals.md) whose home is in this base |
| `survivors` | Only survivors who live in this base |
| `manual` | Nobody |

With **DoorSense Keys**, placing a door never opens a menu. To edit a door, equip the construction hammer and keep aiming at it until you choose. The prompt shows your actual bindings.

- **Ctrl+F7** cycles from Manual to Players only, Players + NPCs, Players + tame animals, Players + NPCs + tame animals, then back to Manual.
- **Ctrl+F8** opens the details. Under “This door” you can also select “NPCs only”. The next quick switch takes you to Manual. Press **Esc** to cancel.
- Under “New doors”, select or clear your personal build preset. Holding a door or aiming the hammer away from an editable door takes you straight to the preset when you press **Ctrl+F8**.

Without the add-on, a private chat prompt appears after you place a door or target one with the hammer. Click a mode with [Kiln chat](https://github.com/frostdev-ops/kiln/blob/v0.2.0-dev.33.34/docs/kiln/services/chat.md). Without Kiln, type the command shown with the prompt number and one mode, for example `/ds pick 7 all`. Use `/ds door` to show the prompt again. Only the latest door choice works, once, for 30 seconds.

Use `/ds build manual` to set each door you place to manual. Substitute any mode or use `/ds build off` to return to individual selection. Your preset ends when you leave the server or spend two seconds without a hammer or door selected. Kiln [saves door modes with the world](https://github.com/frostdev-ops/kiln/blob/v0.2.0-dev.33.34/docs/kiln/services/saves.md). Check the mode again after replacing a door.

Both **irrigation gates** start in Manual mode and ignore your build preset. To enable automation for one gate, aim the hammer at it and press **Ctrl+F7** for Players only or choose a mode under “This door” with **Ctrl+F8**.

## Building, sneaking and leaving your base

**Construction hammer.** Aim at a door you can edit to pause automatic opening and closing for that door. Other doors keep working. Look away or use **E** to pass through. You can still dismantle the door. The server checks your dismantle target first, then your interaction target. Distance and line of sight use your character because the server cannot reliably verify a separate build camera and its view.

**`/ds sneak`** toggles a personal setting until you leave the server. Guests can use it too. With “sneak on”, you won't trigger doors while crouching. Others can still open them. Standing in the doorway keeps it open.

**`/ds close`** skips the closing delay once for clear doors in your current base. You need permission to build there. Only confirmed automatic openings qualify. Doors opened by hand, doors in Manual mode, protected doors and uncertain passages are excluded. Occupied doors still wait for the usual delay once everyone leaves.

Kiln treats overlapping altar zones as one base. Both leaves of the boreal wood double door share one state. Two separately built doors remain independent.

## Prompts and shortcuts

Use `/ds` to see your settings, `/ds display` to toggle automatic prompts and `/ds keys` to toggle server handling of shortcuts. With Kiln, find these settings and your build preset under **Server → DoorSense**.

For shortcuts, install Kiln and [DoorSense Keys](#doorsense-keys-on-the-client) on your client. Rebind or clear shortcuts under **Key bindings → DoorSense**. **Ctrl+F9** toggles prompts. To uninstall, close the game and remove Keys from your profile or game folder.

## Which doors respond?

- DoorSense also recognises round doors, garden gates and double doors in your building zone. Locked, secret and detected wired doors are excluded.
- A door can open early if you look and move towards the same visible door. If you turn away at the last moment, it may already be open. An existing **E** target takes priority. For swinging doors, the opening direction depends on which side you approach from. The door can close after you walk around a corner.
- In “Players only” and “Players + tame animals”, DoorSense also prevents residents of your base from opening the door themselves. Make sure residents have another way to reach their beds.
- In the three modes that include NPCs, residents can open a door themselves. When DoorSense can identify that interaction, it closes the door behind them. In Manual mode, DoorSense starts no new automatic openings. If it opened the door before you switched modes, it may still close it once.
- By default, characters and animals within 3 metres keep the door open. DoorSense closes it after the area has been clear for about a second. If it loses track of the opener or door state, it may leave the door open.
- If you open a door with **E**, DoorSense leaves it open. After closing a door by hand, leave the area before approaching again. Registered protection zones or protected objects can disable automation across the world. Avoid other mods that control doors or override interaction permissions.

## Updates and removal

### DoorSense Keys on the client

Keys versions up to and including 0.5.0-alpha.1 have no GitHub update source. Update once by hand. Skip Keys if you don't use shortcuts.

1. Close the game. Back up your old Keys file outside `kiln/mods/`, or note the version in your profile and keep the old ZIP.
2. Download the **Keys ZIP** from [GitHub Releases](https://github.com/Korwerk-Mods/enshrouded-doorsense/releases), starting with `korwerk-doorsense-keys-0.5.0-alpha.2.zip`. Check its SHA-256 against `SHA256SUMS`.
3. For update notices, remove the old copy from your game folder and import the ZIP through **Play → Add** in the launcher. Select the new Keys version in your profile. If you prefer the game folder, extract the ZIP once and replace the old `.kiln` file in `kiln/mods/`. Use only one installation method.
4. After launch, check `kiln/logs/kiln.log` for exactly one load of `korwerk-doorsense-keys` at the selected version.

To roll back, close the game. Select the previous profile version or import the old ZIP again. If you originally used the game folder, remove the new copy from the profile or folder and put the backup back in place.

[Kiln 33.37 checks](https://github.com/frostdev-ops/kiln/blob/v0.2.0-dev.33.37/docs/kiln/modding/updates.md) the newest version in your Library. It skips files that exist only in the game folder. The [server view](https://github.com/frostdev-ops/kiln/blob/v0.2.0-dev.33.37/launcher/src/pages/servers/serverModUpdates.ts) also needs a matching Library entry. A source you set yourself or a Nexus Catalog install takes priority over the package's source. A GitHub notice links to the download page. Kiln's own update banner is for the launcher and runtime.

### DoorSense on the server

Use the ZIP without `-keys` in the name. After the update, check the server log for `korwerk-doorsense` loading at the selected version.

Check [GitHub Releases](https://github.com/Korwerk-Mods/enshrouded-doorsense/releases) for releases and checksums. Stop the empty server and wait for the final save. Back up the world, configuration, mods and Kiln data together. Replace the old file, restart and repeat the checks. Remove the prototype `indy-door` manually because its ID differs. To uninstall, remove DoorSense while stopped and restart. Check manual doors after rejoining. To roll back, restore the previous compatible version and, if necessary, the matching backup.

[Report a problem](https://github.com/Korwerk-Mods/enshrouded-doorsense/issues) with game, Kiln and mod versions, door type, other mods and steps to reproduce. Omit private data and raw logs.

## Build from source

On Linux x64 with .NET SDK 10.0.405, Bash, curl, jq, unzip, diffutils and coreutils, run `bash build.sh` here. It verifies the [Kiln 33.37](https://github.com/frostdev-ops/kiln/releases/tag/v0.2.0-dev.33.37) downloads, restores locked NuGet dependencies, runs both test modes and checks the manifests, door program and archives in `.local/dist/`.

With Python 3 installed, run `bash coverage.sh` afterwards for separate Cobertura reports under `.local/coverage.*/` for normal operation (`0`) and dry run (`1`). The `DoorSense` figures cover the server mod only. The TestKit does not run the in-game world program.
