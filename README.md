<img src="doorsense.svg" width="112" alt="Korwerk DoorSense">

# DoorSense – Smart Automatic Doors

[Deutsch](README.de.md) · [Release notes / Versionshinweise](RELEASE.md) · [MIT](LICENSE)

Walk up to a door you built and look at it. When the game offers you that door as your interaction target, DoorSense can open it before you press **E**. Once everyone has moved away, the door closes behind you. Players join with the unmodified game.

An unofficial Enshrouded community mod by Korwerk for Windows dedicated servers. Not affiliated with Keen Games.

## Before you install

**0.3.0-beta.1 is a preview. Multiplayer is unverified.** The previous prototype was tested with one player on dedicated server build 27410843, Steam client 27410447 and [Kiln 0.2.0-dev.33.34](https://github.com/frostdev-ops/kiln/releases/tag/v0.2.0-dev.33.34). This is the reference setup for the beta. Test on a separate copy before using an existing world.

1. Stop the empty test server and back up the world, configuration and mods. Install the matching Kiln runtime on the server following the [Kiln instructions](https://frostdev.io/kiln/wiki/servers).
2. Compare the ZIP's SHA-256 with the published checksum. Extract the ZIP once. Put the unopened `.kiln` file in `kiln/mods/` on the server. Remove older versions and other door controllers first.
3. For a dry run, start the server with `DOORSENSE_DRY_RUN=1` in its environment. Approach a closed door, then step back several metres. Look for “würde öffnen” and “würde schließen” in the German server log. The door should stay closed.
4. Stop the empty server, unset the variable and restart. Check for “Automatik aktiv”. Walk through a door, move away and try manual interaction with **E**.

## Which doors respond?

- Standard small and large crafted doors in a building zone need a clear line of sight and a matching interaction target. A door behind you can stay shut. Locked, secret and detected wired doors are excluded.
- Within 3 metres, nearby characters and animals can keep a door open. DoorSense waits about a second after the area clears. It only closes doors it opened itself and may leave them open if it loses track of the opener or door state.
- Manual use takes priority. After closing a door by hand, leave the area before approaching again. Registered protection zones or protected objects can disable automation across the world. Avoid other mods that control doors or override interaction permissions.

## Updates and removal

Check [GitHub Releases](https://github.com/Korwerk-Mods/enshrouded-doorsense/releases) for beta and stable builds. Back up first. Stop the empty server and replace the old file, then restart and repeat the checks. Remove the prototype `indy-door` manually because its ID differs. To uninstall, remove DoorSense while stopped and restart. Check manual doors after rejoining. To roll back, restore the previous compatible version and, if necessary, the matching backup.

[Report a problem](https://github.com/Korwerk-Mods/enshrouded-doorsense/issues) with game, Kiln and mod versions, door type, other mods and steps to reproduce. Omit private data and raw logs.

## Build from source

On Linux x64 with .NET SDK 10.0.405, Bash, curl, jq, unzip, diffutils and coreutils, run `bash build.sh` here in a fresh checkout. The script verifies the [Kiln SDK, API and TestKit](https://github.com/frostdev-ops/kiln/blob/v0.2.0-dev.33.34/LICENSE), restores test dependencies from NuGet, runs the tests and verifies the archives in `.local/dist/`. These dependencies are not bundled. The offline tests do not run the in-game world program.
