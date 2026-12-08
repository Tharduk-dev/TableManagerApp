FROM golang:1.26 AS build

RUN CGO_ENABLED=0 go install github.com/windtf/wireproxy/cmd/wireproxy@e00074911d2e8b23bac6b74703fa1a2b522cff2b

FROM alpine:3.23

RUN apk add --no-cache ca-certificates curl

COPY --from=build /go/bin/wireproxy /usr/local/bin/wireproxy
COPY wireproxy.conf /etc/wireproxy.conf

EXPOSE 11434

ENTRYPOINT ["wireproxy", "-c", "/etc/wireproxy.conf"]