# Reversing patches

[Українська](uk/reverse-patches.md) · [README](../README.md)

For object patches, `Diff.Reverse(patch)` swaps independent snapshots and re-generates operations. Applying the inverse checks the previously patched state. `ReverseJsonPatch(original, patch)` applies the patch locally then generates a patch back to the original document. Reversal restores JSON structure, including explicit nulls. Formatting and property ordering may change.
