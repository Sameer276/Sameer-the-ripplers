FROM node:24.22.2-alpine@sha256:a34ab6d7f6f4813f4d0c5469d74685604b962fbdbf5793a7bc7b4998ecb867c8 AS build
WORKDIR /source
COPY package.json package-lock.json ./
RUN npm ci
COPY angular.json tsconfig.json ./
COPY apps/storefront/ apps/storefront/
COPY packages/ packages/
RUN npm run build:storefront

FROM node:24.22.2-alpine@sha256:a34ab6d7f6f4813f4d0c5469d74685604b962fbdbf5793a7bc7b4998ecb867c8
ENV NODE_ENV=production PORT=4000
WORKDIR /app
RUN apk add --no-cache --upgrade zlib=1.4-r0
RUN rm -rf /usr/local/lib/node_modules/npm /usr/local/bin/npm /usr/local/bin/npx /usr/local/include/node /opt/yarn-* /usr/local/bin/yarn*
COPY --from=build --chown=node:node /source/dist/storefront/ ./
USER node
EXPOSE 4000
HEALTHCHECK --interval=30s --timeout=3s CMD node -e "fetch('http://127.0.0.1:4000/health/live').then(r=>process.exit(r.ok?0:1)).catch(()=>process.exit(1))"
CMD ["node", "server/server.mjs"]
