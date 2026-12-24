#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
here="$PWD"
dest=${1:?Usage: bash prepare-host.sh NEW_CHECKOUT_DIRECTORY}
[[ ! -e "$dest" ]] || { echo "Destination must not exist"; exit 1; }
git clone --no-checkout https://github.com/AngelAuraMC/Amethyst-iOS.git "$dest"
git -C "$dest" checkout --detach f98c4133c72d39e06ceac42b57cc4477c52105fc
git -C "$dest" submodule update --init --recursive
python3 "$here/prepare-host.py" "$dest"
echo "Prepared native host: $dest"
