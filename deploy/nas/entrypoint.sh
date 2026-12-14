#!/bin/bash
# SELYTRIX Core entrypoint:
# - Runs as root only to fix data-directory permissions, then drops to the non-root "app" user.
# - The master key is generated automatically on first start (data/master.key).
# - The client access token is generated automatically on first start (data/access-token.txt).
set -e

DATA_DIR="${SELYTRIX_DATA_DIR:-/data}"

if [ "$(id -u)" = "0" ]; then
    mkdir -p "$DATA_DIR"
    chown -R app:app "$DATA_DIR"
    exec gosu app "$@"
fi

exec "$@"
