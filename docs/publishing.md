# Pack, install and publish on NuGet

[Українська](uk/publishing.md) · [README](../README.md)

Run the release checks from the repository root.

```shell
dotnet restore
dotnet format --verify-no-changes --no-restore
dotnet build -c Release
dotnet test -c Release
dotnet pack -c Release -o artifacts
bash scripts/check-readme.sh
bash scripts/check-package.sh artifacts
```

On Windows run `./scripts/check-readme.ps1` and `./scripts/check-package.ps1 artifacts`. To produce just the core package, run the following.

```shell
dotnet pack src/Sunmeat.Diff/Sunmeat.Diff.csproj -c Release -o artifacts
```

The outputs are `artifacts/Sunmeat.Diff.1.0.0.nupkg` and `artifacts/Sunmeat.Diff.1.0.0.snupkg`. To install locally, run `dotnet add package Sunmeat.Diff --version 1.0.0 --source /absolute/path/to/diff/artifacts` in an independent project.

After approval, configure the NuGet.org trusted publishing policy for `sunmeat/diff`, `publish.yml`, and environment `nuget`. Allow creation of the package ID for the first release. Set `NUGET_USER` to the NuGet.org username. Dispatch **Publish NuGet** on `main` and enter `Sunmeat.Diff`. Check both archive assets and the rendered NuGet README after indexing. [Trusted publishing](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing)
