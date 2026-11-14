FROM node:24.22.2-alpine@sha256:a34ab6d7f6f4813f4d0c5469d74685604b962fbdbf5793a7bc7b4998ecb867c8 AS build
WORKDIR /source
COPY package.json package-lock.json ./
RUN npm ci
COPY angular.json tsconfig.json ./
COPY apps/admin/ apps/admin/
COPY packages/ packages/
RUN npm run build:admin

FROM nginxinc/nginx-unprivileged:1.30.6-alpine-slim@sha256:5d8bb9437d74a600ec5dbf90c035451c724dc33eac8d3a71078f6f8612c345f6
USER root
RUN apk add --no-cache --upgrade musl=1.2.6-r3 musl-utils=1.2.6-r3 zlib=1.4-r0
COPY infra/nginx/admin.conf /etc/nginx/conf.d/default.conf
COPY --from=build /source/dist/admin/browser/ /usr/share/nginx/html/admin/
EXPOSE 8080
USER 101
HEALTHCHECK --interval=30s --timeout=3s CMD wget -q -O /dev/null http://127.0.0.1:8080/admin/ || exit 1
