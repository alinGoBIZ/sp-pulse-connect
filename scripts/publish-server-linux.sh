#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
command -v dotnet >/dev/null || { echo "Instalați .NET 10 SDK." >&2; exit 1; }
dotnet --list-sdks | grep -q '^10\.' || { echo "Lipsește .NET 10 SDK." >&2; exit 1; }
out="${1:-publish/Server-linux}"
mkdir -p "$out"
dotnet publish src/Server -c Release -r linux-x64 --self-contained true -o "$out"
rm -f "$out/appsettings.Development.json"
cp deploy/sp-pulse-connect.service deploy/Caddyfile deploy/install-on-vps.sh "$out/"
cp deploy/appsettings.Production.sample.json "$out/appsettings.Production.json"
chmod +x "$out/Server" "$out/install-on-vps.sh"
printf 'Pachet: %s\n' "$out"
