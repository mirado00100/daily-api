# Daily API

[![CI](https://github.com/mirado00100/daily-api/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/mirado00100/daily-api/actions/workflows/ci.yml)

Everyday public data in one place, worldwide, with Madagascar as the default. Built with C# and .NET 11.

| Domain | Status | Source |
|---|---|---|
| Currency exchange | Working | [Frankfurter](https://frankfurter.dev) |
| Weather, news, job offers | Planned | |

## Run it

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download).

```sh
dotnet run --project src/DailyApi
```

Then open <http://localhost:5080/docs> to read about the API and try it.

## Exchange rates

```sh
curl 'http://localhost:5080/v1/currency/rates?base=EUR&quotes=MGA,USD'
```

`base` defaults to EUR and `quotes` to MGA. Rates are for information, not for trading.

| Status | Meaning |
|---|---|
| 200 | The rates. `stale` is `true` when these are the last known rates, because the source is down or slow. |
| 400 | A currency code is invalid or unknown |
| 429 | Too many requests from your address: wait for the time in the `Retry-After` header |
| 503 | The source can't be reached and no rates are known yet |

## Settings

Set them as environment variables, for example `Currency__CacheDuration=00:30:00`.

| Setting | Default | Meaning |
|---|---|---|
| `Currency:CacheDuration` | `01:00:00` | How long rates are reused |
| `Currency:RetryDelay` | `00:01:00` | How long to leave the source alone after a failure |
| `Currency:Timeout` | `00:00:05` | How long to wait for the source |
| `Currency:RefreshWait` | `00:00:01` | How long a request waits for new rates when older ones are known |
| `RateLimit:RequestsPerMinute` | `60` | Requests allowed per IPv4 address or IPv6 /64 network |

The API needs no secrets and no database.

## Deploy it

Coolify builds the [Dockerfile](Dockerfile). In the application's settings:

| Setting | Value |
|---|---|
| Build Pack | Dockerfile |
| Base Directory | `/` |
| Dockerfile Location | `/Dockerfile` |
| Ports Exposes | `8080` |
| Port mappings | None: only the proxy may reach the API |
| Healthcheck in the dashboard | Off, to use the one in the Dockerfile |

The proxy handles HTTPS. See [ADR 4](docs/adr/0004-run-as-a-container-behind-a-proxy.md) for how the API trusts it.

To try the server's image on your computer, with [Buildx](https://github.com/docker/buildx) installed:

```sh
# Build for the server's processor, also on an ARM Mac
docker buildx build --platform linux/amd64 --load -t daily-api .

# Run it, reachable only from this computer
docker run --rm --platform linux/amd64 -p 127.0.0.1:8080:8080 daily-api

# In another terminal: prints "Healthy". On an ARM Mac, emulation makes the start take about 30 seconds.
curl http://localhost:8080/health
```

## Test it

```sh
dotnet test
```

The tests don't use the internet. Design decisions are in [docs/adr](docs/adr).

## Licence

[MIT](LICENSE). Data belongs to its sources.
