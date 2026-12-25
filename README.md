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

Behind a proxy or load balancer, every request seems to come from the proxy's address. Configure forwarded headers before deploying there, or all users share one limit.

## Test it

```sh
dotnet test
```

The tests don't use the internet. Design decisions are in [docs/adr](docs/adr).

## Licence

[MIT](LICENSE). Data belongs to its sources.
