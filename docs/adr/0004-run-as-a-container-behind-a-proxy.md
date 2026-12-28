# 4. Run as a container behind an HTTPS proxy

Date: 2026-12-26. Status: accepted.

## Context

The API must be easy to move from one host to another. Hosts usually put a proxy in front, which handles HTTPS and calls the API over HTTP. The rate limit needs each visitor's real address, which only the proxy knows.

## Decision

- The API ships as a Docker image. It runs as a non-root user and listens on port 8080, HTTP only.
- It accepts `X-Forwarded-For` and `X-Forwarded-Proto` only from private network addresses, and uses only the last address, which the proxy adds.
- It never redirects to HTTPS. The proxy does.
- `/health` says only that the API runs. It doesn't check the data sources.

## Consequences

- Any host works if it runs containers and its proxy calls the API from a private address.
- Port 8080 must not be reachable from the internet. Otherwise a visitor could invent an address and avoid the rate limit.
- With a second proxy in front, such as a CDN, the last address is that proxy's. Its visitors would share limits until this is configured.
- A source that is down doesn't take the API offline, but `/health` doesn't show the failure either.
