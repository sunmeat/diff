# Початок роботи

[English](../getting-started.md) · [README](../../README.uk.md)

Установіть пакет із [локального джерела](publishing.md), поки готується перший випуск. Імпортуйте `Sunmeat.Diff` і викличте `Diff.Compare(before, after)`. У [README](../../README.uk.md) є короткі приклади C# для об’єктів, тексту та JSON Patch.

Інтерактивний приклад запускається командою `dotnet run --project samples/Diff.Playground`. Він приймає власні тексти, документи, шляхи й шістнадцяткові значення. Прапорець `--uk` вмикає українські повідомлення для режимів об’єктів, JSON, XML, файлів і каталогів. Команда `dotnet run --project samples/Diff.Playground -- --report-dir reports --uk` створює зразки HTML-звітів із вигаданих даних.

[Галерея звітів](html-reports.md) · [Параметри](comparison-options.md) · [Режими файлів](files.md) · [Ліміти](security.md)
