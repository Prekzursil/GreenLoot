# GreenLoot front end - shared by the all-in-one image and the `web` target.
# The enclosing server{} block must define the upstream with:
#     set $api_upstream <host:port>;

root  /srv/www;
index index.html;

server_tokens off;
client_max_body_size 256k;
client_body_timeout  15s;

add_header X-Content-Type-Options    "nosniff" always;
add_header X-Frame-Options           "DENY" always;
add_header Referrer-Policy           "strict-origin-when-cross-origin" always;
add_header Permissions-Policy        "camera=(), microphone=(), geolocation=()" always;
add_header Strict-Transport-Security "max-age=31536000" always;
# Angular Material inlines styles; the fonts are self-hosted, so no third party is
# contacted at run time except the OpenStreetMap tile server for the map.
add_header Content-Security-Policy "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; font-src 'self' data:; img-src 'self' data: blob: https://tile.openstreetmap.org; connect-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'" always;

# The API docs (Scalar / OpenAPI) exist only in the Development environment
# upstream; they are never served through this front end.
location ~ ^/(scalar|openapi|swagger)(/|$) {
    return 404;
}

# Password-guessing throttle on the login endpoint. Behind a cloud gateway every
# visitor may share one peer address, so the budget is deliberately generous.
# The path is matched by a regular expression, with or without a trailing slash and
# in any letter case, like the application's own limiter: an exact location would
# be skipped by /api/auth/autentificare/, which then fell into the block below.
# The nested form keeps `^~` on /api/, which keeps the static-file expressions
# below away from API paths.
location ^~ /api/ {
    location ~* ^/api/auth/autentificare/?$ {
        limit_req zone=gl_auth burst=20 nodelay;
        limit_req_status 429;
        proxy_pass http://$api_upstream;
        include /etc/nginx/proxy.inc;
    }

    proxy_pass http://$api_upstream;
    include /etc/nginx/proxy.inc;
}

# The SPA entry point must always be revalidated (hashed assets carry the cache).
location = /index.html {
    expires -1;
    try_files $uri =404;
}

location ~* \.(?:js|mjs|css|woff2?|ttf|eot|svg|png|jpe?g|gif|webp|ico|geojson|json|map|txt|wasm)$ {
    expires 7d;
    try_files $uri =404;
}

# No `$uri/` on purpose: public/harta/ is a real directory (regiuni.geojson), so a
# directory check would turn the /harta route into a 403 instead of the SPA.
location / {
    try_files $uri /index.html;
}
