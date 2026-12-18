#!/usr/bin/env bash
# Regenerate the README screenshots from the demo page (fictional data). Needs Chrome/Chromium.
set -euo pipefail
cd "$(dirname "$0")"
python3 -I make-demo.py
CHROME=$(command -v google-chrome chromium chromium-browser | head -1)
shoot() { # name query width height
  "$CHROME" --headless=new --disable-gpu --hide-scrollbars --virtual-time-budget=4000 \
    --window-size="$3,$4" --screenshot="$PWD/$1.png" "file://$PWD/demo.html$2" 2>/dev/null
}
shoot dashboard "" 1100 1250
shoot recent-runs "?tab=runs" 1100 1000
shoot setup-warning "?warn=1" 1100 600
ls -la *.png
