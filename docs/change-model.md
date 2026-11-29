# Change model

[Українська](uk/change-model.md) · [README](../README.md)

`DiffResult.Changes` is immutable. Its snapshots distinguish a missing value, explicit null, redaction, and bounded display text. Composite values use shape labels. A comparison can end early with a nonzero `Limit`, including a deliberately partial first-difference result. `AreEqual` is true only for a complete result with zero changes. Rendered diagnostics carry enough information to inspect changes. Use the dedicated patch API when you need to reconstruct values.
