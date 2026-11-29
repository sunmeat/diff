# Architecture

[Українська](uk/architecture.md) · [README](../README.md)

The library depends only on .NET. A comparison has an isolated visit budget, sanitized snapshots and structured paths. A weak type cache holds reflection metadata. Reference tracking uses object identity and releases active pairs on exit. Files reuse the binary range algorithm and reports consume finished changes. Patch operations use independent parsed snapshots and never execute commands. [Roadmap](roadmap.md)

## Comparable tools

| Library | Focus in the reviewed version | License |
| --- | --- | --- |
| Compare-Net-Objects 4.84.0 | Reflective comparison with detailed CLR object differences | MS-PL |
| DeepEqual 5.1.0 | Configurable equality for CLR graphs | MIT |
| ObjectsComparer 1.4.1 | Member-specific rules and object comparisons | MIT |
| DiffPlex 1.9.0 | Text tokenization and visual text differences | Apache-2.0 |
| JsonDiffPatch.Net 2.5.0 | JSON differences and inverse deltas | MIT |

Microsoft XML Diff/Patch specializes in XML comparison and patching. Directory tools such as Git and GNU diff compare trees or files. The benchmark references are confined to the benchmark project.

[Compare-Net-Objects](https://github.com/GregFinzer/Compare-Net-Objects) · [DeepEqual](https://github.com/jamesfoster/DeepEqual) · [ObjectsComparer](https://github.com/ValeraT1982/ObjectsComparer) · [DiffPlex](https://github.com/mmanela/diffplex) · [JsonDiffPatch.Net](https://github.com/wbish/jsondiffpatch.net)
