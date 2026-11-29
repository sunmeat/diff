# Files

[Українська](uk/files.md) · [README](../README.md)

Auto mode recognizes valid JSON or XML when the two paths have matching recognized suffixes. It otherwise tries text, then binary. It detects UTF-8, UTF-16 and UTF-32 BOMs and accepts strict UTF-8 without a BOM. The default text file mode normalizes line endings. Explicit Text and Structural modes use the buffered input cap. Large files can be compared in streaming Binary mode.
