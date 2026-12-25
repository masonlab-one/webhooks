# Contributing

Thanks for helping. A few rules keep the package small and dependable:

1. **Dependencies.** The core package has no dependencies; the ASP.NET Core package uses only the shared framework.
   Open an issue before adding one. The package must stay trim- and AOT-safe.
2. **Tests first.** Every behaviour change comes with a test in `tests/`, run on every target framework.
3. **Public API.** The public surface is tracked in `PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt` under
   `src/`. A build fails if you add, change or remove a public member without updating them. To add new entries, run:

   ```sh
   dotnet format analyzers --diagnostics RS0016
   ```

   Removing or changing a shipped entry is a breaking change.
4. **One type per file.** Each file in `src/` holds one type, named like the file. A test checks it.
5. **Docs.** A change to behaviour updates `docs/`, the README and `CHANGELOG.md` (under `[Unreleased]`) in the
   same pull request.
6. **Link the issue.** Write `For #16` on its own line in the pull request, not `Fixes #16`: an issue closes when the
   release with its fix is published, not at merge.

No contributor licence agreement is needed: contributions are accepted under the project's MIT OR Apache-2.0 licence.

## Reporting security issues

See [SECURITY.md](SECURITY.md). Please don't open a public issue.

## Build and test

You need the .NET 11 SDK (it builds the .NET 10 target too).

```sh
dotnet test
```

The build treats warnings as errors, and `dotnet format --verify-no-changes` must be clean.

## Releasing (maintainers)

The full release flow, with the checks each step runs, is in [RELEASING.md](https://github.com/masonlab-one/webhooks/blob/main/RELEASING.md).
