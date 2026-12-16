proxy_http_version 1.1;
proxy_set_header Host              $host;
proxy_set_header X-Real-IP         $remote_addr;
proxy_set_header X-Forwarded-For   $proxy_add_x_forwarded_for;
proxy_set_header X-Forwarded-Proto $scheme;
# nginx sends its own Strict-Transport-Security (server.inc); the API adds one too when it
# sees HTTPS through X-Forwarded-Proto, so the API's copy is dropped to avoid two headers.
proxy_hide_header Strict-Transport-Security;
proxy_connect_timeout 5s;
proxy_send_timeout   60s;
proxy_read_timeout   60s;
