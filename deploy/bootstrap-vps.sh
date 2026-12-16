#!/usr/bin/env bash
# Nu instala automat release-uri vechi, neauditate, din producție.
set -euo pipefail
echo 'Bootstrap-ul vechi este dezactivat. Folosiți un artefact CI verificat și docs/INSTALARE.md.' >&2
exit 1
