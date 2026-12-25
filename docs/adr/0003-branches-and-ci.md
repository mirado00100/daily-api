# 3. Four levels of branches, checked by CI

Date: 2026-12-25. Status: accepted.

## Context

Changes need an automatic check before they reach `main`. The project will be deployed and used by a mobile app, so finished work and released work must stay apart.

## Decision

Changes move through pull requests, in this order:

| Branch | Holds | Receives |
|---|---|---|
| `features/<kebab-name>` | One change in progress, created from `develop` | Commits |
| `develop` | Finished changes | `features/...` |
| `release` | The next version, being checked before it goes out | `develop` |
| `main` | Released code only | `release` |

GitHub Actions checks formatting, builds and runs the tests on every push to these branches and on every pull request. Branch rules on GitHub block merging into `develop`, `release` and `main` until the `build-and-test` check passes.

## Consequences

- A change passes the check at each level before it is released.
- A release takes two more pull requests after the feature is merged.
- A fix made on `release` must also be merged back into `develop`, or the next release loses it.
- A push to a feature branch with an open pull request runs the check twice: on the branch, and on the result of merging it.
- The branch rules are settings on GitHub, not files in this repository.
