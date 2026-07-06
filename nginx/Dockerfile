FROM nginx:1.28-alpine@sha256:a8b39bd9cf0f83869a2162827a0caf6137ddf759d50a171451b335cecc87d236
COPY nginx.conf /etc/nginx/conf.d/default.conf
# patch any fixable OS-package CVEs in the pinned base at build time (FSR-7.2)
RUN apk upgrade --no-cache \
    && apk add --no-cache openssl \
    && mkdir -p /etc/nginx/certs
# The self-signed origin cert is generated at container start (not baked into an image
# layer, so it isn't a committed secret), and only if one isn't already present — so a
# real Cloudflare Origin cert mounted over /etc/nginx/certs wins (FSR-1.1).
COPY gen-origin-cert.sh /docker-entrypoint.d/10-gen-origin-cert.sh
RUN chmod +x /docker-entrypoint.d/10-gen-origin-cert.sh
EXPOSE 80 443
