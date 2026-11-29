# Comparison options

[Українська](uk/comparison-options.md) · [README](../README.md)

By default Diff compares strings ordinally, uses exact numeric values and considers runtime type. Use `IgnoreCase`, `IgnoreWhitespace`, `IgnoreDictionaryKeyCase` and `IgnoreCollectionOrder` for explicit tolerance in those dimensions. Pass exact paths to `IgnoredPaths`, member names to `IgnoredMembers`, or a typed predicate to `IncludeMember`. `Diff.Between` supports expression-based exclusions. `Diff.Configure` reuses a policy. Callbacks are invoked by the caller’s comparison and should be thread-safe when shared.

Use `MaxDepth`, `MaxNodes`, `MaxCollectionSize`, `MaxInputSize`, `MaxChanges`, `MaxValueLength` and `MaxReportCharacters` to bound traversal, inputs and retained display snapshots. Check `DiffResult.Limit` for the termination reason.
