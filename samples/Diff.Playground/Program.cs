using System.Globalization;
using Sunmeat.Diff;

var options = new DiffOptions { Culture = CultureInfo.GetCultureInfo(args.Contains("--uk") ? "uk-UA" : "en-US") };
if (args is ["--report-dir", var destination, ..])
{
    Directory.CreateDirectory(destination);
    CompareProfiles().SaveHtml(Path.Combine(destination, "objects.html"));
    Diff.CompareText("Welcome to Kyiv. The draft is ready.", "Welcome to Lviv. The report is ready.", TextDiffMode.Word)
        .Summary.SaveHtml(Path.Combine(destination, "text.html"));
    Diff.CompareJson("""{"items":[1,2],"published":false,"author":"Olena"}""",
        """{"items":[1,3,4],"published":true,"title":"Field notes"}""", options)
        .SaveHtml(Path.Combine(destination, "json.html"));
    var sandbox = Directory.CreateTempSubdirectory("diff-playground-");
    try
    {
        var oldTree = Directory.CreateDirectory(Path.Combine(sandbox.FullName, "before")).FullName;
        var newTree = Directory.CreateDirectory(Path.Combine(sandbox.FullName, "after")).FullName;
        await File.WriteAllTextAsync(Path.Combine(oldTree, "notes.md"), "Existing notes");
        await File.WriteAllTextAsync(Path.Combine(newTree, "field-notes.md"), "Existing notes");
        await File.WriteAllTextAsync(Path.Combine(oldTree, "archive.txt"), "Archived");
        await File.WriteAllTextAsync(Path.Combine(newTree, "summary.txt"), "Summary");
        var comparison = await Diff.CompareDirectoriesAsync(oldTree, newTree,
            new DirectoryDiffOptions { Comparison = options, DetectRenames = true });
        comparison.SaveHtml(Path.Combine(destination, "directory.html"));
    }
    finally { sandbox.Delete(recursive: true); }
    return;
}

Console.WriteLine("Sunmeat.Diff Playground");
Console.WriteLine("Every change tells a story.");
while (true)
{
    Console.WriteLine("""
        1. Example object comparison
        2. Compare text
        3. Compare JSON
        4. Compare XML
        5. Compare files
        6. Compare directories
        7. Compare hexadecimal bytes
        8. Generate, apply and reverse a JSON patch
        9. Generate an HTML report for your JSON data
        0. Exit
        """);

    var action = Read("Select");
    if (action is null or "0")
        break;
    try
    {
        switch (action)
        {
            case "1": Console.WriteLine(CompareProfiles()); break;
            case "2": Console.WriteLine(Diff.CompareText(Require("Old text"), Require("New text")).ToUnifiedDiff()); break;
            case "3": Console.WriteLine(Diff.CompareJson(Require("Old JSON"), Require("New JSON"), options)); break;
            case "4": Console.WriteLine(Diff.CompareXml(Require("Old XML"), Require("New XML"), new XmlDiffOptions { Comparison = options })); break;
            case "5":
                Console.WriteLine(await Diff.CompareFilesAsync(Require("Old file path"), Require("New file path"),
                new FileDiffOptions { Comparison = options })); break;
            case "6":
                Console.WriteLine(await Diff.CompareDirectoriesAsync(Require("Old directory"), Require("New directory"),
                new DirectoryDiffOptions { Comparison = options, DetectRenames = true })); break;
            case "7": Console.WriteLine(Diff.CompareBinary(Convert.FromHexString(Require("Old hex")), Convert.FromHexString(Require("New hex")), options)); break;
            case "8":
                var source = Require("Old JSON");
                var target = Require("New JSON");
                var patch = Diff.CreateJsonPatch(source, target);
                var applied = Diff.ApplyJsonPatch(source, patch);
                Console.WriteLine("Patch: " + patch);
                Console.WriteLine("Applied: " + applied);
                Console.WriteLine("Restored: " + Diff.ApplyJsonPatch(applied, Diff.ReverseJsonPatch(source, patch)));
                break;
            case "9":
                var result = Diff.CompareJson(Require("Old JSON"), Require("New JSON"), options);
                await result.SaveAsync(Require("Report path"), DiffReportFormat.Html);
                Console.WriteLine("Report saved.");
                break;
            default: Console.WriteLine("Choose an option from the menu."); break;
        }
    }
    catch (Exception error) when (error is FormatException or IOException or ArgumentException or UnauthorizedAccessException or DiffPatchConflictException)
    {
        Console.WriteLine("The operation failed. Confirm the input format, settings and file permissions.");
    }
}

DiffResult CompareProfiles() => Diff.Compare(
    new Profile("Olena", new Address("Kyiv", "01001"), ["C#", "SQL"], true),
    new Profile("Olena", new Address("Lviv", "79000"), ["C#", "SQL", "F#"], false),
    options);

static string? Read(string label)
{
    Console.Write(label + ": ");
    return Console.ReadLine();
}

static string Require(string label) => Read(label) ?? throw new FormatException("No input is available.");

file sealed record Address(string City, string PostalCode);
file sealed record Profile(string Name, Address Home, string[] Skills, bool Active);
