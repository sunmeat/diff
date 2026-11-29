# Typed paths

[Українська](uk/paths.md) · [README](../README.md)

`DiffPath` has Member, Index, Key and Identity segments. A display path may look like `Home.City`, `Items[2]`, or `Settings["a.b"]`. Consumers can read `Segments` to avoid parsing display text. `ToJsonPointer()` escapes slashes and tildes according to RFC 6901. Stable keyed identities require an array lookup before they can be represented as a JSON Pointer.
