#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
version=0.2.0-dev.33.34
mkdir -p .local/kiln
(
  cd .local/kiln
  for file in Kiln.{Api,Sdk,TestKit}."$version".nupkg; do
    if [[ ! -f $file ]]; then
      curl -fsSL --retry 2 -o "$file" "https://github.com/frostdev-ops/kiln/releases/download/v$version/$file"
    fi
  done
  sha256sum -c ../../kiln.sha256
)
export NUGET_PACKAGES="$PWD/.local/packages"
tests=tests/DoorSense.Tests.csproj
dotnet restore "$tests" --artifacts-path .local/build -p:NuGetAudit=true -p:NuGetAuditMode=all -warnaserror
dotnet test "$tests" -c Release --artifacts-path .local/build --no-restore
dotnet build src/DoorSense.csproj -c Release --artifacts-path .local/build --no-restore \
  -t:KilnPack -p:KilnPackageOutputPath=../.local/dist
dotnet build keys/DoorSenseKeys.csproj -c Release --artifacts-path .local/build -warnaserror \
  -t:KilnPack -p:KilnPackageOutputPath=../.local/dist
bash verify.sh
