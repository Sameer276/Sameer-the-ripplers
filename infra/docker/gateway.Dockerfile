FROM nginxinc/nginx-unprivileged:1.30.6-alpine-slim@sha256:5d8bb9437d74a600ec5dbf90c035451c724dc33eac8d3a71078f6f8612c345f6
USER root
RUN apk add --no-cache --upgrade musl=1.2.6-r3 musl-utils=1.2.6-r3 zlib=1.4-r0
COPY infra/nginx/gateway.conf.template /etc/nginx/templates/default.conf.template
USER 101
EXPOSE 8443
HEALTHCHECK --interval=30s --timeout=3s CMD wget -q -O /dev/null --no-check-certificate --header="Host: $PUBLIC_HOST" https://127.0.0.1:8443/health/live || exit 1
