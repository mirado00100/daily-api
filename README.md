# Daily API

[![CI](https://github.com/mirado00100/daily-api/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/mirado00100/daily-api/actions/workflows/ci.yml)

Everyday public data in one place, worldwide, with Madagascar as the default. Built with C# and .NET 11.

| Domain | Status | Source |
|---|---|---|
| Currency exchange | Working | [Frankfurter](https://frankfurter.dev) |
| Weather | Working | [Open-Meteo](https://open-meteo.com/), [GeoNames](https://www.geonames.org/), [Météo Madagascar](http://www.meteomadagascar.mg/) |
| News, job offers | Planned | |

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
| 429 | Too many requests from your address: wait for the time in the `Retry-After` header. The body can be plain text. |
| 503 | The source can't be reached and no rates are known yet |

## Weather

```sh
curl 'http://localhost:5080/v1/weather?latitude=48.85&longitude=2.35'
```

Returns the current conditions, the next 48 hours and the next 7 days, in metric units. Without coordinates, it returns Antananarivo.

**Clock changes:** every time is an exact moment, written with the place's current UTC offset. After a clock change within the 7 days, the local hour shown is one hour off. For the exact local hour, convert the time with `timeZone`.

| Status | Meaning |
|---|---|
| 200 | The weather. `stale` is `true` when this is the last known weather, because the source is down or slow, or its request limit is reached. |
| 400 | A coordinate is invalid, or only one was given |
| 429 | Too many requests from your address: wait for the time in the `Retry-After` header. The body can be plain text. |
| 503 | No recent weather is known for this place and the source can't be asked now: wait for the time in the `Retry-After` header |

### Find a place

```sh
curl 'http://localhost:5080/v1/weather/places?name=Tamatave'
```

Returns up to 10 matches with their coordinates, to use in `/v1/weather`. `name` takes 2 to 100 characters. `language` is `fr` by default, or `en`: write the name in that language. The statuses mean the same as above, and no match is a 200 with an empty list.

### Get the official alerts

```sh
curl 'http://localhost:5080/v1/weather/alerts?latitude=-25.03&longitude=46.99'
```

Returns the alerts of Météo Madagascar for that exact position, or for Antananarivo without coordinates. Those in the requested `language` (`fr` by default, or `en`) come first. They are never translated.

| Answer | Meaning |
|---|---|
| 200, `alerts` is empty | No alert is in force or announced there |
| 200, `covered` is `false` and `alerts` is `null` | Outside Madagascar: we don't know |
| 503 | The source can't be read: we don't know. Wait for the time in the `Retry-After` header. |

This is not a warning system: alerts can arrive late or be missing. Always follow the official services.

### What the sources require

Alerts are in the public domain. If you use the weather or places, their sources require that you:

- use it for non-commercial purposes only: a product with ads or subscriptions counts as commercial;
- show a link next to it, for example `<a href="https://open-meteo.com/">Weather data by Open-Meteo.com</a>`, and one to `https://www.geonames.org/` next to places;
- link to their licence, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), and say if you changed the data.

## Settings

Set them as environment variables, for example `Currency__CacheDuration=00:30:00`.

| Setting | Default | Meaning |
|---|---|---|
| `Currency:CacheDuration` | `01:00:00` | How long rates are reused |
| `Currency:RetryDelay` | `00:01:00` | How long to leave the source alone after a failure |
| `Currency:Timeout` | `00:00:05` | How long to wait for the source |
| `Currency:RefreshWait` | `00:00:01` | How long a request waits for new rates when older ones are known |
| `Weather:CacheDuration` | `00:15:00` | How long a place's weather is reused |
| `Weather:MaxStaleAge` | `06:00:00` | How old the last known weather may be when the source fails |
| `Weather:MaxCachedPlaces` | `1000` | How many places are remembered. When full, the least recently used one is dropped. |
| `Weather:PlacesCacheDuration` | `1.00:00:00` | How long the places found by a search are reused (1 day) |
| `Weather:PlacesMaxStaleAge` | `7.00:00:00` | How old the last known places may be when the source fails (7 days) |
| `Weather:MaxCachedSearches` | `1000` | How many place searches are remembered. When full, the least recently used one is dropped. |
| `Weather:AlertsCacheDuration` | `00:05:00` | How long alerts are reused |
| `Weather:AlertsMaxStaleAge` | `01:00:00` | How old the last known alerts may be when the source fails |
| `Weather:MaxSourceRequestsPerMinute` | `200` | Requests we send to Open-Meteo in any minute, for weather and places together. [ADR 5](docs/adr/0005-open-meteo-and-official-alerts-for-weather.md) explains the three limits. |
| `Weather:MaxSourceRequestsPerHour` | `1500` | The same, in any hour |
| `Weather:MaxSourceRequestsPerDay` | `3000` | The same, in any 24 hours |
| `Weather:RetryDelay` | `00:01:00` | How long to leave the source alone after a failure |
| `Weather:Timeout` | `00:00:05` | How long to wait for the source. For alerts, this covers the English feed and all its files together. |
| `Weather:RefreshWait` | `00:00:01` | How long a request waits for new data when older data is known |
| `RateLimit:RequestsPerMinute` | `60` | Requests allowed per IPv4 address or IPv6 /64 network. Behind Cloudflare, that is Cloudflare's address: see [Behind Cloudflare](#behind-cloudflare). |

The API needs no secrets and no database. It doesn't log individual requests, because their addresses can hold a person's position.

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

### Behind Cloudflare

The API then sees Cloudflare's addresses instead of the visitors', so Cloudflare must limit each visitor. [ADR 6](docs/adr/0006-cloudflare-in-front-of-the-server.md) gives the reasons.

| Where | Setting |
|---|---|
| Cloudflare, rate limiting rule | URI path starts with `/v1/`: 30 requests per 10 seconds by IP, then block for 10 seconds |
| Cloudflare, SSL/TLS mode | Full (strict), once the server has a valid certificate for every site under the domain |
| Coolify, environment variable | `RateLimit__RequestsPerMinute=6000`, then redeploy |
| Hosting provider's firewall | Ports 80 and 443 only from [Cloudflare's addresses](https://www.cloudflare.com/ips/), IPv4 and IPv6. Keep your SSH rule separate: SSH doesn't go through Cloudflare. |

Check from time to time that Cloudflare's address list hasn't changed and that the server's certificate still renews.

### Try the image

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
