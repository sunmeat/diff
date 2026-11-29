# Structural JSON

[Українська](uk/json.md) · [README](../README.md)

`CompareJson` ignores whitespace outside values and object property order. Property names stay ordinal and case-sensitive. JSON null and missing properties are distinct. Decimal exponents are compared structurally. Duplicate properties are rejected at all levels. Arrays preserve position by default. `IgnoreCollectionOrder` enables multiset comparison. [JSON Patch](patches.md)
