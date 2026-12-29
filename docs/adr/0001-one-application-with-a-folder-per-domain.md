# 1. One application with a folder per domain

Date: 2026-12-24. Status: accepted, except the list of domains, which [ADR 7](0007-only-currency-and-weather.md) replaces.

## Context

The API covers unrelated domains: currency, weather, news and jobs. One person builds and runs it.

## Decision

Build one ASP.NET Core application, with one folder per domain. Domains don't use each other's code. There is no database or shared layer until a domain needs one.

## Consequences

- There is one thing to deploy, test and document.
- A domain can be changed or removed without touching the others, and could become its own service later.
- All domains share a process, so a crash or a deployment affects all of them.
- Nothing but review stops one domain from using another's code.
