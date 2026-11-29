# Вимірювання продуктивності

[English](../benchmarks.md) · [README](../../README.uk.md)

BenchmarkDotNet 0.15.8 вимірює реалізації на .NET 10 для однакових вкладених моделей, тексту, JSON і колекцій із 100, 10 000 та 100 000 записів. Побайтове порівняння, JSON Patch і перший виклик вимірюються окремо.

```shell
dotnet run -c Release --project benchmarks/Sunmeat.Diff.Benchmarks -- --filter '*EqualityBenchmarks*' '*WorkloadBenchmarks*' --job short --warmupCount 2 --iterationCount 3 --iterationTime 120 --launchCount 1
dotnet run -c Release --project benchmarks/Sunmeat.Diff.Benchmarks -- --filter '*ColdStart*' --job dry
```

Сценарії рівності повертають логічне значення. Для тексту й JSON адаптери також враховують витрати на обчислення відмінностей, якщо реалізація використовує їх для визначення рівності. Ручне порівняння й рівність записів використовують відому модель. Порівняння колекцій і побудова патчів мають окремі метрики. Тест першого виклику запускає окремий процес і виконує одне вимірювання.

[Workflow вимірювань](https://github.com/sunmeat/diff/actions/workflows/benchmarks.yml)

## Фактичні результати

BenchmarkDotNet працював у GitHub Actions під Ubuntu 26.04.1 на AMD EPYC 9V45 із чотирма логічними процесорами та стандартними для публічного runner 16 ГБ пам’яті. SDK 11.0.100 запускав .NET 10.0.15 з x64 RyuJIT. Прогрітий запуск мав один старт, два прогрівання і три вимірювання по 120 мс. Холодний запуск виміряв один виклик у новому процесі.

Замір зроблено на коміті befca72. Тривалі операції у спільному середовищі мають більший розкид, зокрема для 100 000 елементів. Довірчі інтервали наведено у вихідних звітах. Різні операції використовують зіставні дані, а обсяг їхньої роботи може різнитися.

[Запуск](https://github.com/sunmeat/diff/actions/runs/46294665180) · [Дані CSV та HTML](https://github.com/sunmeat/diff/actions/runs/46294665180/artifacts/15323094888) · [Характеристики runner GitHub](https://docs.github.com/en/actions/reference/runners/github-hosted-runners#standard-github-hosted-runners-for-public-repositories)

### Рівність вкладених об’єктів

| Метод | Рівні | Середнє | Виділено |
| --------------------- | ------ | ---------------: | ----------: |
| Manual | False | 1.6720 ns | - |
| DotNetRecordEquality | False | 1.6560 ns | - |
| Sunmeat | False | 1,006.0994 ns | 3592 B |
| CompareNetObjects | False | 11,277.2325 ns | 5809 B |
| DeepEqual | False | 1,792.0065 ns | 5472 B |
| ObjectsComparer | False | 21,225.8456 ns | 15011 B |
| Manual | True | 0.9436 ns | - |
| DotNetRecordEquality | True | 0.6355 ns | - |
| Sunmeat | True | 1,077.1433 ns | 3576 B |
| CompareNetObjects | True | 2,150.2428 ns | 5016 B |
| DeepEqual | True | 1,103.8490 ns | 1312 B |
| ObjectsComparer | True | 21,999.1869 ns | 15147 B |

### Рівність структури JSON

| Метод | Середнє | Виділено |
| -------------- | ---------: | ----------: |
| Sunmeat | 455.0 μs | 295.84 KB |
| JsonDiffPatch | 155.6 μs | 524.49 KB |

### Рівність тексту та відмінності рядків

| Метод | Середнє | Виділено |
| ---------------------- | ---------------: | ----------: |
| OrdinalStringEquality | 0.0156 ns | - |
| SunmeatLineResult | 22,673.1211 ns | 146466 B |
| DiffPlexLineResult | 58,494.3047 ns | 129880 B |

### Колекції, двійкові дані й патчі

| Метод | Кількість | Середнє | Виділено |
| -------------- | ------- | ---------------: | ------------: |
| Positional | 100 | 5.323 μs | 19.32 KB |
| Keyed | 100 | 17.351 μs | 58.26 KB |
| JsonStructure | 100 | 409.143 μs | 245.84 KB |
| BinaryRanges | 100 | 3.818 μs | 1.8 KB |
| GeneratePatch | 100 | 477.093 μs | 233.33 KB |
| ApplyPatch | 100 | 315.182 μs | 138.17 KB |
| Positional | 10000 | 587.336 μs | 1991.44 KB |
| Keyed | 10000 | 6,649.167 μs | 6665 KB |
| JsonStructure | 10000 | 3,964.402 μs | 2461.1 KB |
| BinaryRanges | 10000 | 337.330 μs | 1.84 KB |
| GeneratePatch | 10000 | 4,313.893 μs | 2335.64 KB |
| ApplyPatch | 10000 | 2,527.928 μs | 1117.02 KB |
| Positional | 100000 | 17,333.214 μs | 18936.6 KB |
| Keyed | 100000 | 109,876.301 μs | 64167.46 KB |
| JsonStructure | 100000 | 4,162.276 μs | 2461.1 KB |
| BinaryRanges | 100000 | 3,021.407 μs | 1.84 KB |
| GeneratePatch | 100000 | 3,658.240 μs | 2241.86 KB |
| ApplyPatch | 100000 | 2,487.850 μs | 1117.02 KB |

### Перший виклик у новому процесі

| Метод | Середнє | Виділено |
| -------------------- | ---------: | ----------: |
| FirstDeepComparison | 8.220 ms | 4.23 KB |
