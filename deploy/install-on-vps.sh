#!/usr/bin/env bash
# Instalator unic pentru serverul SP Pulse Connect pe Ubuntu Server.
# Rulați-l pe VPS, ca root, din folderul copiat (publish/Server-linux):
#
#   sudo ./install-on-vps.sh --domain pulse.exemplu.ro
#
# Face tot: utilizator de sistem, foldere, hash parolă admin, appsettings, serviciu systemd,
# Caddy (TLS + reverse proxy, certificat Let's Encrypt automat) și regulile de firewall ufw.
# Sigur de re-rulat: actualizează binarul și repornește serviciul.
set -euo pipefail

DOMAIN=""
ADMIN_USER="admin"
PASSWORD=""
DEST="/opt/sp-pulse-connect"
DATA="/var/lib/sp-pulse-connect"
SVC_USER="sp-pulse-connect"
PORT="5080"

while [[ $# -gt 0 ]]; do
  case "$1" in
    --domain)   DOMAIN="$2"; shift 2 ;;
    --user)     ADMIN_USER="$2"; shift 2 ;;
    --password) PASSWORD="$2"; shift 2 ;;
    --dest)     DEST="$2"; shift 2 ;;
    --data)     DATA="$2"; shift 2 ;;
    *) echo "Argument necunoscut: $1" >&2; exit 2 ;;
  esac
done

[[ $EUID -eq 0 ]] || { echo "Rulați cu sudo (ca root)." >&2; exit 1; }
[[ -n "$DOMAIN" ]] || { echo "Lipsește --domain <domeniul-vostru>." >&2; exit 2; }

SRC="$(cd "$(dirname "$0")" && pwd)"
[[ -f "$SRC/Server" ]] || { echo "Nu găsesc binarul 'Server' lângă script ($SRC). Rulați din folderul publish/Server-linux." >&2; exit 1; }

# Parola: din --password, altfel întreabă (nu merge dacă scriptul e redirecționat non-interactiv).
if [[ -z "$PASSWORD" ]]; then
  [[ -t 0 ]] || { echo "Dați parola cu --password '...' (intrare non-interactivă)." >&2; exit 2; }
  read -rs -p "Parolă administrator pentru '$ADMIN_USER': " PASSWORD; echo
  [[ -n "$PASSWORD" ]] || { echo "Parolă goală." >&2; exit 2; }
fi

echo ">> Utilizator de sistem și foldere..."
id "$SVC_USER" &>/dev/null || useradd --system --home "$DEST" --shell /usr/sbin/nologin "$SVC_USER"
mkdir -p "$DEST" "$DATA"

echo ">> Copiere fișiere server în $DEST..."
systemctl stop sp-pulse-connect 2>/dev/null || true
if [[ "$SRC" != "$DEST" ]]; then
  cp -r "$SRC/." "$DEST/"
fi
chmod +x "$DEST/Server"
rm -f "$DEST/appsettings.Development.json"

echo ">> Hash parolă + appsettings.Production.json..."
HASH="$("$DEST/Server" hash-password "$PASSWORD")"
cat > "$DEST/appsettings.Production.json" <<JSON
{
  "Admin": { "User": "$ADMIN_USER", "PasswordHash": "$HASH" },
  "Storage": { "Root": "$DATA" },
  "Urls": "http://127.0.0.1:$PORT",
  "ReverseProxy": true,
  "AllowedHosts": "*"
}
JSON
chmod 600 "$DEST/appsettings.Production.json"
chown -R "$SVC_USER:$SVC_USER" "$DEST" "$DATA"

echo ">> Serviciu systemd..."
cat > /etc/systemd/system/sp-pulse-connect.service <<UNIT
[Unit]
Description=SP Pulse Connect - server panou
After=network.target

[Service]
Type=simple
WorkingDirectory=$DEST
ExecStart=$DEST/Server
Restart=always
RestartSec=5
User=$SVC_USER
Group=$SVC_USER
Environment=ASPNETCORE_ENVIRONMENT=Production
NoNewPrivileges=true
ProtectSystem=full
PrivateTmp=true

[Install]
WantedBy=multi-user.target
UNIT
systemctl daemon-reload
systemctl enable --now sp-pulse-connect

echo ">> Caddy (TLS + reverse proxy)..."
if ! command -v caddy &>/dev/null; then
  apt-get install -y debian-keyring debian-archive-keyring apt-transport-https curl gnupg
  curl -1sLf 'https://dl.cloudsmith.io/public/caddy/stable/gpg.key' | gpg --dearmor -o /usr/share/keyrings/caddy-stable-archive-keyring.gpg
  curl -1sLf 'https://dl.cloudsmith.io/public/caddy/stable/debian.deb.txt' > /etc/apt/sources.list.d/caddy-stable.list
  apt-get update
  apt-get install -y caddy
fi
cat > /etc/caddy/Caddyfile <<CADDY
$DOMAIN {
    encode zstd gzip
    reverse_proxy 127.0.0.1:$PORT
    request_body {
        max_size 200MB
    }
}
CADDY
systemctl restart caddy

echo ">> Firewall (dacă ufw e activ)..."
if command -v ufw &>/dev/null && ufw status | grep -q "Status: active"; then
  ufw allow 80/tcp  || true
  ufw allow 443/tcp || true
fi

cat <<DONE

================================================================
Gata. Serverul rulează ca serviciu, în spatele Caddy (HTTPS).

  Panou:   https://$DOMAIN
  Admin:   $ADMIN_USER
  Log:     journalctl -u sp-pulse-connect -f
  Date:    $DATA   (faceți backup aici: sp-pulse-connect.db + capturi)

Verificați:
  - DNS: $DOMAIN -> IP-ul acestui VPS (înregistrare A/AAAA)
  - Porturile 80 și 443 deschise în firewall-ul providerului
  - Caddy obține certificatul la prima accesare a https://$DOMAIN

Apoi, în panou -> Setări: puneți codul de înscriere, iar în
Actualizări: publicați o versiune de agent. Pe PC-urile angajaților:
  .\install-agent.ps1 -Server https://$DOMAIN -Secret <cod>
================================================================
DONE
