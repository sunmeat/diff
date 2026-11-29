# Text comparison

[Українська](uk/text-comparison.md) · [README](../README.md)

`CompareText` supports lines, words, Unicode scalars and graphemes. It trims a shared prefix and suffix, then uses a bounded longest common subsequence algorithm. Large unmatched regions use a delete/add fallback, with `IsMinimal` set to false. `ToUnifiedDiff()` uses context lines and marks absent final newlines. Exact line options produce a conventional unified diff for LF and CRLF files. Normalization, ignored whitespace and ignored empty lines make it a review view.
