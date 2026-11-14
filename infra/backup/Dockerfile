FROM postgres:18.6-alpine@sha256:123b17998ccaf47e53b502e8c6a1e79afd8f579c6f3eec83c563da026f957395
RUN apk add --no-cache bash restic=0.18.1-r9 ca-certificates=20261020-r0 su-exec=0.3-r0 zlib=1.4-r0 && sed -i 's/exec gosu postgres/exec su-exec postgres/' /usr/local/bin/docker-entrypoint.sh && rm /usr/local/bin/gosu && mkdir -p /work && chown postgres:postgres /work
COPY infra/backup/*.sh /opt/backup/
RUN chmod 0555 /opt/backup/*.sh
USER postgres
WORKDIR /work
ENTRYPOINT ["/opt/backup/entrypoint.sh"]
