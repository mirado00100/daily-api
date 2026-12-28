# CLAUDE.md

A public, read-only API over public data sources, for any client.

## Commands

- Run: `dotnet run --project src/DailyApi`, then <http://localhost:5080/docs>
- Check before handing over: `dotnet build`, `dotnet test`, `dotnet format --verify-no-changes`

## Rules

- One folder per domain in `src/DailyApi/`. A domain never uses another domain's code. Share code only when a second domain needs it.
- Before using a source, read its terms: they must allow a public API to pass the data on. Record the choice in `docs/adr/` and credit the source in the response.
- Keep each source behind an interface. The API must still answer when a source is down.
- Test through HTTP with `ApiFactory`, never with the internet. Write the failing test first.
- Changes that break `/v1` go in `/v2`: existing clients can't all be updated at once.
- The API doesn't know who uses it. Never mention a specific consumer, such as a mobile app, in code or docs. State what a source requires of any consumer instead.
- Ask before adding a package.
- Leave staging, commits and pushes to the user. End each task with a proposed message, `type(domain): summary`.
