# 2. Frankfurter for exchange rates

Date: 2026-12-24. Status: accepted.

## Context

The source must cover the Malagasy ariary (MGA) and allow a public API to pass its rates on. Checked on 2026-12-24:

| Source | MGA | Terms |
|---|---|---|
| Frankfurter v2 | Yes, blended from several central banks | Its site allows commercial use, paid products and caching. Credit is appreciated. |
| open.er-api.com | Yes | Forbids products that offer "programmatic or automatic access to exchange rate data" |
| fawazahmed0/exchange-api | Yes | Public domain (CC0) |

## Decision

Use Frankfurter's blended rates. Get the euro table once an hour, and calculate every other pair from it. fawazahmed0/exchange-api is the replacement if Frankfurter stops.

## Consequences

- There is about one outside call per hour, whatever the traffic, and the last known rates cover every pair during a failure.
- Pairs without the euro are calculated and rounded to six significant digits, so they can differ slightly from Frankfurter's own.
- Use only the blended rates. The figures of a single bank stay under that bank's terms.
- Frankfurter promises no uptime. It can be self-hosted if that becomes a problem.
