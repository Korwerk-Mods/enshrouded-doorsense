#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
version=0.2.0-dev.33.37
cli=kiln-$version-linux-x86_64
mkdir -p .local/kiln
(
  cd .local/kiln
  for file in Kiln.{Api,Sdk,TestKit}."$version".nupkg "$cli"; do
    if [[ ! -f $file ]]; then
      curl -fsSL --retry 2 -o "$file" "https://github.com/frostdev-ops/kiln/releases/download/v$version/$file"
    fi
  done
  sha256sum -c ../../kiln.sha256
  chmod u+x "$cli"
)
export NUGET_PACKAGES="$PWD/.local/packages"
tests=tests/DoorSense.Tests.csproj
for project in "$tests" keys/DoorSenseKeys.csproj; do
  dotnet restore "$project" --locked-mode --artifacts-path .local/build -p:NuGetAudit=true -p:NuGetAuditMode=all -warnaserror
done
DOORSENSE_DRY_RUN=0 dotnet test "$tests" -c Release --artifacts-path .local/build --no-restore -warnaserror
DOORSENSE_DRY_RUN=1 dotnet test "$tests" -c Release --artifacts-path .local/build --no-build
dotnet build src/DoorSense.csproj -c Release --artifacts-path .local/build --no-restore -warnaserror \
  -t:KilnPack -p:KilnPackageOutputPath=../.local/dist
dotnet build keys/DoorSenseKeys.csproj -c Release --artifacts-path .local/build --no-restore -warnaserror \
  -t:KilnPack -p:KilnPackageOutputPath=../.local/dist
.local/kiln/"$cli" lint .local/build/bin/DoorSense/release/kiln.{mod,programs}.json \
  .local/build/bin/DoorSenseKeys/release/kiln.mod.json
bash verify.sh
