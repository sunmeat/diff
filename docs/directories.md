# Directories

[Українська](uk/directories.md) · [README](../README.md)

Directories are inventoried with relative paths. Reparse points and symlinks are excluded. Recursive mode is the default. A glob such as `obj/**` prunes a subtree and `*.log` matches each path segment. Content matching is exact by default. Rename detection compares candidate bytes with the same file length and reports only unambiguous one-to-one matches within its budget. Moves cross directory boundaries. Optional metadata compares file last-write times.
