FROM golang:1.26 AS build

RUN CGO_ENABLED=0 go install github.com/windtf/wireproxy/cmd/wireproxy@e00074911d2e8b23bac6b74703fa1a2b522cff2b

FROM alpine:3.23

RUN apk add --no-cache ca-certificates curl gettext

COPY --from=build /go/bin/wireproxy /usr/local/bin/wireproxy
COPY wireproxy.conf /etc/wireproxy.conf
COPY start.sh /usr/local/bin/start.sh

EXPOSE 11434

ENTRYPOINT ["/bin/sh", "/usr/local/bin/start.sh"]