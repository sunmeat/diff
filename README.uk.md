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

Поточна опублікована версія — **1.0.0**. Пакет доступний на NuGet; також можна зібрати й установити його локально. [Збирання й публікація](https://github.com/sunmeat/diff/blob/main/docs/uk/publishing.md)

Встановіть цю версію через .NET CLI:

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

Незалежні бібліотеки .NET зі спільною філософією: простий API, модульність і відкритий код.

| Бібліотека | Призначення | NuGet / Статус |
| --- | --- | --- |
| [Sunmeat.Prism](https://github.com/sunmeat/prism) | Серіалізація та перетворення форматів | [NuGet](https://www.nuget.org/packages/Sunmeat.Prism) |
| [Sunmeat.Pulse](https://github.com/sunmeat/pulse) | Структуроване логування | [NuGet](https://www.nuget.org/packages/Sunmeat.Pulse) |
| [Sunmeat.Nexus](https://github.com/sunmeat/nexus) | HTTP-запити та взаємодія з API | [NuGet](https://www.nuget.org/packages/Sunmeat.Nexus) |
| [Sunmeat.Lens](https://github.com/sunmeat/lens) | Аналіз коду та візуалізація архітектури | [NuGet](https://www.nuget.org/packages/Sunmeat.Lens) · [Roslyn](https://www.nuget.org/packages/Sunmeat.Lens.Roslyn) · [Raster](https://www.nuget.org/packages/Sunmeat.Lens.Raster) |
| [Sunmeat.Guard](https://github.com/sunmeat/guard) | Валідація та перевірка аргументів | [NuGet](https://www.nuget.org/packages/Sunmeat.Guard) |
| [Sunmeat.Diff](https://github.com/sunmeat/diff) **(цей проєкт)** | Порівняння даних і патчі | [NuGet](https://www.nuget.org/packages/Sunmeat.Diff) |
| [Sunmeat.Morph](https://github.com/sunmeat/morph) | Зіставлення та перетворення об’єктів | [NuGet](https://www.nuget.org/packages/Sunmeat.Morph) |
| [Sunmeat.Forge](https://github.com/sunmeat/forge) | Синтетичні та тестові дані | [NuGet](https://www.nuget.org/packages/Sunmeat.Forge) |
| [Sunmeat.Signal](https://github.com/sunmeat/signal) | Багатоканальні сповіщення | [NuGet](https://www.nuget.org/packages/Sunmeat.Signal) · [Extensions.DependencyInjection](https://www.nuget.org/packages/Sunmeat.Signal.Extensions.DependencyInjection) |
| [Sunmeat.Vault](https://github.com/sunmeat/vault) | Криптографія та зберігання секретів | [NuGet](https://www.nuget.org/packages/Sunmeat.Vault) |
| [Sunmeat.Portal](https://github.com/sunmeat/portal) | Файлові системи, сховища та резервні копії | [NuGet](https://www.nuget.org/packages/Sunmeat.Portal/) |
| [Sunmeat.Scribe](https://github.com/sunmeat/scribe) | Створення та обробка документів | [NuGet 1.0.0](https://www.nuget.org/packages/Sunmeat.Scribe/1.0.0) |
| [Sunmeat.Flux](https://github.com/sunmeat/flux) | Внутрішньопроцесний Mediator, CQRS та Event Bus | [NuGet 1.0.0](https://www.nuget.org/packages/Sunmeat.Flux/) |
| [Sunmeat.Synapse](https://github.com/sunmeat/synapse) | Єдиний API для хмарних і локальних ШІ-моделей, маршрутизація та контроль витрат | [NuGet 1.0.0](https://www.nuget.org/packages/Sunmeat.Synapse/) |

[Усі опубліковані пакети](https://www.nuget.org/profiles/sunmeat) · [Сайт екосистеми](https://sunmeat.dev/dotnet)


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
[![Зірка на GitHub](https://img.shields.io/badge/Star_on_GitHub-181717?style=for-the-badge&logo=github&logoColor=white)](https://github.com/sunmeat/diff)
[![Сайт розробника](https://img.shields.io/badge/sunmeat.dev-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)](https://sunmeat.dev/)


Фінансова підтримка є цілком добровільною.
Усі можливості бібліотеки залишаються безкоштовними
та відкритими.

Ви також можете підтримати проєкт, поставивши зірочку
на GitHub, повідомивши про помилки, долучившись до
розробки або розповівши про Diff іншим розробникам.


---

**Створено з допитливістю. Відкрито для спільноти.**

Copyright © 2026 Oleksandr Zahoruiko · [sunmeat.dev](https://sunmeat.dev/)
