#!/usr/bin/env bash
# Instalator pentru un VPS Ubuntu dedicat. Nu suprascrie configurații Caddy străine.
set -euo pipefail
umask 077
DOMAIN=""
ADMIN_USER="admin"
DEST="/opt/sp-pulse-connect"
DATA="/var/lib/sp-pulse-connect"
SVC_USER="sp-pulse-connect"
MARKER="# Managed by SP Pulse Connect"
while [[ $# -gt 0 ]]; do
  case "$1" in
    --domain) [[ $# -ge 2 ]] || exit 2; DOMAIN="$2"; shift 2 ;;
    --user) [[ $# -ge 2 ]] || exit 2; ADMIN_USER="$2"; shift 2 ;;
    *) echo "Argument neacceptat: $1 (parola se introduce interactiv)." >&2; exit 2 ;;
  esac
done
[[ $EUID -eq 0 ]] || { echo "Rulați cu sudo pe VPS." >&2; exit 1; }
[[ "$DOMAIN" =~ ^[a-zA-Z0-9]([a-zA-Z0-9.-]*[a-zA-Z0-9])?\.[a-zA-Z]{2,}$ && "$DOMAIN" != *..* ]] || { echo 'Domeniu DNS invalid.' >&2; exit 2; }
[[ "$ADMIN_USER" =~ ^[a-zA-Z0-9._-]{1,64}$ ]] || { echo 'Nume admin invalid.' >&2; exit 2; }
[[ "$(uname -m)" = x86_64 ]] || { echo 'Pachetul este linux-x64.' >&2; exit 1; }
. /etc/os-release
[[ "${ID:-}" = ubuntu ]] || { echo 'Este necesar Ubuntu.' >&2; exit 1; }
getent ahosts "$DOMAIN" >/dev/null || { echo 'Domeniul nu se rezolvă; corectați DNS înainte de instalare.' >&2; exit 1; }
SRC="$(cd "$(dirname "$0")" && pwd)"
[[ "$SRC" != "$DEST" && -f "$SRC/Server" && -f "$SRC/sp-pulse-connect.service" ]] || { echo 'Rulați din pachetul publicat, nu direct din /opt.' >&2; exit 1; }
if [[ -f /etc/caddy/Caddyfile ]] && ! grep -Fxq "$MARKER" /etc/caddy/Caddyfile; then
  echo 'Caddyfile preexistent neadministrat de SP Pulse Connect. Configurați manual reverse proxy-ul; nu s-a modificat nimic.' >&2; exit 1
fi
[[ -t 0 ]] || { echo 'Este necesar un terminal interactiv pentru parola panoului.' >&2; exit 2; }
read -rs -p "Parolă proprie pentru '$ADMIN_USER' (minim 12 caractere): " PASSWORD; echo
[[ ${#PASSWORD} -ge 12 ]] || { echo 'Parolă prea scurtă.' >&2; exit 2; }
read -rs -p 'Repetați parola: ' CONFIRM; echo
[[ "$PASSWORD" = "$CONFIRM" ]] || { echo 'Parolele diferă.' >&2; exit 2; }
unset CONFIRM
chmod +x "$SRC/Server"
HASH="$(printf '%s\n' "$PASSWORD" | "$SRC/Server" hash-password-stdin)"
unset PASSWORD
[[ "$HASH" =~ ^[A-Za-z0-9+/=]+$ ]] || { echo 'Hash invalid.' >&2; exit 1; }
# Caddy se instalează din repo-ul Ubuntu. Validăm configurația completă înainte de schimbări.
if ! command -v caddy >/dev/null; then
  apt-get update
  apt-get install -y caddy
fi
mkdir -p /etc/caddy
TMP_CADDY="$(mktemp)"
trap 'rm -f "$TMP_CADDY"' EXIT
cat > "$TMP_CADDY" <<CADDY
$MARKER
$DOMAIN {
    encode zstd gzip
    reverse_proxy 127.0.0.1:5080
}
CADDY
caddy validate --config "$TMP_CADDY" --adapter caddyfile
# Binar și configurare read-only pentru utilizatorul serviciului; doar data este scriibilă.
id "$SVC_USER" >/dev/null 2>&1 || useradd --system --home "$DATA" --shell /usr/sbin/nologin "$SVC_USER"
install -d -m 0750 -o root -g "$SVC_USER" "$DEST"
install -d -m 0700 -o "$SVC_USER" -g "$SVC_USER" "$DATA"
if systemctl is-active --quiet sp-pulse-connect; then systemctl stop sp-pulse-connect; fi
cp -a "$SRC/." "$DEST/"
rm -f "$DEST/appsettings.Development.json"
cat > "$DEST/appsettings.Production.json" <<JSON
{
  "Admin": { "User": "$ADMIN_USER", "PasswordHash": "$HASH" },
  "Storage": { "Root": "$DATA" },
  "Urls": "http://127.0.0.1:5080",
  "ReverseProxy": true,
  "AllowedHosts": "$DOMAIN"
}
JSON
chown -R root:"$SVC_USER" "$DEST"
chmod -R u+rwX,g+rX,g-w,o-rwx "$DEST"
chmod 0750 "$DEST/Server"
chmod 0640 "$DEST/appsettings.Production.json"
chown -R "$SVC_USER:$SVC_USER" "$DATA"
chmod 0700 "$DATA"
install -m 0644 "$SRC/sp-pulse-connect.service" /etc/systemd/system/sp-pulse-connect.service
install -m 0644 "$TMP_CADDY" /etc/caddy/Caddyfile
systemctl daemon-reload
systemctl enable --now sp-pulse-connect
systemctl is-active --quiet sp-pulse-connect
systemctl enable --now caddy
systemctl reload caddy
if command -v ufw >/dev/null && LC_ALL=C ufw status | grep -q 'Status: active'; then
  ufw allow 80/tcp
  ufw allow 443/tcp
fi
printf '\nServiciu pornit: https://%s\nVerificați DNS A/AAAA, porturile publice și certificatul TLS.\n' "$DOMAIN"
