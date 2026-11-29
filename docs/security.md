# Security and privacy

[Українська](uk/security.md) · [README](../README.md)

Default masking recognizes Password, AccessToken, RefreshToken, ApiKey and Secret names for object and JSON values. Add names using `options.Redact(name)` or provide a typed `RedactPath` callback. Built-in masking cannot infer secrets in free text, blobs, names or other fields. Markdown and HTML escape content, terminal text removes control characters, and CSV guards against formulas. Structural parsing and enumeration have depth, size, change and work limits. Directory comparison is read-only. Lookup and open are separate filesystem operations, so use controlled roots when the filesystem can change concurrently. JSON patches intentionally carry values and should be handled as data.
