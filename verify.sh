#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
export LC_ALL=C
version=0.5.0-alpha.2
base=korwerk-doorsense-$version
mod=.local/dist/$base.kiln
zip=.local/dist/$base.zip

verify_manifest() {
  unzip -p "$1" kiln.mod.json | jq -se --arg version "$version" --arg id "$2" \
    --arg name "$3" --arg assembly "$4" --arg side "$5" '
    length == 1 and (.[0] |
      .id == $id and .name == $name and .version == $version and
      .authors == ["Korwerk"] and .license == "MIT" and .apiVersion == "0.2.79" and
      .entryAssembly == $assembly and .side == $side and .clients == "none" and
      .updates.provider == "github" and .updates.repository == "Korwerk-Mods/enshrouded-doorsense" and
      (.updates.tagPattern == null or .updates.tagPattern == "v{version}") and
      .updates.asset == ($id + "-{version}.zip") and .updates.channel == "prerelease")
    or error("Unexpected manifest or update source for " + $id)'
}

unzip -tq "$zip"
unzip -tq "$mod"
diff -u <(echo "$base.kiln") <(unzip -Z1 "$zip")
unzip -p "$zip" "$base.kiln" | cmp - "$mod"
diff -u <(printf '%s\n' DoorSense.dll LICENSE kiln.gametypes.json kiln.mod.json kiln.programs.json) \
        <(unzip -Z1 "$mod" | sort)
unzip -p "$mod" DoorSense.dll | cmp - .local/build/bin/DoorSense.Tests/release/DoorSense.dll
unzip -p "$mod" LICENSE | cmp - LICENSE
unzip -p "$mod" kiln.programs.json | jq -se 'length == 2 and .[0] == .[1]' src/kiln.programs.json -
verify_manifest "$mod" korwerk-doorsense "Korwerk DoorSense" DoorSense.dll server
keys=korwerk-doorsense-keys-$version
addon=.local/dist/$keys.kiln
diff -u <(echo "$keys.kiln") <(unzip -Z1 ".local/dist/$keys.zip")
unzip -p ".local/dist/$keys.zip" "$keys.kiln" | cmp - "$addon"
diff -u <(printf '%s\n' DoorSenseKeys.dll LICENSE kiln.mod.json) <(unzip -Z1 "$addon" | sort)
unzip -p "$addon" LICENSE | cmp - LICENSE
unzip -p "$addon" DoorSenseKeys.dll | cmp - .local/build/bin/DoorSenseKeys/release/DoorSenseKeys.dll
verify_manifest "$addon" korwerk-doorsense-keys "DoorSense Keys" DoorSenseKeys.dll client
(cd .local/dist && sha256sum "$base.kiln" "$base.zip" "$keys.kiln" "$keys.zip" | tee SHA256SUMS)
