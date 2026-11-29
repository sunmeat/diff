# Binary comparison

[Українська](uk/binary.md) · [README](../README.md)

Byte arrays, spans, memory and streams are compared by absolute offsets relative to the starting position. The stream implementation reads two fixed-size blocks. Changes report an offset, an exact byte count and up to 16 bytes of hexadecimal preview. Insertions in the middle can shift a range because this algorithm compares offsets. `StopAfterFirstDifference` supports inexpensive equality checks when the inputs differ early.
