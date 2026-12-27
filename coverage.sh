#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
export NUGET_PACKAGES="$PWD/.local/packages"
reports=$(mktemp -d .local/coverage.XXXXXXXX)
dotnet restore tests --locked-mode --artifacts-path .local/diagnose -warnaserror
dotnet build tests -c Release --artifacts-path .local/diagnose --no-restore -p:DebugType=portable -warnaserror
for dry in 0 1; do
  DOORSENSE_DRY_RUN=$dry dotnet test tests -c Release --artifacts-path .local/diagnose --no-build \
    --collect 'Code Coverage;Format=Cobertura' --results-directory "$reports/$dry"
  echo "DOORSENSE_DRY_RUN=$dry"
  python3 coverage_report.py "$reports/$dry"/*/*.cobertura.xml
done
