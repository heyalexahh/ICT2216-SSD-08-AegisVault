#!/bin/sh
# Generate a self-signed origin cert on first start if none is mounted. The nginx image
# runs everything in /docker-entrypoint.d/*.sh before starting nginx. Keeping this out of
# the image layers means no private key is committed to the registry (Trivy secret scan),
# and each container gets its own key. Production mounts a real Cloudflare Origin cert over
# /etc/nginx/certs, which is left untouched here.
set -e

CERT_DIR=/etc/nginx/certs
mkdir -p "$CERT_DIR"

if [ ! -s "$CERT_DIR/origin.key" ] || [ ! -s "$CERT_DIR/origin.crt" ]; then
    openssl req -x509 -nodes -newkey rsa:2048 -days 825 \
        -keyout "$CERT_DIR/origin.key" \
        -out "$CERT_DIR/origin.crt" \
        -subj "/CN=aegisvault.local"
fi
