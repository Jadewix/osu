#!/usr/bin/env bash
# Helper for creating Apple signing files on Windows (run it in Git Bash).
#
# Everything is written to secrets/ in this repo, which .gitignore excludes
# as a whole folder, so private keys can never be committed by accident.
#
#   ./signing/make-signing-files.sh csr                 1. make a private key + CSR to upload to Apple
#   ./signing/make-signing-files.sh p12 <file.cer>      2. combine Apple's .cer with your key into a .p12
#   ./signing/make-signing-files.sh b64 <file>          3. base64 a file so it can be pasted into a GitHub secret

set -euo pipefail

OUT="$(cd "$(dirname "$0")/.." && pwd)/secrets"
# On Git Bash, use C:/... paths: the -subj fix below turns off path translation.
command -v cygpath >/dev/null 2>&1 && OUT="$(cygpath -m "$OUT")"
KEY="$OUT/ios_distribution.key"
CSR="$OUT/ios_distribution.csr"
P12="$OUT/ios_distribution.p12"

mkdir -p "$OUT"

case "${1:-}" in
  csr)
    if [ -f "$KEY" ]; then
      echo "A key already exists at $KEY; not overwriting it." >&2
      echo "Delete it yourself only if you really want a new one." >&2
      exit 1
    fi
    read -rp "Your name (goes in the certificate request): " cn
    read -rp "Your Apple ID email: " email
    openssl genrsa -out "$KEY" 2048
    # Stop Git Bash from rewriting "/emailAddress=..." into a Windows path.
    MSYS_NO_PATHCONV=1 MSYS2_ARG_CONV_EXCL='*' \
      openssl req -new -key "$KEY" -out "$CSR" -subj "/emailAddress=$email/CN=$cn/C=US"
    echo
    echo "Created:"
    echo "  private key  $KEY   (keep this secret, never share or commit it)"
    echo "  request      $CSR   (upload this to Apple)"
    ;;

  p12)
    cer="${2:?usage: $0 p12 <path to distribution.cer downloaded from Apple>}"
    [ -f "$KEY" ] || { echo "No private key at $KEY; run '$0 csr' first." >&2; exit 1; }
    pem="$OUT/ios_distribution.pem"
    # Apple hands out DER-encoded .cer files.
    openssl x509 -inform DER -in "$cer" -out "$pem"
    echo "Choose a password for the .p12 (you'll paste the same one into the"
    echo "IOS_DIST_CERT_PASSWORD secret). Input is hidden."
    # -legacy: macOS's 'security import' can't read OpenSSL 3's default
    # (AES/PBKDF2) .p12 encryption and fails with "MAC verification failed".
    openssl pkcs12 -export -legacy -inkey "$KEY" -in "$pem" -out "$P12" -name "Apple Distribution"
    rm "$pem"
    echo
    echo "Created $P12"
    echo "Next: $0 b64 \"$P12\""
    ;;

  b64)
    f="${2:?usage: $0 b64 <file>}"
    out="$OUT/$(basename "$f").b64.txt"
    base64 -w0 "$f" > "$out"
    echo "Wrote $out"
    echo "Open it in Notepad, copy everything, and paste it as the secret value."
    ;;

  *)
    sed -n '2,10p' "$0"
    exit 1
    ;;
esac
