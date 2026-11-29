# Архітектура

[English](../architecture.md) · [README](../../README.uk.md)

Бібліотека залежить лише від .NET. Кожен запуск має окремий бюджет обходу, безпечні знімки й типізовані шляхи. Слабкий кеш типів зберігає метадані рефлексії. Обхід відстежує посилання за ідентичністю об’єктів і видаляє активні пари після виходу. Файловий режим використовує спільний алгоритм двійкових діапазонів. Звіти працюють із готовими змінами. Патчі застосовуються до незалежних знімків без виконання команд. [Дорожня карта](roadmap.md)

## Інші інструменти

| Бібліотека | Призначення перевіреної версії | Ліцензія |
| --- | --- | --- |
| Compare-Net-Objects 4.84.0 | Порівняння об’єктів CLR через рефлексію з деталізацією змін | MS-PL |
| DeepEqual 5.1.0 | Налаштовувана рівність графів об’єктів CLR | MIT |
| ObjectsComparer 1.4.1 | Правила для окремих членів і порівняння об’єктів | MIT |
| DiffPlex 1.9.0 | Токенізація тексту й візуальне відображення змін | Apache-2.0 |
| JsonDiffPatch.Net 2.5.0 | Відмінності JSON та обернені дельти | MIT |

Microsoft XML Diff/Patch спеціалізується на порівнянні та патчах XML. Інструменти Git і GNU diff порівнюють каталоги або файли. Залежності для порівняльних вимірювань є лише в проєкті бенчмарків.

[Compare-Net-Objects](https://github.com/GregFinzer/Compare-Net-Objects) · [DeepEqual](https://github.com/jamesfoster/DeepEqual) · [ObjectsComparer](https://github.com/ValeraT1982/ObjectsComparer) · [DiffPlex](https://github.com/mmanela/diffplex) · [JsonDiffPatch.Net](https://github.com/wbish/jsondiffpatch.net)
