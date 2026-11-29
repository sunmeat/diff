# Numbers and dates

[Українська](uk/numeric-comparison.md) · [README](../README.md)

Exact number comparison preserves integer precision beyond IEEE 754 and compares decimal digits and exponents without converting all inputs to double. Optional absolute and relative tolerance use decimal arithmetic when applicable and a finite double fallback. NaN equals NaN for the same scalar type, negative zero equals zero, and opposite infinities differ. Temporal tolerance uses UTC ticks for DateTimeOffset and the stored ticks for DateTime, TimeOnly and TimeSpan. DateOnly uses day numbers.
