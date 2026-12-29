# 7. Only currency and weather

Date: 2026-12-29. Status: accepted. Replaces the list of domains in [ADR 1](0001-one-application-with-a-folder-per-domain.md) and the alerts of [ADR 5](0005-open-meteo-and-official-alerts-for-weather.md).

## Context

- News and job offers were planned, but nothing was built. Each would need its own source, terms to check and code to maintain.
- Official weather alerts worked, but were the most complex part of the API. They covered only Madagascar, and one unreadable file from the source could block them all. They never reached `main`.

## Decision

The API offers exchange rates, and weather with place search. Alerts are removed for now. News and job offers are no longer planned.

## Consequences

- There are three data endpoints, and each source serves at least one of them.
- The API says nothing about dangerous weather. A forecast must not be presented as an official alert.
- To bring alerts back, start from commit `d9581a7`, which has the code and its tests, and from the reasons in ADR 5.
- The structure of ADR 1 stays: one folder per domain, so another domain can still be added later.
