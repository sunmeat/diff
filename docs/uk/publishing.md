# Збирання, встановлення й публікація в NuGet

[English](../publishing.md) · [README](../../README.uk.md)

З кореня репозиторію виконайте перевірки випуску.

```shell
dotnet restore
dotnet format --verify-no-changes --no-restore
dotnet build -c Release
dotnet test -c Release
dotnet pack -c Release -o artifacts
bash scripts/check-readme.sh
bash scripts/check-package.sh artifacts
```

У Windows запустіть `./scripts/check-readme.ps1` і `./scripts/check-package.ps1 artifacts`. Щоб зібрати лише основний пакет, виконайте таку команду.

```shell
dotnet pack src/Sunmeat.Diff/Sunmeat.Diff.csproj -c Release -o artifacts
```

Файли з’являться в `artifacts/Sunmeat.Diff.1.0.0.nupkg` та `artifacts/Sunmeat.Diff.1.0.0.snupkg`. Для локального встановлення в окремому проєкті виконайте `dotnet add package Sunmeat.Diff --version 1.0.0 --source /absolute/path/to/diff/artifacts`.

Після погодження налаштуйте політику довіреної публікації на NuGet.org для `sunmeat/diff`, `publish.yml` і середовища `nuget`. Для першого випуску дозвольте створення ідентифікатора пакета. У змінній `NUGET_USER` задайте ім’я користувача NuGet.org. Запустіть **Publish NuGet** з гілки `main` і введіть `Sunmeat.Diff`. Після індексації перевірте файли пакета й відображення README. [Довірена публікація](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing)
