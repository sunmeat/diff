# Вимірювання продуктивності

[English](../benchmarks.md) · [README](../../README.uk.md)

BenchmarkDotNet 0.15.8 вимірює реалізації на .NET 10 для однакових вкладених моделей, тексту, JSON і колекцій із 100, 10 000 та 100 000 записів. Побайтове порівняння, JSON Patch і перший виклик вимірюються окремо.

```shell
dotnet run -c Release --project benchmarks/Sunmeat.Diff.Benchmarks -- --filter '*EqualityBenchmarks*' '*WorkloadBenchmarks*' --job short --warmupCount 2 --iterationCount 3 --iterationTime 120 --launchCount 1
dotnet run -c Release --project benchmarks/Sunmeat.Diff.Benchmarks -- --filter '*ColdStart*' --job dry
```

Сценарії рівності повертають логічне значення. Для тексту й JSON адаптери також враховують витрати на обчислення відмінностей, якщо реалізація використовує їх для визначення рівності. Ручне порівняння й рівність записів використовують відому модель. Порівняння колекцій і побудова патчів мають окремі метрики. Тест першого виклику запускає окремий процес і виконує одне вимірювання.

[Workflow вимірювань](https://github.com/sunmeat/diff/actions/workflows/benchmarks.yml)
