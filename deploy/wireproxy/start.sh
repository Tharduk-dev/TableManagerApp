#!/bin/sh
set -eu

: "${WG_PRIVATE_KEY:?Falta WG_PRIVATE_KEY}"
: "${WG_PUBLIC_KEY:?Falta WG_PUBLIC_KEY}"
: "${WG_PRESHARED_KEY:?Falta WG_PRESHARED_KEY}"

umask 077

envsubst '${WG_PRIVATE_KEY} ${WG_PUBLIC_KEY} ${WG_PRESHARED_KEY}' \
    < /etc/wireproxy.conf \
    > /tmp/wireproxy.conf

exec wireproxy -c /tmp/wireproxy.conf