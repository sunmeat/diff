# Collections

[Українська](uk/collections.md) · [README](../README.md)

Ordered comparison pairs items by position. Multiset comparison retains duplicate counts and matches compatible items within a visit budget. Scalar collections can use hashed matching. `CompareCollections(before, after, x => x.Id)` pairs unique keys, reports position changes, and detects nested field changes. Tuple keys support composite identities. Duplicate keys are rejected and `IgnoreCollectionOrder` suppresses keyed position changes.
