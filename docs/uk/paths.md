# Типізовані шляхи

[English](../paths.md) · [README](../../README.uk.md)

`DiffPath` містить сегменти Member, Index, Key та Identity. Відображення може мати вигляд `Home.City`, `Items[2]` або `Settings["a.b"]`. Для програмної обробки читайте `Segments`. `ToJsonPointer()` кодує скісну риску й тильду за RFC 6901. Для перетворення стабільних ідентифікаторів у JSON Pointer спочатку визначте їхні індекси в масиві.
