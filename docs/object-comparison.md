# Object comparison

[Українська](uk/object-comparison.md) · [README](../README.md)

Diff walks public instance fields and readable public properties. It skips static members, delegates, indexers and members marked `[DiffIgnore]`. Records and regular classes use the same structural rules. Tuples use their element positions. A throwing public getter raises a sanitized exception and can have application side effects. Only compare trusted live CLR models.
