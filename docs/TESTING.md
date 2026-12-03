# Testing

Test projects: Sunmeat.Diff.Tests. Run `dotnet test -c Release` from the solution root. Review [CI](../.github/workflows/ci.yml) for the actual matrix. Regression priorities: nested paths, equal and changed inputs, patch reversibility and deterministic reports. Use deterministic fixtures, isolated temporary resources and sanitized data. Record environment, commands and failures; keep performance tests separate in `Sunmeat.Diff.Benchmarks`.
