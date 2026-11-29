# Benchmarks

[Українська](uk/benchmarks.md) · [README](../README.md)

BenchmarkDotNet 0.15.8 measures .NET 10 implementations for equivalent nested-model inputs, text and JSON workloads, and positional/keyed collections of 100, 10,000 and 100,000 records. Binary, JSON Patch and cold first-use scenarios use separate benchmarks.

```shell
dotnet run -c Release --project benchmarks/Sunmeat.Diff.Benchmarks -- --filter '*EqualityBenchmarks*' '*WorkloadBenchmarks*' --job short --warmupCount 2 --iterationCount 3 --iterationTime 120 --launchCount 1
dotnet run -c Release --project benchmarks/Sunmeat.Diff.Benchmarks -- --filter '*ColdStart*' --job dry
```

The equality scenarios return a boolean. Text and JSON adapters measure the additional cost when an implementation produces a diff to determine equality. Manual equality and record equality use a known shape. Collection and patch timings represent different tasks. The first-use benchmark uses an isolated process and one measured invocation.

[Benchmark workflow](https://github.com/sunmeat/diff/actions/workflows/benchmarks.yml)

## Measured results

BenchmarkDotNet ran on GitHub Actions Ubuntu 26.04.1 with an AMD EPYC 9V45, four logical CPUs, and the standard public runner allocation of 16 GB RAM. SDK 11.0.100 hosted .NET 10.0.15 with x64 RyuJIT. The warm job used one launch, two warmups and three 120 ms measurement iterations. The cold job measured one invocation in a fresh process.

The measurements use commit befca72. Long-running cases on the shared runner show wider uncertainty, particularly at 100,000 entries. See the raw reports for confidence intervals. Rows with different tasks measure comparable inputs rather than identical work.

[Run](https://github.com/sunmeat/diff/actions/runs/46294665180) · [Raw CSV and HTML](https://github.com/sunmeat/diff/actions/runs/46294665180/artifacts/15323094888) · [GitHub runner specifications](https://docs.github.com/en/actions/reference/runners/github-hosted-runners#standard-github-hosted-runners-for-public-repositories)

### Nested object equality

| Method | Equal | Mean | Allocated |
| --------------------- | ------ | ---------------: | ----------: |
| Manual | False | 1.6720 ns | - |
| DotNetRecordEquality | False | 1.6560 ns | - |
| Sunmeat | False | 1,006.0994 ns | 3592 B |
| CompareNetObjects | False | 11,277.2325 ns | 5809 B |
| DeepEqual | False | 1,792.0065 ns | 5472 B |
| ObjectsComparer | False | 21,225.8456 ns | 15011 B |
| Manual | True | 0.9436 ns | - |
| DotNetRecordEquality | True | 0.6355 ns | - |
| Sunmeat | True | 1,077.1433 ns | 3576 B |
| CompareNetObjects | True | 2,150.2428 ns | 5016 B |
| DeepEqual | True | 1,103.8490 ns | 1312 B |
| ObjectsComparer | True | 21,999.1869 ns | 15147 B |

### JSON structure equality

| Method | Mean | Allocated |
| -------------- | ---------: | ----------: |
| Sunmeat | 455.0 μs | 295.84 KB |
| JsonDiffPatch | 155.6 μs | 524.49 KB |

### Text equality and line differences

| Method | Mean | Allocated |
| ---------------------- | ---------------: | ----------: |
| OrdinalStringEquality | 0.0156 ns | - |
| SunmeatLineResult | 22,673.1211 ns | 146466 B |
| DiffPlexLineResult | 58,494.3047 ns | 129880 B |

### Collections, binary and patch workloads

| Method | Count | Mean | Allocated |
| -------------- | ------- | ---------------: | ------------: |
| Positional | 100 | 5.323 μs | 19.32 KB |
| Keyed | 100 | 17.351 μs | 58.26 KB |
| JsonStructure | 100 | 409.143 μs | 245.84 KB |
| BinaryRanges | 100 | 3.818 μs | 1.8 KB |
| GeneratePatch | 100 | 477.093 μs | 233.33 KB |
| ApplyPatch | 100 | 315.182 μs | 138.17 KB |
| Positional | 10000 | 587.336 μs | 1991.44 KB |
| Keyed | 10000 | 6,649.167 μs | 6665 KB |
| JsonStructure | 10000 | 3,964.402 μs | 2461.1 KB |
| BinaryRanges | 10000 | 337.330 μs | 1.84 KB |
| GeneratePatch | 10000 | 4,313.893 μs | 2335.64 KB |
| ApplyPatch | 10000 | 2,527.928 μs | 1117.02 KB |
| Positional | 100000 | 17,333.214 μs | 18936.6 KB |
| Keyed | 100000 | 109,876.301 μs | 64167.46 KB |
| JsonStructure | 100000 | 4,162.276 μs | 2461.1 KB |
| BinaryRanges | 100000 | 3,021.407 μs | 1.84 KB |
| GeneratePatch | 100000 | 3,658.240 μs | 2241.86 KB |
| ApplyPatch | 100000 | 2,487.850 μs | 1117.02 KB |

### First use in a fresh process

| Method | Mean | Allocated |
| -------------------- | ---------: | ----------: |
| FirstDeepComparison | 8.220 ms | 4.23 KB |
