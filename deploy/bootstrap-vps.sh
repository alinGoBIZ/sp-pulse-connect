#!/usr/bin/env bash
# Bootstrap remot: descarcă pachetul de server dintr-un GitHub Release și rulează instalatorul.
# Se folosește într-o singură comandă pe VPS (Ubuntu Server). Vezi docs/INSTALARE.md.
#
# Repo PUBLIC (fără token):
#   curl -fsSL https://raw.githubusercontent.com/OWNER/REPO/main/deploy/bootstrap-vps.sh \
#     | sudo bash -s -- --repo OWNER/REPO --domain monitorizare.exemplu.ro
#
# Repo PRIVAT (token read-only pe repo):
#   curl -fsSL -H "Authorization: Bearer $TOKEN" \
#     https://api.github.com/repos/OWNER/REPO/contents/deploy/bootstrap-vps.sh \
#     -H "Accept: application/vnd.github.raw" \
#     | sudo bash -s -- --repo OWNER/REPO --token "$TOKEN" --domain monitorizare.exemplu.ro
set -euo pipefail

REPO=""
VERSION="latest"
TOKEN=""
ASSET="monitorizare-server-linux-x64.tar.gz"
PASSTHRU=()

while [[ $# -gt 0 ]]; do
  case "$1" in
    --repo)    REPO="$2"; shift 2 ;;
    --version) VERSION="$2"; shift 2 ;;
    --token)   TOKEN="$2"; shift 2 ;;
    *) PASSTHRU+=("$1"); shift ;;   # restul merge la install-on-vps.sh (ex. --domain, --password)
  esac
done

[[ $EUID -eq 0 ]] || { echo "Rulați cu sudo (ca root)." >&2; exit 1; }
[[ -n "$REPO" ]] || { echo "Lipsește --repo OWNER/REPO." >&2; exit 2; }
command -v curl >/dev/null || { echo "curl lipsește: sudo apt install -y curl" >&2; exit 1; }
command -v tar  >/dev/null || { echo "tar lipsește." >&2; exit 1; }

WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT
TARBALL="$WORK/$ASSET"

echo ">> Descărcare $ASSET ($VERSION) din $REPO..."
if [[ -n "$TOKEN" ]]; then
  # Repo privat: prin API, cu token. Găsim id-ul asset-ului, apoi îl luăm ca octet-stream.
  command -v python3 >/dev/null || { echo "python3 lipsește (necesar pentru repo privat): sudo apt install -y python3" >&2; exit 1; }
  relpath="releases/latest"; [[ "$VERSION" != "latest" ]] && relpath="releases/tags/$VERSION"
  json="$(curl -fsSL -H "Authorization: Bearer $TOKEN" -H "Accept: application/vnd.github+json" "https://api.github.com/repos/$REPO/$relpath")"
  asset_id="$(printf '%s' "$json" | python3 -c "import sys,json; a=[x for x in json.load(sys.stdin).get('assets',[]) if x['name']=='$ASSET']; print(a[0]['id'] if a else '')")"
  [[ -n "$asset_id" ]] || { echo "Asset-ul $ASSET nu există în release ($VERSION)." >&2; exit 1; }
  curl -fL -H "Authorization: Bearer $TOKEN" -H "Accept: application/octet-stream" \
    "https://api.github.com/repos/$REPO/releases/assets/$asset_id" -o "$TARBALL"
else
  # Repo public: URL direct, fără token.
  if [[ "$VERSION" == "latest" ]]; then
    url="https://github.com/$REPO/releases/latest/download/$ASSET"
  else
    url="https://github.com/$REPO/releases/download/$VERSION/$ASSET"
  fi
  curl -fL "$url" -o "$TARBALL"
fi

echo ">> Dezarhivare și pornire instalator..."
mkdir -p "$WORK/pkg"
tar xzf "$TARBALL" -C "$WORK/pkg"
chmod +x "$WORK/pkg/install-on-vps.sh"
exec "$WORK/pkg/install-on-vps.sh" "${PASSTHRU[@]}"
