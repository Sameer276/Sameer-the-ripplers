FROM postgres:18.6-alpine@sha256:123b17998ccaf47e53b502e8c6a1e79afd8f579c6f3eec83c563da026f957395
# Keep the PostgreSQL server unchanged; replace only the vulnerable Go-based
# privilege-switch helper with Alpine's compatible C helper and patch zlib.
RUN apk add --no-cache su-exec=0.3-r0 zlib=1.4-r0 && sed -i 's/exec gosu postgres/exec su-exec postgres/' /usr/local/bin/docker-entrypoint.sh && rm /usr/local/bin/gosu
