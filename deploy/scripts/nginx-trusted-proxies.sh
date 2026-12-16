#!/bin/sh
# Writes the nginx `geo` entries that say which front proxies are trusted: one
# "<CIDR> 1;" line per address of TRUSTED_PROXY_CIDRS (separated by spaces or
# commas). A geo entry takes a single address, so a list cannot be substituted
# into the configuration as it is. The all-in-one entrypoint and the start-up
# scripts of the `web` image both run this before nginx starts, and the
# configuration includes the file inside its geo block:
#
#     geo $realip_remote_addr $gl_peer_trusted {
#         default 0;
#         include /etc/nginx/conf.d/greenloot-trusted-proxies.inc;
#     }
#
# A value that is not a CIDR address stops the start: nginx would refuse the
# whole configuration, and a front end that does not start hides the reason.
#
#   nginx-trusted-proxies.sh [output-file]   (default: the path above)
set -eu

out="${1:-/etc/nginx/conf.d/greenloot-trusted-proxies.inc}"
value="${TRUSTED_PROXY_CIDRS:-}"
tmp="$out.$$"

: > "$tmp"
for cidr in $(printf '%s' "$value" | tr ',;' '  '); do
    case "$cidr" in
        *[!0-9a-fA-F:./]*|""|*/*/*|*/*[!0-9]*)
            echo "TRUSTED_PROXY_CIDRS: '$cidr' is not a CIDR address (for example 10.0.0.0/8 or fd00::/8)" >&2
            rm -f "$tmp"
            exit 1
            ;;
    esac
    printf '%s 1;\n' "$cidr" >> "$tmp"
done
# An empty list (the default) trusts no front proxy; it is written as the one entry that says
# so, the same text the compose file gives by default, so the rendered file is the same in both
# topologies and can be checked as such.
if [ -s "$tmp" ]; then
    mv "$tmp" "$out"
else
    printf '0.0.0.0/32 1;\n' > "$out"
    rm -f "$tmp"
fi
