![Sunmeat.Diff logo](https://raw.githubusercontent.com/sunmeat/diff/main/docs/diff.png)

# Sunmeat.Diff

**Every change tells a story.**

**Compare anything. Understand everything.**

Diff compares .NET objects, text, JSON, XML, binary data, files, and directories. It provides structured change paths, reversible patches, and standalone reports.

[![NuGet](https://img.shields.io/nuget/v/Sunmeat.Diff?label=NuGet)](https://www.nuget.org/packages/Sunmeat.Diff)
[![CI](https://github.com/sunmeat/diff/actions/workflows/ci.yml/badge.svg)](https://github.com/sunmeat/diff/actions/workflows/ci.yml)
[![MIT](https://img.shields.io/badge/license-MIT-blue)](https://github.com/sunmeat/diff/blob/main/LICENSE)
[![.NET](https://img.shields.io/badge/.NET-8%20%7C%209%20%7C%2010%20%7C%2011-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![Support development](https://img.shields.io/badge/Support_development-EA4AAA?logo=githubsponsors&logoColor=white)](https://sunmeat.dev/support)

[Українська](https://github.com/sunmeat/diff/blob/main/README.uk.md)

## Install

Current release: **1.0.0**. Install from NuGet or build and install locally. [Build and publish](https://github.com/sunmeat/diff/blob/main/docs/publishing.md)

Install this version using the .NET CLI:

```shell
dotnet add package Sunmeat.Diff --version 1.0.0
```

The core targets .NET 8, 9, 10, and 11. The CI matrix shows verified runtime and OS combinations. [Compatibility](https://github.com/sunmeat/diff/blob/main/docs/compatibility.md)

## Quick start

### Compare objects

```csharp
using Sunmeat.Diff;

var before = new Person("Olena", "Kyiv");
var after = new Person("Olena", "Lviv");
var result = Diff.Compare(before, after);

Console.WriteLine(result.ToText());
result.SaveHtml("comparison.html");

record Person(string Name, string City);
```

### Compare text

```csharp
using Sunmeat.Diff;

var result = Diff.CompareText("Old title\n", "New title\n");
Console.WriteLine(result.ToUnifiedDiff());
```

### Create, apply, and reverse a JSON patch

```csharp
using Sunmeat.Diff;

const string before = "{\"published\":false}";
const string after = "{\"published\":true}";
string patch = Diff.CreateJsonPatch(before, after);
string updated = Diff.ApplyJsonPatch(before, patch);
string restored = Diff.ApplyJsonPatch(updated, Diff.ReverseJsonPatch(before, patch));
Console.WriteLine(restored);
```

### Patch a CLR model

```csharp
using Sunmeat.Diff;

var before = new Document("Draft");
var after = new Document("Published");
var patch = Diff.CreatePatch(before, after);
var updated = Diff.Apply(before, patch);
var restored = Diff.Apply(updated, Diff.Reverse(patch));
Console.WriteLine(restored.Title);

record Document(string Title);
```

## Comparison modes

| Input | Highlights |
| --- | --- |
| Objects and collections | Public members, nested values, dictionaries, keyed items, cycle detection, tolerances, custom comparers |
| Text | Lines, words, Unicode scalars, graphemes, unified diff |
| JSON · XML | Structural comparison with bounded inputs |
| Files, directories, and bytes | Cancellable I/O, streaming binary ranges, optional rename and move detection |
| Patches and reports | RFC 6902, reversible CLR-model patches, text, JSON, Markdown, CSV, and offline HTML |

## Documentation and examples

[Getting started](https://github.com/sunmeat/diff/blob/main/docs/getting-started.md) · [Options](https://github.com/sunmeat/diff/blob/main/docs/comparison-options.md) · [Patches](https://github.com/sunmeat/diff/blob/main/docs/patches.md) · [HTML reports](https://github.com/sunmeat/diff/blob/main/docs/html-reports.md) · [Security](https://github.com/sunmeat/diff/blob/main/docs/security.md) · [Benchmarks](https://github.com/sunmeat/diff/blob/main/docs/benchmarks.md)

## Sunmeat ecosystem

Independent .NET libraries with a shared philosophy: simple APIs, modularity and open source.

| Library | Purpose | NuGet / Status |
| --- | --- | --- |
| [Sunmeat.Prism](https://github.com/sunmeat/prism) | Serialization and format conversion | [NuGet](https://www.nuget.org/packages/Sunmeat.Prism) |
| [Sunmeat.Pulse](https://github.com/sunmeat/pulse) | Structured logging | [NuGet](https://www.nuget.org/packages/Sunmeat.Pulse) |
| [Sunmeat.Nexus](https://github.com/sunmeat/nexus) | HTTP requests and API communication | [NuGet](https://www.nuget.org/packages/Sunmeat.Nexus) |
| [Sunmeat.Lens](https://github.com/sunmeat/lens) | Code analysis and architecture visualization | [NuGet](https://www.nuget.org/packages/Sunmeat.Lens) · [Roslyn](https://www.nuget.org/packages/Sunmeat.Lens.Roslyn) · [Raster](https://www.nuget.org/packages/Sunmeat.Lens.Raster) |
| [Sunmeat.Guard](https://github.com/sunmeat/guard) | Validation and argument checks | [NuGet](https://www.nuget.org/packages/Sunmeat.Guard) |
| [Sunmeat.Diff](https://github.com/sunmeat/diff) **(this project)** | Data comparison and patches | [NuGet](https://www.nuget.org/packages/Sunmeat.Diff) |
| [Sunmeat.Morph](https://github.com/sunmeat/morph) | Object mapping and transformation | [NuGet](https://www.nuget.org/packages/Sunmeat.Morph) |
| [Sunmeat.Forge](https://github.com/sunmeat/forge) | Synthetic data and test fixtures | [NuGet](https://www.nuget.org/packages/Sunmeat.Forge) |
| [Sunmeat.Signal](https://github.com/sunmeat/signal) | Multichannel notifications | [NuGet](https://www.nuget.org/packages/Sunmeat.Signal) · [Extensions.DependencyInjection](https://www.nuget.org/packages/Sunmeat.Signal.Extensions.DependencyInjection) |
| [Sunmeat.Vault](https://github.com/sunmeat/vault) | Cryptography and secret storage | [NuGet](https://www.nuget.org/packages/Sunmeat.Vault) |
| [Sunmeat.Portal](https://github.com/sunmeat/portal) | File systems, storage and backups | [NuGet](https://www.nuget.org/packages/Sunmeat.Portal/) |
| [Sunmeat.Scribe](https://github.com/sunmeat/scribe) | Document generation and processing | [NuGet 1.0.0](https://www.nuget.org/packages/Sunmeat.Scribe/1.0.0) |
| [Sunmeat.Flux](https://github.com/sunmeat/flux) | In-process Mediator, CQRS and Event Bus | [NuGet 1.0.0](https://www.nuget.org/packages/Sunmeat.Flux/) |
| [Sunmeat.Synapse](https://github.com/sunmeat/synapse) | Unified API for cloud and local AI models, routing and cost control | [NuGet 1.0.0](https://www.nuget.org/packages/Sunmeat.Synapse/) |

[All published packages](https://www.nuget.org/profiles/sunmeat) · [Ecosystem website](https://sunmeat.dev/dotnet)


---

## ❤️ Support the project

Sunmeat.Diff is free, open-source software created and
maintained by an independent developer.

If Diff saves you time, helps you understand changes,
or becomes a valuable part of your projects, consider
supporting its continued development.

Building and maintaining free developer tools takes
time, effort, and resources.

Your support helps fund:

- New comparison algorithms and supported data formats.
- Performance improvements and optimizations.
- Beautiful reports and developer tools.
- Documentation, examples, and automated tests.
- Long-term maintenance and platform compatibility.
- Development tools, infrastructure, and AI-assisted
  development subscriptions.
- New open-source .NET libraries for the community.

Every contribution, regardless of its size, makes a difference.

Even a small donation can help turn the next idea
into another free tool for developers.

[![Support development](https://img.shields.io/badge/Support_development-EA4AAA?style=for-the-badge&logo=githubsponsors&logoColor=white)](https://sunmeat.dev/support)
[![Patreon](https://img.shields.io/badge/Patreon-000000?style=for-the-badge&logo=patreon&logoColor=white)](https://www.patreon.com/sunmeat)
[![Monobank](https://img.shields.io/badge/Monobank-181717?style=for-the-badge&logoColor=white)](https://send.monobank.ua/2YRyvEGWAn)
[![Star on GitHub](https://img.shields.io/badge/Star_on_GitHub-181717?style=for-the-badge&logo=github&logoColor=white)](https://github.com/sunmeat/diff)
[![Developer website](https://img.shields.io/badge/sunmeat.dev-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)](https://sunmeat.dev/)


Financial support is entirely optional.
All library features remain free and open source.

You can also support the project by starring the repository,
reporting issues, contributing code, or sharing Diff with
other developers.


---

**Built with curiosity. Shared with the community.**

Copyright © 2026 Oleksandr Zahoruiko · [sunmeat.dev](https://sunmeat.dev/)
