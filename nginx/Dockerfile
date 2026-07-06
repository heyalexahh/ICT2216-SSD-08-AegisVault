FROM nginx:1.28-alpine@sha256:a8b39bd9cf0f83869a2162827a0caf6137ddf759d50a171451b335cecc87d236
COPY nginx.conf /etc/nginx/conf.d/default.conf
# Bake a self-signed origin cert so the image runs standalone; production mounts a real
# Cloudflare Origin cert over /etc/nginx/certs (FSR-1.1).
RUN apk add --no-cache openssl \
    && mkdir -p /etc/nginx/certs \
    && openssl req -x509 -nodes -newkey rsa:2048 -days 825 \
       -keyout /etc/nginx/certs/origin.key \
       -out /etc/nginx/certs/origin.crt \
       -subj "/CN=aegisvault.local"
EXPOSE 80 443
