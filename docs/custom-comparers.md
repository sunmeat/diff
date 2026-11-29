# Custom comparers

[Українська](uk/custom-comparers.md) · [README](../README.md)

Implement `IDiffComparer.TryCompare` and add it to `DiffOptions.Comparers`. Return true or false to decide equality for the pair, or null to continue with the default algorithm. Comparers are evaluated in registration order after null and runtime type checks. Callbacks receive the typed path and run in the comparison process. They should be pure and thread-safe for reuse.
