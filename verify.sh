#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
export LC_ALL=C
base=korwerk-doorsense-0.5.0-alpha.1
mod=.local/dist/$base.kiln
zip=.local/dist/$base.zip

unzip -tq "$zip"
unzip -tq "$mod"
diff -u <(echo "$base.kiln") <(unzip -Z1 "$zip")
unzip -p "$zip" "$base.kiln" | cmp - "$mod"
diff -u <(printf '%s\n' DoorSense.dll LICENSE kiln.gametypes.json kiln.mod.json kiln.programs.json) \
        <(unzip -Z1 "$mod" | sort)
unzip -p "$mod" DoorSense.dll | cmp - .local/build/bin/DoorSense.Tests/release/DoorSense.dll
unzip -p "$mod" LICENSE | cmp - LICENSE
unzip -p "$mod" kiln.programs.json | jq -se 'length == 2 and .[0] == .[1]' src/kiln.programs.json -
unzip -p "$mod" kiln.mod.json | jq -e '
  .id == "korwerk-doorsense" and .name == "Korwerk DoorSense" and
  .version == "0.5.0-alpha.1" and .authors == ["Korwerk"] and .license == "MIT" and
  .apiVersion == "0.2.79" and .entryAssembly == "DoorSense.dll" and .side == "server" and .clients == "none" and
  .updates.provider == "github" and .updates.repository == "Korwerk-Mods/enshrouded-doorsense" and
  (.updates.tagPattern // "v{version}") == "v{version}" and
  .updates.asset == "korwerk-doorsense-{version}.zip" and .updates.channel == "prerelease"
  or error("Unexpected DoorSense manifest or update source")'
keys=korwerk-doorsense-keys-0.5.0-alpha.1
addon=.local/dist/$keys.kiln
diff -u <(echo "$keys.kiln") <(unzip -Z1 ".local/dist/$keys.zip")
unzip -p ".local/dist/$keys.zip" "$keys.kiln" | cmp - "$addon"
diff -u <(printf '%s\n' DoorSenseKeys.dll LICENSE kiln.mod.json) <(unzip -Z1 "$addon" | sort)
unzip -p "$addon" LICENSE | cmp - LICENSE
unzip -p "$addon" DoorSenseKeys.dll | cmp - .local/build/bin/DoorSenseKeys/release/DoorSenseKeys.dll
unzip -p "$addon" kiln.mod.json | jq -e '
  .id == "korwerk-doorsense-keys" and .version == "0.5.0-alpha.1" and .license == "MIT" and
  .apiVersion == "0.2.79" and .entryAssembly == "DoorSenseKeys.dll" and .side == "client" and .clients == "none"'
(cd .local/dist && sha256sum "$base.kiln" "$base.zip" "$keys.kiln" "$keys.zip" | tee SHA256SUMS)
