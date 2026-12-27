#!/bin/bash
# Downloads the validators for tools/validate.sh in fixed versions and checks their hashes.
#
#   tools/get-validators.sh <folder>
set -euo pipefail
if [ $# -ne 1 ]; then
  echo "Usage: $0 <folder>" >&2
  exit 2
fi
mkdir -p "$1"
cd "$1"

download() {
  local hash="$1" url="$2" file
  file="$(basename "$url")"
  if ! echo "$hash *$file" | sha256sum --check --status 2>/dev/null; then
    curl --fail --silent --show-error --location --retry 3 --output "$file" "$url"
    echo "$hash *$file" | sha256sum --check
  fi
}

github=https://github.com
download 799e64befca97d4080e03608c80b85dd5a5ecc5f4ae4f35d1116ec2855b9a7c9 \
  "$github/itplr-kosit/validator/releases/download/v1.6.3/validator-1.6.3-standalone.jar" &
kosit=$!
download 2530cd107c414511c5d0462ec10f886910395abfca820db82e83d70bf01221a8 \
  "$github/itplr-kosit/validator-configuration-xrechnung/releases/download/v2026-08-31/xrechnung-3.0.2-validator-configuration-2026-08-31.zip" &
rules=$!
download 731ec37f62048202ca28b0d05c4e66ec96363acd547ae0c39fec1d979a83bb70 \
  "$github/ZUGFeRD/mustangproject/releases/download/core-2.27.0/Mustang-CLI-2.27.0.jar" &
mustang=$!
wait "$kosit"
wait "$rules"
wait "$mustang"
# Git Bash on the GitHub runners has no unzip, but the tar of Windows also reads ZIP files (the one of Git does not)
mkdir -p conf
"$(cygpath "$SYSTEMROOT")/System32/tar.exe" -xf xrechnung-*-validator-configuration-*.zip -C conf
