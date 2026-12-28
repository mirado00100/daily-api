# 6. Cloudflare in front of the server

Date: 2026-12-28. Status: accepted.

## Context

The deployed API sits behind two proxies: Cloudflare, for protection from attacks, then the server's own proxy ([ADR 4](0004-run-as-a-container-behind-a-proxy.md)). The API therefore counts requests per Cloudflare address, not per visitor. With its default of 60 requests a minute, visitors shared one limit, and one visitor could get several.

## Decision

- **Cloudflare limits each visitor:** 30 requests per 10 seconds on `/v1/`, then a block of 10 seconds.
- **The API's own limit is a safety cap:** `RateLimit__RequestsPerMinute=6000`, still counted per address, so per Cloudflare address. That is about 33 visitors at Cloudflare's full rate. The default in the code stays at 60, for a server without Cloudflare.
- **The server accepts web traffic only from Cloudflare's published addresses.** Otherwise anyone who finds the server could skip Cloudflare's limit. The hosting provider's firewall does it, because Docker's published ports bypass `ufw`.
- **Cloudflare checks the server's certificate** (Full (strict) mode).

Not chosen:

- Reading the visitor's address in the API: it needs Cloudflare's address list in the server's proxy, and a code change.
- One limit for the whole API: one heavy source of traffic could use it up for everyone.
- Cloudflare Tunnel: it needs no open web port and no address list, but it is one more program to keep running. It is the next step if stronger protection is needed.

## Consequences

- Cloudflare counts with a short delay, so a brief burst can exceed 30 requests. People behind one public address share a limit.
- Cloudflare's free plan allows one such rule. It can't choose a subdomain, so it covers `/v1/` on every site under the domain.
- A 429 can come from Cloudflare, as plain text, or from the API, as problem JSON. Both carry `Retry-After`. Clients must rely on the status and that header, not on the body.
- Cloudflare's addresses can change. If one is added and the firewall doesn't have it, some visitors get an error 522. The list last changed in September 2023.
- All Cloudflare customers share these addresses, so the firewall doesn't prove that a request came through our domain.
- If the server's certificate expires, visitors get an error 526. Its renewal must be checked.
- One visitor asking for a new place each time can use up our hourly Open-Meteo requests ([ADR 5](0005-open-meteo-and-official-alerts-for-weather.md)) in about 8 minutes. New places then get a 503, while recently requested ones keep working. If it happens, limit new places separately.
