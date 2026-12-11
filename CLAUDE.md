# CLAUDE.md

Guide for coding agents that work in this repository. It is self-contained.

## What this package is

`Infrastructure.Data.Abstractions` is a NuGet package with data access interfaces for .NET 10 (`net10.0`):
repository, query and command, unit of work, blob storage, cache and mapper contracts, plus `SensitiveDataAttribute`.
It has no implementations. Other packages (`Infrastructure.Data.BlobStorage`, `Infrastructure.Data.CosmosDb`,
`Infrastructure.Data.Dapper`) implement these interfaces and reference this package from nuget.org, so a public API
change here reaches them only after a release.

## Project layout

| Path | Content |
|---|---|
| `Infrastructure.Data.Abstractions.sln` | The solution. It has one project. |
| `Infrastructure.Data.Abstractions/` | The library. One file per group: `IRepository.cs`, `IQuery.cs`, `ICommand.cs`, `IUnitOfWork.cs`, `IBlobStorage.cs` (also `IDownloadContent`), `IBlobStorageRepository.cs`, `ICacheProvider.cs`, `ISimpleMapper.cs`, `SensitiveDataAttribute.cs`. |
| `Infrastructure.Data.Abstractions/Infrastructure.Data.Abstractions.csproj` | Version, package metadata, package validation. |
| `README.md` | Also the NuGet package README. |
| `CHANGELOG.md` | Keep a Changelog 1.1.0. |
| `.github/workflows/` | `ci.yml`, `publish.yml`, `verify-lockfile.yml`, `actions.lock`. |

Tests: `Infrastructure.Data.Abstractions.UnitTests` (NUnit 5, `net10.0`). Every new default interface method needs a delegation test and an override test.

## Build and test

```shell
dotnet restore
dotnet build
dotnet pack Infrastructure.Data.Abstractions/Infrastructure.Data.Abstractions.csproj -c Release
```

- `dotnet build` must have 0 warnings. `GenerateDocumentationFile` is on; CS1591 is suppressed only because old
  members have no XML docs. Every new public member gets XML docs.
- `dotnet pack` runs package validation. It must pass.
- No emulator or external service is needed. `dotnet test` has nothing to run until the test project exists.

## Public API and breaking changes

The major version follows the .NET version (8.x → net8.0, 10.x → net10.0). Minor and patch versions follow
Semantic Versioning: they never break the public API. Breaking changes only ship in a major version, are listed
under "Breaking changes" in the [CHANGELOG](https://github.com/m4cm3nz/Infrastructure.Data.Abstractions/blob/master/CHANGELOG.md), and come with migration notes. Members are marked
`[Obsolete]` for at least one minor version before they are removed.

Rules for this repo:

- Adding a member to a public interface breaks every implementation, unless the member has a default
  implementation. Add new members as default interface methods that call the existing members (10.1.0 did this
  for `IBlobStorage` and `IDownloadContent`). That is a minor version.
- Package validation: `EnablePackageValidation` is `true` and `PackageValidationBaselineVersion` is the last
  published version of the same major. After each release, set the baseline to the released version.
- A breaking change gets the `breaking-change` label, a `### Breaking changes` entry in the CHANGELOG and migration
  notes in the README `## Migration` section.
- The `dynamic`-based interfaces (`IRepository<TEntity>`, `IQuery<TEntity>`, `ICommand<TEntity>` and their parts)
  are `[Obsolete]` since 10.0.0. Remove them only in a major version.

## Conventions

- English everywhere: code, comments, commits, branches, pull requests, issues and documentation.
- Conventional Commits (`feat:`, `fix:`, `docs:`, `test:`, `ci:`, `chore:`). One change per pull request. The
  pull request title ends with the issue number, for example `feat: add X (#5)`, and the body has `Closes #N`.
- Update `CHANGELOG.md` under `## [Unreleased]` in the same pull request. Section headings, only these, in this
  order: Breaking changes, Added, Changed, Deprecated, Removed, Fixed, Security.
- README: every link and image is absolute (`https://github.com/m4cm3nz/Infrastructure.Data.Abstractions/blob/master/...`),
  because nuget.org does not resolve relative links. Every code sample matches the current public API.
- Branch from `master`. Never commit to `master`. Pull requests are merged with a merge commit (no squash).
  Merges, tags and releases are done by the maintainer.
- These files are shared with other repositories and must stay byte-identical: `.editorconfig`,
  `.github/dependabot.yml`, `CODE_OF_CONDUCT.md`, `.github/ISSUE_TEMPLATE/bug_report.md`,
  `.github/ISSUE_TEMPLATE/feature_request.md`, `.github/PULL_REQUEST_TEMPLATE.md` and
  `.github/workflows/verify-lockfile.yml`. Do not change them here; propose the change to the maintainer.

## Workflows and the lockfile

- `ci.yml`: restore and build on push and pull request to `master` (job `build-and-test`).
- `publish.yml`: a `vX.Y.Z` tag checks that the tag matches `<Version>` in the csproj, packs the library and
  pushes it to nuget.org with NuGet Trusted Publishing (OIDC).
- `verify-lockfile.yml`: fails when the workflows and `actions.lock` disagree.
- Every workflow has top-level `permissions: contents: read`. A job gets extra permissions only when it needs them
  (publish: `id-token: write`).
- Every `actions/checkout` step has `persist-credentials: false`.
- No `${{ }}` expressions inside `run:` scripts: pass values through `env:`. Never use `pull_request_target` or
  `workflow_run`.
- Only GitHub-owned actions (`actions/*`, `github/*`) and `NuGet/login` are allowed. A new action needs the
  maintainer's approval first.
- After any change to `uses:` in `.github/workflows`, regenerate `actions.lock` with `gh actions-lock` and run
  `gh actions-lock --verify`. Commit the workflows and `actions.lock` together. Never edit `actions.lock` by hand.
