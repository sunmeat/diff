using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

var root = Path.GetFullPath(args.Length > 1 ? args[1] : ".");
var mode = args.Length > 0 ? args[0] : "";
var version = XDocument.Load(Path.Combine(root, "Directory.Build.targets")).Descendants("Version").Single().Value;
if (mode == "readme")
{
    CheckReadmes(root, version);
    await CompileReadmeExamples(root);
}
else if (mode == "package" && args.Length > 2)
{
    var artifacts = Path.GetFullPath(args[2]);
    CheckPackages(root, artifacts, version);
    await Smoke(artifacts, version);
}
else
{
    Console.Error.WriteLine("Run Diff.Verify readme <repository> or package <repository> <artifacts>.");
    return 2;
}
return 0;

static void CheckReadmes(string root, string version)
{
    const string repository = "https://github.com/sunmeat/diff";
    const string blob = repository + "/blob/main/";
    const string raw = "https://raw.githubusercontent.com/sunmeat/diff/main/";
    var files = new[] { "README.md", "README.uk.md" };
    var codeBlocks = new List<string[]>();
    var counts = new List<int>();
    foreach (var file in files)
    {
        var text = File.ReadAllText(Path.Combine(root, file)).Replace("\r\n", "\n", StringComparison.Ordinal);
        var fenced = Regex.Matches(text, @"(?ms)^```[^\n]*\n.*?^```[^\n]*$");
        codeBlocks.Add(fenced.Select(block => block.Value).ToArray());
        var markdown = Regex.Replace(text, @"(?ms)^```[^\n]*\n.*?^```[^\n]*$", "");
        Need(!Regex.IsMatch(markdown, "<(?:/?[A-Za-z][A-Za-z0-9-]*\\b|!|\\?)"), $"{file} contains raw HTML.");
        Need(Regex.IsMatch(markdown, @"\A!\[[^\]]+\]\(" + Regex.Escape(raw + "docs/diff.png") + @"\)\n\n# Sunmeat\.Diff\n"),
            $"{file} must start with its Markdown logo and title.");
        Need(text.Contains("**" + version + "**", StringComparison.Ordinal), $"{file} is missing the package version.");
        Need(fenced.Any(block => block.Value.Contains("dotnet add package Sunmeat.Diff --version " + version, StringComparison.Ordinal)),
            $"{file} is missing the versioned install example.");
        foreach (Match match in Regex.Matches(markdown, @"(!?)\[[^\]\n]*\]\(([^)\n]+)\)"))
        {
            var target = match.Groups[2].Value;
            Need(Uri.TryCreate(target, UriKind.Absolute, out var uri) && uri.Scheme == "https", $"{file} has a non-HTTPS link.");
            if (match.Groups[1].Length != 0)
                Need(uri!.Host is "raw.githubusercontent.com" or "img.shields.io" or "github.com", $"{file} has an unsupported image host.");
            var prefix = target.StartsWith(blob, StringComparison.Ordinal) ? blob :
                target.StartsWith(raw, StringComparison.Ordinal) ? raw : null;
            if (prefix is not null)
            {
                var relative = Uri.UnescapeDataString(target[prefix.Length..].Split('#', '?')[0]);
                Need(File.Exists(Path.Combine(root, relative)), $"{file} links to missing {relative}.");
            }
        }
        Need(markdown.Contains(blob + files.Single(other => other != file), StringComparison.Ordinal), $"{file} is missing its language switch.");
        Need(Regex.Matches(markdown, @"Support_development[^\n]*\]\(https://sunmeat\.dev/support\)").Count == 2,
            $"{file} must contain two support buttons linked to sunmeat.dev/support.");
        foreach (var fundingUrl in new[] { "https://www.patreon.com/sunmeat", "https://send.monobank.ua/2YRyvEGWAn" })
            Need(markdown.Contains("](" + fundingUrl + ")", StringComparison.Ordinal), $"{file} is missing {fundingUrl}.");
        counts.Add(Regex.Matches(markdown, "(?m)^## ").Count);
        Console.WriteLine($"{file}: links, logos, support badges, version and Markdown checks passed.");
    }
    Need(codeBlocks[0].SequenceEqual(codeBlocks[1]) && counts[0] == counts[1], "The README versions have different examples or sections.");
    Need(File.ReadAllLines(Path.Combine(root, "CHANGELOG.md")).Any(line => line.StartsWith("## " + version, StringComparison.Ordinal)),
        "CHANGELOG.md is missing the current version.");
    var metadata = XDocument.Load(Path.Combine(root, "Directory.Build.targets"));
    var project = XDocument.Load(Path.Combine(root, "src", "Sunmeat.Diff", "Sunmeat.Diff.csproj"));
    Need(project.Descendants("PackageId").Single().Value == "Sunmeat.Diff" &&
        metadata.Descendants("PackageIcon").Single().Value == "diff.png" &&
        metadata.Descendants("PackageReadmeFile").Single().Value == "README.md", "NuGet package metadata is incomplete.");
    Need(File.ReadAllLines(Path.Combine(root, ".github", "FUNDING.yml")).SequenceEqual(
        new[] { "patreon: sunmeat", "custom: https://send.monobank.ua/2YRyvEGWAn" }), "GitHub funding configuration differs from the two required entries.");
    Console.WriteLine("FUNDING.yml: Patreon and Monobank entries verified.");
}

static async Task CompileReadmeExamples(string root)
{
    var text = await File.ReadAllTextAsync(Path.Combine(root, "README.md"));
    var snippets = Regex.Matches(text.Replace("\r\n", "\n", StringComparison.Ordinal), @"(?ms)^```csharp\n(.*?)^```$");
    Need(snippets.Count > 0, "README.md has no C# examples.");
    var temporary = Directory.CreateTempSubdirectory("diff-readme-").FullName;
    try
    {
        var reference = System.Security.SecurityElement.Escape(Path.Combine(root, "src", "Sunmeat.Diff", "Sunmeat.Diff.csproj"));
        for (var index = 0; index < snippets.Count; index++)
        {
            var project = Directory.CreateDirectory(Path.Combine(temporary, $"Example{index + 1}")).FullName;
            await File.WriteAllTextAsync(Path.Combine(project, "Example.csproj"), $"""
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup>
                    <TargetFramework>net11.0</TargetFramework>
                    <OutputType>Exe</OutputType>
                    <Nullable>enable</Nullable>
                    <ImplicitUsings>enable</ImplicitUsings>
                    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
                  </PropertyGroup>
                  <ItemGroup><ProjectReference Include="{reference}" /></ItemGroup>
                </Project>
                """);
            await File.WriteAllTextAsync(Path.Combine(project, "Program.cs"), snippets[index].Groups[1].Value);
            await RunDotnet(project, false, "run", "--project", "Example.csproj", "-c", "Release");
        }
        Console.WriteLine($"Both READMEs: all {snippets.Count} shared C# examples compiled and ran.");
    }
    finally { Directory.Delete(temporary, recursive: true); }
}

static void CheckPackages(string root, string artifacts, string version)
{
    Need(version == "1.0.0", "Expected the initial release version 1.0.0.");
    var ids = Directory.GetFiles(Path.Combine(root, "src"), "*.csproj", SearchOption.AllDirectories)
        .Select(project => XDocument.Load(project).Descendants("PackageId").Single().Value).Order().ToArray();
    Need(Directory.GetFiles(artifacts, "*.nupkg").Length == ids.Length, "Unexpected number of NuGet packages.");
    Need(Directory.GetFiles(artifacts, "*.snupkg").Length == ids.Length, "Unexpected number of symbol packages.");
    foreach (var id in ids)
    {
        var package = Path.Combine(artifacts, $"{id}.{version}.nupkg");
        using var archive = ZipFile.OpenRead(package);
        foreach (var name in new[] { "README.md", "README.uk.md", "diff.png" })
        {
            using var entry = Required(archive, name).Open();
            using var actual = new MemoryStream();
            entry.CopyTo(actual);
            var expected = File.ReadAllBytes(name.EndsWith(".png", StringComparison.Ordinal)
                ? Path.Combine(root, "docs", name) : Path.Combine(root, name));
            Need(actual.ToArray().SequenceEqual(expected), $"{id} contains an incorrect {name}.");
            if (name.EndsWith(".png", StringComparison.Ordinal))
            {
                Need(expected.Length > 24 && expected[16..24].SequenceEqual(new byte[] { 0, 0, 0, 128, 0, 0, 0, 128 }),
                    "The package icon must be 128 × 128 pixels.");
            }
        }
        using var metadataStream = Required(archive, id + ".nuspec").Open();
        var nuget = XDocument.Load(metadataStream);
        XNamespace ns = nuget.Root!.Name.Namespace;
        var metadata = nuget.Root!.Element(ns + "metadata")!;
        foreach (var (key, value) in new[] { ("id", id), ("version", version), ("authors", "Олександр Загоруйко"),
                     ("license", "MIT"), ("icon", "diff.png"), ("readme", "README.md"),
                     ("projectUrl", "https://sunmeat.dev/"), ("copyright", "Copyright © 2026 Oleksandr Zahoruiko (sunmeat.dev)") })
            Need(metadata.Element(ns + key)?.Value == value, $"{id} has invalid {key} metadata.");
        var repository = metadata.Element(ns + "repository");
        Need(repository?.Attribute("url")?.Value == "https://github.com/sunmeat/diff", $"{id} is missing repository metadata.");
        var commit = repository?.Attribute("commit")?.Value ?? "";
        Need(Regex.IsMatch(commit, "^[0-9a-f]{40}$"), $"{id} is missing its Source Link commit.");

        var dependencyGroups = metadata.Element(ns + "dependencies")?.Elements(ns + "group")
            .ToDictionary(group => group.Attribute("targetFramework")!.Value) ?? [];
        using var symbols = ZipFile.OpenRead(Path.Combine(artifacts, $"{id}.{version}.snupkg"));
        foreach (var tfm in new[] { "net8.0", "net9.0", "net10.0", "net11.0" })
        {
            Required(archive, $"lib/{tfm}/{id}.dll");
            Required(archive, $"lib/{tfm}/{id}.xml");
            Need(!dependencyGroups.ContainsKey(tfm) || !dependencyGroups[tfm].HasElements,
                $"The core package has an external dependency on {tfm}.");
            CheckSourceLink(symbols, $"lib/{tfm}/{id}.pdb", commit);
        }
        Console.WriteLine($"{id} {version}: content, metadata and supported targets verified.");
    }
}

static void CheckSourceLink(ZipArchive symbols, string path, string commit)
{
    using var pdb = Required(symbols, path).Open();
    using var bytes = new MemoryStream();
    pdb.CopyTo(bytes);
    Need(Encoding.UTF8.GetString(bytes.ToArray()).Contains("raw.githubusercontent.com/sunmeat/diff/" + commit, StringComparison.Ordinal),
        $"{path} is missing Source Link.");
}

static async Task Smoke(string feed, string version)
{
    var directory = Directory.CreateTempSubdirectory("diff-package-").FullName;
    try
    {
        var escapedFeed = System.Security.SecurityElement.Escape(feed);
        await File.WriteAllTextAsync(Path.Combine(directory, "NuGet.Config"), $"""
            <configuration>
              <packageSources>
                <clear />
                <add key="local" value="{escapedFeed}" />
                <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
              </packageSources>
              <packageSourceMapping>
                <packageSource key="local"><package pattern="Sunmeat.Diff" /><package pattern="Sunmeat.Diff.*" /></packageSource>
                <packageSource key="nuget.org"><package pattern="*" /></packageSource>
              </packageSourceMapping>
            </configuration>
            """);
        await File.WriteAllTextAsync(Path.Combine(directory, "Smoke.csproj"), $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFrameworks>net8.0;net9.0;net10.0;net11.0</TargetFrameworks>
                <CheckEolTargetFramework>false</CheckEolTargetFramework>
                <OutputType>Exe</OutputType>
                <ImplicitUsings>enable</ImplicitUsings>
              </PropertyGroup>
              <ItemGroup>
                <PackageReference Include="Sunmeat.Diff" Version="[{version}]" />
              </ItemGroup>
            </Project>
            """);
        await File.WriteAllTextAsync(Path.Combine(directory, "Program.cs"), """
            using System.Reflection;
            using Sunmeat.Diff;
            if (typeof(Diff).Assembly.GetCustomAttribute<AssemblyCompanyAttribute>()?.Company != "sunmeat.dev")
                throw new InvalidOperationException("Invalid assembly company.");
            var diff = Diff.CompareJson("{\"value\":1}", "{\"value\":2}");
            if (diff.ChangeCount != 1 || !Diff.CompareText("same", "same").AreEqual ||
                !Diff.CompareJson("2", Diff.ApplyJsonPatch("1", Diff.CreateJsonPatch("1", "2"))).AreEqual)
                throw new InvalidOperationException("The installed Diff package failed its smoke test.");
            """);
        await Run(directory, "restore", "Smoke.csproj", "--configfile", "NuGet.Config");
        await Run(directory, "build", "Smoke.csproj", "-c", "Release", "--no-restore");
        foreach (var tfm in new[] { "net8.0", "net9.0", "net10.0", "net11.0" })
            await Run(directory, "run", "--project", "Smoke.csproj", "-c", "Release", "--no-build", "-f", tfm);

    }
    finally
    {
        Directory.Delete(directory, recursive: true);
    }
}

static Task Run(string directory, params string[] arguments) => RunDotnet(directory, true, arguments);

static async Task RunDotnet(string directory, bool isolateCache, params string[] arguments)
{
    var start = new ProcessStartInfo("dotnet") { WorkingDirectory = directory };
    if (isolateCache)
        start.Environment["NUGET_PACKAGES"] = Path.Combine(directory, "packages");
    foreach (var argument in arguments)
        start.ArgumentList.Add(argument);
    using var process = Process.Start(start)!;
    await process.WaitForExitAsync();
    Need(process.ExitCode == 0, $"dotnet {arguments[0]} failed during verification.");
}

static ZipArchiveEntry Required(ZipArchive archive, string path) =>
    archive.GetEntry(path) ?? throw new InvalidDataException($"Missing package entry {path}.");

static void Need(bool condition, string message)
{
    if (!condition)
        throw new InvalidDataException(message);
}
