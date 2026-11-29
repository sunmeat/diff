# Compatibility

[Українська](uk/compatibility.md) · [README](../README.md)

The core targets net8.0, net9.0, net10.0 and net11.0. Build the repository with SDK 11.0.100 or a compatible later 11.0 feature band. CI tests runtimes and local package installation in separate Windows, macOS and Linux jobs. See the run for your commit. Native AOT and trimming require separate validation for reflection-based comparison and object patches. [CI matrix](https://github.com/sunmeat/diff/actions/workflows/ci.yml)
