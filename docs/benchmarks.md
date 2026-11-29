# Benchmarks

[Українська](uk/benchmarks.md) · [README](../README.md)

BenchmarkDotNet 0.15.8 measures .NET 10 implementations for equivalent nested-model inputs, text and JSON workloads, and positional/keyed collections of 100, 10,000 and 100,000 records. Binary, JSON Patch and cold first-use scenarios use separate benchmarks.

```shell
dotnet run -c Release --project benchmarks/Sunmeat.Diff.Benchmarks -- --filter '*EqualityBenchmarks*' '*WorkloadBenchmarks*' --job short --warmupCount 2 --iterationCount 3 --iterationTime 120 --launchCount 1
dotnet run -c Release --project benchmarks/Sunmeat.Diff.Benchmarks -- --filter '*ColdStart*' --job dry
```

The equality scenarios return a boolean. Text and JSON adapters measure the additional cost when an implementation produces a diff to determine equality. Manual equality and record equality use a known shape. Collection and patch timings represent different tasks. The first-use benchmark uses an isolated process and one measured invocation.

[Benchmark workflow](https://github.com/sunmeat/diff/actions/workflows/benchmarks.yml)
