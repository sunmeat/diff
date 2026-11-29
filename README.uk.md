![Логотип Sunmeat.Diff](https://raw.githubusercontent.com/sunmeat/diff/main/docs/diff.png)

# Sunmeat.Diff

**Every change tells a story.**

**Compare anything. Understand everything.**

Diff порівнює об’єкти .NET, текст, JSON, XML, двійкові дані, файли й каталоги. Бібліотека надає структуровані шляхи змін, оборотні патчі й автономні звіти.

[![NuGet](https://img.shields.io/nuget/v/Sunmeat.Diff?label=NuGet)](https://www.nuget.org/packages/Sunmeat.Diff)
[![CI](https://github.com/sunmeat/diff/actions/workflows/ci.yml/badge.svg)](https://github.com/sunmeat/diff/actions/workflows/ci.yml)
[![MIT](https://img.shields.io/badge/license-MIT-blue)](https://github.com/sunmeat/diff/blob/main/LICENSE)
[![.NET](https://img.shields.io/badge/.NET-8%20%7C%209%20%7C%2010%20%7C%2011-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![Підтримати розробку](https://img.shields.io/badge/Support_development-EA4AAA?logo=githubsponsors&logoColor=white)](https://sunmeat.dev/support)

[English](https://github.com/sunmeat/diff/blob/main/README.md)

## Встановлення

Версію **1.0.0** підготовлено до випуску. До публікації зберіть і встановіть пакет із локального джерела. [Збирання й публікація](https://github.com/sunmeat/diff/blob/main/docs/uk/publishing.md)

Після публікації на NuGet.org установіть цю версію через .NET CLI.

```shell
dotnet add package Sunmeat.Diff --version 1.0.0
```

Ядро орієнтовано на .NET 8, 9, 10 і 11. Матриця CI показує перевірені поєднання .NET та ОС. [Сумісність](https://github.com/sunmeat/diff/blob/main/docs/uk/compatibility.md)

## Швидкий старт

### Порівняння об’єктів

```csharp
using Sunmeat.Diff;

var before = new Person("Olena", "Kyiv");
var after = new Person("Olena", "Lviv");
var result = Diff.Compare(before, after);

Console.WriteLine(result.ToText());
result.SaveHtml("comparison.html");

record Person(string Name, string City);
```

### Порівняння тексту

```csharp
using Sunmeat.Diff;

var result = Diff.CompareText("Old title\n", "New title\n");
Console.WriteLine(result.ToUnifiedDiff());
```

### Створення, застосування й скасування патча JSON

```csharp
using Sunmeat.Diff;

const string before = "{\"published\":false}";
const string after = "{\"published\":true}";
string patch = Diff.CreateJsonPatch(before, after);
string updated = Diff.ApplyJsonPatch(before, patch);
string restored = Diff.ApplyJsonPatch(updated, Diff.ReverseJsonPatch(before, patch));
Console.WriteLine(restored);
```

### Зміна моделі CLR

```csharp
using Sunmeat.Diff;

var before = new Document("Draft");
var after = new Document("Published");
var patch = Diff.CreatePatch(before, after);
var updated = Diff.Apply(before, patch);
var restored = Diff.Apply(updated, Diff.Reverse(patch));
Console.WriteLine(restored.Title);

record Document(string Title);
```

## Режими порівняння

| Дані | Особливості |
| --- | --- |
| Об’єкти й колекції | Публічні члени, вкладені значення, словники, елементи за ключами, цикли, допуски й власні правила |
| Текст | Рядки, слова, скаляри Unicode, графеми й unified diff |
| JSON · XML | Структурне порівняння з лімітами вхідних даних |
| Файли, каталоги й байти | Скасування операцій, потокові двійкові діапазони, пошук перейменувань і переміщень |
| Патчі та звіти | RFC 6902, оборотні патчі моделей CLR, текст, JSON, Markdown, CSV та автономний HTML |

## Документація та приклади

[Початок роботи](https://github.com/sunmeat/diff/blob/main/docs/uk/getting-started.md) · [Параметри](https://github.com/sunmeat/diff/blob/main/docs/uk/comparison-options.md) · [Патчі](https://github.com/sunmeat/diff/blob/main/docs/uk/patches.md) · [Звіти HTML](https://github.com/sunmeat/diff/blob/main/docs/uk/html-reports.md) · [Безпека](https://github.com/sunmeat/diff/blob/main/docs/uk/security.md) · [Порівняльні вимірювання](https://github.com/sunmeat/diff/blob/main/docs/uk/benchmarks.md)

## Екосистема Sunmeat

| Бібліотека | Призначення |
| --- | --- |
| [Sunmeat.Prism](https://github.com/sunmeat/prism) | Серіалізація в шість форматів |
| [Sunmeat.Pulse](https://github.com/sunmeat/pulse) | Структуровані журнали й виведення в терміналі |
| [Sunmeat.Guard](https://github.com/sunmeat/guard) | Перевірки аргументів і повторно використовувані валідатори |
| [Sunmeat.Diff](https://github.com/sunmeat/diff) | Порівняння даних і оборотні патчі |

---

## ❤️ Підтримайте проєкт

Sunmeat.Diff — безкоштовне програмне забезпечення
з відкритим вихідним кодом, яке створює та підтримує
незалежний розробник.

Якщо Diff заощаджує ваш час, допомагає краще розуміти
зміни або стає корисною частиною ваших проєктів,
ви можете підтримати його подальший розвиток.

Створення та підтримка безкоштовних інструментів
для розробників потребують часу, зусиль і ресурсів.

Ваша підтримка допомагає фінансувати:

- Нові алгоритми порівняння та формати даних.
- Покращення продуктивності й оптимізацію.
- Красиві звіти та інструменти для розробників.
- Документацію, приклади й автоматизовані тести.
- Довгострокову підтримку та сумісність.
- Інструменти розробки, інфраструктуру та підписки
  на сервіси штучного інтелекту.
- Нові відкриті .NET-бібліотеки для спільноти.

Кожен внесок, незалежно від його розміру, має значення.

Навіть невеликий донат може допомогти перетворити
наступну ідею на ще один безкоштовний інструмент
для розробників.

[![Підтримати розробку](https://img.shields.io/badge/Support_development-EA4AAA?style=for-the-badge&logo=githubsponsors&logoColor=white)](https://sunmeat.dev/support)

[![Patreon](https://img.shields.io/badge/Patreon-000000?style=for-the-badge&logo=patreon&logoColor=white)](https://www.patreon.com/sunmeat)
[![Monobank](https://img.shields.io/badge/Monobank-181717?style=for-the-badge&logoColor=white)](https://send.monobank.ua/2YRyvEGWAn)

Фінансова підтримка є цілком добровільною.
Усі можливості бібліотеки залишаються безкоштовними
та відкритими.

Ви також можете підтримати проєкт, поставивши зірочку
на GitHub, повідомивши про помилки, долучившись до
розробки або розповівши про Diff іншим розробникам.

[![Star on GitHub](https://img.shields.io/badge/Star_on_GitHub-181717?style=for-the-badge&logo=github&logoColor=white)](https://github.com/sunmeat/diff)
[![Developer website](https://img.shields.io/badge/sunmeat.dev-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)](https://sunmeat.dev/)

---

**Створено з допитливістю. Відкрито для спільноти.**

Copyright © 2026 Oleksandr Zahoruiko · [sunmeat.dev](https://sunmeat.dev/)
