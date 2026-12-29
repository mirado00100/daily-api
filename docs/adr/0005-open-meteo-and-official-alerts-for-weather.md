# 5. Open-Meteo for weather, official feeds for alerts

Date: 2026-12-28. Status: accepted, except everything about alerts, which [ADR 7](0007-only-currency-and-weather.md) removes for now.

## Context

The weather domain needs current conditions, an hourly and a daily forecast, place search and alerts. The sources must allow a public API to pass their data on. Checked on 2026-12-28:

| Source | Provides | Terms |
|---|---|---|
| Open-Meteo forecast | Current, hourly and daily data, worldwide. No alerts. | Data under CC BY 4.0. The free service needs no key, is for non-commercial use, and allows 10,000 calls a day. |
| Open-Meteo geocoding | Places by name, with coordinates, from GeoNames | Same as above. GeoNames data is also CC BY 4.0. |
| Météo Madagascar | Official alerts in the CAP format, with severity, expiry and area | Its English and French feeds are marked "public domain". |
| WMO combined file | Current alerts from many countries | No reuse terms found. |

## Decision

- Use Open-Meteo for weather and place search.
- Use Météo Madagascar's English feed for alerts. The first version covers Madagascar only. Other countries are added one by one, after their terms are read.
- Never create an alert from forecast figures, and never translate one. Return them all, those in the requested language first, and say which language each is in.

## Consequences

- Responses credit Open-Meteo, link to its licence and say that the data was changed. Place search also credits GeoNames.
- Current conditions come from weather models, not from a station at that place.
- Alerts must separate "no active alert", "country not covered" and "source unavailable". One empty list for all three could make someone think they are safe.
- We don't read the French alert feed. It has published nothing since 2023, while the English one had 17 alerts on 2026-12-28. Reading it safely needed its own time limit and its own copy of old alerts, for an empty feed. French speakers receive English text, and an alert published only in French would be missed. Check the French feed from time to time, and read it again if it comes back to life.
- Open-Meteo's free service promises no uptime. It is open source and can be self-hosted if that becomes a problem.

## Staying within Open-Meteo's quota

All callers share one quota. Open-Meteo counts a request for more than 10 variables as more than one call. Ours has 20, so we estimate that each one counts as 2 calls. We chose limits that keep a margin of at least 30%, in case that estimate is wrong:

| Period | Open-Meteo allows | We send at most | Estimated share |
|---|---|---|---|
| Minute | 600 calls | 200 requests | 67% |
| Hour | 5,000 calls | 1,500 requests | 60% |
| Day | 10,000 calls | 3,000 requests | 60% |

- Weather and place search share these limits, because the terms don't mention separate quotas. A search counts as one request.
- A search is reused for a day, and for up to 7 days when the search service is down, because places rarely change.
- They are settings, and count any 60 seconds, 60 minutes or 24 hours, so there is no burst when a new day starts.
- With weather cached for 15 minutes, a place requested nonstop uses 96 requests a day, so the daily limit covers about 31 such places.
- At a limit, known places return their last weather for up to 6 hours, and others get a 503 with `Retry-After`. One heavy caller can still use up our share, but not get the API blocked.
- After a timeout, a lost connection or an error status, all requests to that service pause for one minute. Weather and place search pause separately, because they are different servers. When Open-Meteo answers that there were too many requests, both pause, because they share the quota.
- The counts are in memory, so a restart sets them back to zero.

## Reading the alerts

- An alert that can't be read makes the whole answer unknown: the last known alerts for up to an hour, then a 503. One permanently broken alert blocks the endpoint until it leaves the feed. We prefer that to a false "no alert".
- The feed and all its files share one time limit, because callers may be waiting. Files already read are kept, so the next attempt gets further.
- An unknown status, scope or message type counts as unreadable. Upper and lower case are treated the same.
- An alert written in several languages is returned once in each.
- A message replaces those whose identifier it refers to. If it has the same identifier itself, it replaces only the older ones. The sender and date in a reference are ignored, so a mistake in them can't keep a cancelled alert or block the endpoint.
- Replaced, cancelled, test and expired alerts are left out. Alerts announced for later are kept.
- An alert without a mapped area applies to all of Madagascar. A circle with a radius of 0, or a polygon that only draws a point or a line, has no surface, so it counts as no area. So does a polygon less than about 100 m wide, since rounding can make a line look like one.
- An alert without an end date is kept for 24 hours after it was sent or after the event starts, whichever is later.
- The area we call covered is a simple outline of Madagascar and its seas, drawn by hand around the areas of real alerts, without Mayotte, the Comoros or Réunion.
- Links in the feed are followed only inside its own folder, and redirects are refused.

## Clock changes

Open-Meteo gives one UTC offset for the whole forecast. After a clock change within the 7 days, the moments are right but the local hours shown are one hour off. Correcting them needs the `tzdata` package in the container. We chose not to add it, and to document the limit instead.

## Requests are not logged

ASP.NET logs the address of each request, which holds coordinates that can be a person's position. That log is off for the whole API. Warnings and errors are still logged, without coordinates.

## Requirements for API consumers

The API documentation must state these for anyone who uses the weather endpoints:

- Use weather and place search for non-commercial purposes only. Open-Meteo counts a product with ads or subscriptions as commercial.
- Show a link to Open-Meteo next to the weather data, for example `<a href="https://open-meteo.com/">Weather data by Open-Meteo.com</a>`.
- Credit GeoNames where place search results are used.
- Link to the CC BY 4.0 licence, and say if you changed the data.
