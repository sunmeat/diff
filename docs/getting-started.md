# Getting started

[Українська](uk/getting-started.md) · [README](../README.md)

Install from the [local feed](publishing.md) while the initial release is prepared. Import `Sunmeat.Diff` and call `Diff.Compare(before, after)`. The [README](../README.md) has short C# examples for objects, text and JSON Patch.

Run the interactive console playground with `dotnet run --project samples/Diff.Playground`. It accepts your own texts, documents, paths and hex values. The option `--uk` enables Ukrainian diagnostics for object, JSON, XML, file and directory modes. Run `dotnet run --project samples/Diff.Playground -- --report-dir reports --uk` to generate example HTML reports from synthetic data.

[Report gallery](html-reports.md) · [Options](comparison-options.md) · [File modes](files.md) · [Limits](security.md)
