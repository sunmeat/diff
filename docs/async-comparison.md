# Asynchronous comparison

[Українська](uk/async-comparison.md) · [README](../README.md)

`CompareFilesAsync`, `CompareBinaryAsync`, and `CompareDirectoriesAsync` use asynchronous stream reads and take a cancellation token. Directory enumeration is synchronous and checks cancellation per entry. Individual text and document algorithms are synchronous after a bounded read. Progress callbacks run at I/O or comparison boundaries. Streams stay open.
