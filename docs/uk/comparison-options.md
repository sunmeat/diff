# Параметри порівняння

[English](../comparison-options.md) · [README](../../README.uk.md)

Типово Diff використовує порядкове порівняння рядків і точні числові значення та враховує тип часу виконання. Параметри `IgnoreCase`, `IgnoreWhitespace`, `IgnoreDictionaryKeyCase` та `IgnoreCollectionOrder` змінюють ці правила. Задавайте точні шляхи через `IgnoredPaths`, імена членів через `IgnoredMembers` або типізований предикат через `IncludeMember`. `Diff.Between` підтримує виключення через вирази. `Diff.Configure` повторно використовує політику. Для паралельного використання делегати мають бути потокобезпечними.

Ліміти `MaxDepth`, `MaxNodes`, `MaxCollectionSize`, `MaxInputSize`, `MaxChanges`, `MaxValueLength` і `MaxReportCharacters` обмежують обхід, вхідні дані та знімки. Якщо бюджет вичерпано, перевірте `DiffResult.Limit`.
