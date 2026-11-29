# Patch creation and application

[Українська](uk/patches.md) · [README](../README.md)

`CreateJsonPatch` emits RFC 6902 add, remove and replace operations. `ApplyJsonPatch` supports all six operations, including move, copy and test. Array indices are checked after each operation and pointers use RFC 6901. A failed test or missing path throws `DiffPatchConflictException`. A caller can add a `test` operation to require a specific previous value. JSON Patch is an ordered operation array. JSON Merge Patch is a separate format with different null and array semantics.

`CreatePatch<T>` accepts concrete CLR models whose public state round-trips through System.Text.Json, including compatible classes and records, one-dimensional arrays, lists and string-keyed dictionaries. It rejects ignored or recognized sensitive members, polymorphism, cycles, shared references and unsupported serialization metadata. `Apply` verifies the complete source and creates a new model. The application owns any serialized payload and should store it securely.
