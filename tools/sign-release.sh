#!/usr/bin/env bash
# Signs the draft release that GitHub Actions has built for a tag, and publishes it.
# Usage: tools/sign-release.sh v1.2.3
#
# Needs gh and openssl (both work in Git Bash) and the private update key. The key must never be stored on GitHub.
set -euo pipefail

tag=${1:?Usage: tools/sign-release.sh v1.2.3}
key=${EINVOICE_UPDATE_KEY:-$HOME/.einvoice/update-key.pem}
repository=oliverkretzer/e-invoice

[ -f "$key" ] || { echo "Update key not found: $key" >&2; exit 1; }
commit=$(git rev-parse --verify "refs/tags/$tag^{commit}")
directory=$(mktemp -d)
trap 'rm -rf "$directory"' EXIT

gh release download "$tag" --repo "$repository" --pattern EInvoice.exe --dir "$directory"

echo "Checking that GitHub Actions built the file from the local commit $commit"
gh attestation verify "$directory/EInvoice.exe" --repo "$repository" \
  --signer-workflow "$repository/.github/workflows/release.yml" --source-ref "refs/tags/$tag" --source-digest "$commit" \
  --deny-self-hosted-runners

hash=$(sha256sum < "$directory/EInvoice.exe" | cut -d ' ' -f 1)
printf '%s %s' "${tag#v}" "$hash" | openssl dgst -sha256 -sign "$key" -out "$directory/signature"
openssl base64 -A -in "$directory/signature" -out "$directory/EInvoice.exe.sig"
echo "$hash *EInvoice.exe" > "$directory/EInvoice.exe.sha256"

gh release upload "$tag" "$directory/EInvoice.exe.sig" "$directory/EInvoice.exe.sha256" --repo "$repository" --clobber
gh release edit "$tag" --repo "$repository" --draft=false --latest
