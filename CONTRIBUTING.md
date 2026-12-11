# Contributing

Thank you for your interest in contributing to **Infrastructure.Data.Abstractions**.

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- Any editor: Visual Studio, Rider, or VS Code with the C# extension

No database, emulator or other service is needed.

## Setting up

```shell
git clone https://github.com/m4cm3nz/Infrastructure.Data.Abstractions.git
cd Infrastructure.Data.Abstractions
dotnet restore
dotnet build
```

The build must have 0 warnings. There is no test project yet (see [Testing](#testing)), so `dotnet test` has nothing
to run. To run the package validation (the breaking-change check), pack the library:

```shell
dotnet pack Infrastructure.Data.Abstractions/Infrastructure.Data.Abstractions.csproj -c Release
```

## How to contribute

### Reporting a bug

Open an issue with the **Bug report** template. Include a minimal reproduction snippet.

### Proposing a feature

Open an issue with the **Feature request** template **before you write code**, so the design can be discussed
first. For a new interface or member, describe the contract you need, why the existing interfaces cannot express
it, and a sketch of the API.

### Submitting a pull request

1. Fork the repository and create a branch from `master`.
2. Make your changes. Follow the conventions below.
3. Run `dotnet build` (0 warnings) and `dotnet pack` (package validation must pass).
4. Add an entry under `## [Unreleased]` in `CHANGELOG.md`.
5. Open a pull request against `master` with the pull request template. Put the issue number in the title and
   `Closes #N` in the description.

---

## Conventions

### Testing

There is no test project yet. Issue
[#9](https://github.com/m4cm3nz/Infrastructure.Data.Abstractions/issues/9) adds one (xUnit v3, `xunit.v3`, on
`net10.0`), and CI will run it. The tests must prove the behavior that the interfaces have:

- a class that implements only the old members compiles, and the default interface methods delegate to them;
- a class that overrides the new members is used through the interface.

Every new default interface method needs a test of this kind.

### Commit messages

Use [Conventional Commits](https://www.conventionalcommits.org/en/v1.0.0/) (`feat:`, `fix:`, `docs:`, `test:`,
`ci:`, `chore:`):

```
feat: add CancellationToken overloads to the typed-key interfaces
fix: mark IGetById<TEntity> as obsolete with the correct message
docs: update the README migration guide
```

One change per pull request. The pull request title uses the same format and ends with the issue number, for
example `feat: add CancellationToken overloads to the typed-key interfaces (#5)`.

### Breaking changes

- Patch and minor versions never break the public API or behavior. Breaking changes ship only in a major version.
- Adding a member to a public interface breaks every class that implements it, unless the member has a default
  implementation. Add new members as default interface methods that call the existing members (as 10.1.0 did for
  `IBlobStorage`), so that the change is a minor version.
- Before you remove or replace an interface or member, mark it `[Obsolete("Use XYZ instead.")]` for at least one
  minor version.
- A breaking change gets the `breaking-change` label, an entry under `### Breaking changes` in the CHANGELOG, and
  migration notes in the `## Migration` section of the README.
- Package validation (`EnablePackageValidation`) compares the public API with the last published version of the
  same major (`PackageValidationBaselineVersion`). `dotnet pack` fails when the API breaks.

### Interface design

- Declare only the minimal contract: no implementation details, no infrastructure leakage.
- Use generic type parameters (`TKey`) instead of `dynamic` or `object` for identity types and mapped types.
- Keep members `Task`-based. A synchronous member is acceptable only when it has no I/O cost (for example, an
  in-memory check).
- Separate read (query) and write (command) concerns. Do not create one "service" interface that mixes both;
  compose the granular interfaces instead.
- A new interface that extends an existing one adds a `TKey` or other type parameter. It does not duplicate the
  existing contract with `object` or `dynamic`.
- Every new public member has XML documentation comments (`///`). Write other comments only when the *why* is not
  obvious: a hidden constraint, or a design decision that contradicts intuition.

---

## Branch and release model

- `master` is the stable branch. Every change goes through a pull request; nobody pushes to `master` directly.
- Pull requests are merged with a merge commit (no squash).
- The major version follows .NET (10.x targets `net10.0`). Minor and patch versions follow
  [Semantic Versioning](https://semver.org/spec/v2.0.0.html).
- The maintainer releases a version with a `vX.Y.Z` tag on `master`. The tag runs the publish workflow: it checks
  that the tag matches `<Version>` in the csproj, packs the library and pushes it to nuget.org with NuGet Trusted
  Publishing.
