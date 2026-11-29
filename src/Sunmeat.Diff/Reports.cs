using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Sunmeat.Diff;

/// <summary>Formats available for universal comparison reports.</summary>
public enum DiffReportFormat
{
    /// <summary>Readable text with control characters removed.</summary>
    Text,
    /// <summary>Machine-readable structured diagnostics.</summary>
    Json,
    /// <summary>Markdown table with escaped values.</summary>
    Markdown,
    /// <summary>A standalone localized HTML report.</summary>
    Html,
    /// <summary>A spreadsheet-safe CSV table.</summary>
    Csv
}

public sealed partial class DiffResult
{
    private ReportLabels Labels => Culture.TwoLetterISOLanguageName == "uk" ? ReportLabels.Ukrainian : ReportLabels.English;

    /// <summary>Renders changes as readable text, sanitizing terminal controls.</summary>
    public string ToText()
    {
        var labels = Labels;
        var output = new StringBuilder().AppendLine(Heading(labels)).AppendLine(Statistics(labels));
        foreach (var item in Changes)
            output.Append('[').Append(labels.Kind(item.Kind)).Append("] ").Append(SafeLine(DisplayPath(item)))
                .Append("  ").Append(SafeLine(DisplayValue(item.OldValue, labels))).Append(" → ")
                .AppendLine(SafeLine(DisplayValue(item.NewValue, labels)));
        return output.ToString().TrimEnd('\r', '\n');
    }

    /// <summary>Produces a JSON report with typed path segments and bounded display values.</summary>
    public string ToJson() => JsonSerializer.Serialize(new
    {
        schemaVersion = 1,
        areEqual = AreEqual,
        isIncomplete = IsIncomplete,
        limit = Limit.ToString(),
        changeCount = ChangeCount,
        changes = Changes.Select(change => new
        {
            kind = change.Kind.ToString(),
            path = PathJson(change.Path),
            oldPath = PathJson(change.OldPath),
            newPath = PathJson(change.NewPath),
            oldValue = ValueJson(change.OldValue),
            newValue = ValueJson(change.NewValue),
            byteCount = change.ByteCount
        })
    });

    /// <summary>Formats a standalone Markdown table.</summary>
    public string ToMarkdown()
    {
        var labels = Labels;
        var output = new StringBuilder("# ").AppendLine(Heading(labels)).AppendLine().AppendLine(Statistics(labels)).AppendLine()
            .Append("| ").Append(labels.Path).Append(" | ").Append(labels.KindLabel).Append(" | ")
            .Append(labels.Before).Append(" | ").Append(labels.After).AppendLine(" |")
            .AppendLine("| --- | --- | --- | --- |");
        foreach (var item in Changes)
            output.Append("| ").Append(Markdown(DisplayPath(item))).Append(" | ").Append(labels.Kind(item.Kind)).Append(" | ")
                .Append(Markdown(DisplayValue(item.OldValue, labels))).Append(" | ")
                .Append(Markdown(DisplayValue(item.NewValue, labels))).AppendLine(" |");
        return output.ToString();
    }

    /// <summary>Writes a CSV table using invariant column names and protection against formula interpretation.</summary>
    public string ToCsv()
    {
        var labels = ReportLabels.English;
        var output = new StringBuilder("path,kind,before,after\r\n");
        foreach (var item in Changes)
            output.Append(Csv(DisplayPath(item))).Append(',').Append(Csv(item.Kind.ToString())).Append(',')
                .Append(Csv(DisplayValue(item.OldValue, labels))).Append(',').Append(Csv(DisplayValue(item.NewValue, labels))).Append("\r\n");
        return output.ToString();
    }

    /// <summary>Renders an offline report with responsive before/after cards, filtering and theme selection.</summary>
    public string ToHtml()
    {
        var labels = Labels;
        var output = new StringBuilder("<!doctype html><html lang=\"").Append(labels.Language)
            .Append("\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">")
            .Append("<meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; style-src 'unsafe-inline'; script-src 'sha256-")
            .Append(HtmlScriptHash).Append("'; base-uri 'none'; form-action 'none'\">")
            .Append("<title>Sunmeat.Diff · ").Append(H(Heading(labels))).Append("</title><style>").Append(HtmlStyle)
            .Append("</style></head><body><main><header><span class=\"brand\">Sunmeat.Diff</span><h1>")
            .Append(H(Heading(labels))).Append("</h1><p>").Append(H(Statistics(labels))).Append("</p></header>");

        if (!Changes.IsEmpty)
        {
            output.Append("<div class=\"toolbar\"><label>").Append(H(labels.Search)).Append("<input id=\"search\" type=\"search\"></label>")
                .Append("<label>").Append(H(labels.KindLabel)).Append("<select id=\"filter\"><option value=\"\">").Append(H(labels.All)).Append("</option>");
            foreach (var kind in Changes.Select(item => item.Kind).Distinct().Order())
                output.Append("<option value=\"").Append(kind.ToString()).Append("\">").Append(H(labels.Kind(kind))).Append("</option>");
            output.Append("</select></label><label>").Append(H(labels.Layout)).Append("<select id=\"layout\">")
                .Append("<option value=\"side\">").Append(H(labels.SideBySide)).Append("</option><option value=\"unified\">")
                .Append(H(labels.Inline)).Append("</option><option value=\"tree\">").Append(H(labels.Tree))
                .Append("</option><option value=\"summary\">").Append(H(labels.SummaryView)).Append("</option></select></label><label>")
                .Append(H(labels.Theme))
                .Append("<select id=\"theme\"><option value=\"system\">").Append(H(labels.System))
                .Append("</option><option value=\"light\">").Append(H(labels.Light))
                .Append("</option><option value=\"dark\">").Append(H(labels.Dark)).Append("</option></select></label></div>")
                .Append("<nav class=\"actions\"><button type=\"button\" id=\"previous\">").Append(H(labels.Previous))
                .Append("</button><button type=\"button\" id=\"next\">").Append(H(labels.Next))
                .Append("</button><button type=\"button\" id=\"export\">").Append(H(labels.Export))
                .Append("</button><output id=\"feedback\" aria-live=\"polite\" data-success=\"").Append(H(labels.Copied))
                .Append("\" data-failed=\"").Append(H(labels.ClipboardUnavailable)).Append("\"></output></nav>");

            output.Append("<section id=\"changes\" data-layout=\"side\">");
            foreach (var item in Changes)
            {
                var parents = item.Path.Segments.Take(Math.Max(0, item.Path.Segments.Length - 1))
                    .Select(segment => DiffPath.Root.Append(segment.Kind, segment.Value, segment.KeyType).ToString());
                output.Append("<article tabindex=\"-1\" data-kind=\"").Append(item.Kind.ToString()).Append("\" data-parents=\"")
                    .Append(H(JsonSerializer.Serialize(parents))).Append("\"><div class=\"card-header\"><code>")
                    .Append(H(DisplayPath(item))).Append("</code><span>").Append(H(labels.Kind(item.Kind))).Append("</span></div><div class=\"values\">");
                WriteValue(labels.Before, item.OldValue, "old");
                WriteValue(labels.After, item.NewValue, "new");
                output.Append("</div></article>");
            }
            output.Append("</section><p id=\"no-match\" hidden>").Append(H(labels.NoMatch)).Append("</p>");
        }

        return output.Append("</main><script>").Append(HtmlScript).Append("</script></body></html>").ToString();

        void WriteValue(string title, DiffValue value, string css) => output.Append("<div class=\"").Append(css)
            .Append("\"><div class=\"value-header\"><span>").Append(H(title))
            .Append("</span><button type=\"button\" data-copy aria-label=\"").Append(H(labels.Copy + " " + title)).Append("\">")
            .Append(H(labels.Copy)).Append("</button></div><pre>").Append(H(DisplayValue(value, labels))).Append("</pre></div>");
    }

    /// <summary>Saves the requested report or infers the format from the file extension.</summary>
    public void Save(string path, DiffReportFormat? format = null) => File.WriteAllText(path, Render(path, format), new UTF8Encoding(false));

    /// <summary>Saves an HTML report.</summary>
    public void SaveHtml(string path) => Save(path, DiffReportFormat.Html);

    /// <summary>Saves the report asynchronously. Cancellation is checked before rendering and during writing.</summary>
    public Task SaveAsync(string path, DiffReportFormat? format = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return File.WriteAllTextAsync(path, Render(path, format), new UTF8Encoding(false), cancellationToken);
    }

    private string Render(string path, DiffReportFormat? format)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        format ??= Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".txt" => DiffReportFormat.Text,
            ".json" => DiffReportFormat.Json,
            ".md" => DiffReportFormat.Markdown,
            ".html" or ".htm" => DiffReportFormat.Html,
            ".csv" => DiffReportFormat.Csv,
            _ => throw new ArgumentException("Select a supported report extension or an explicit report format.")
        };
        return format switch
        {
            DiffReportFormat.Text => ToText(),
            DiffReportFormat.Json => ToJson(),
            DiffReportFormat.Markdown => ToMarkdown(),
            DiffReportFormat.Html => ToHtml(),
            DiffReportFormat.Csv => ToCsv(),
            _ => throw new ArgumentOutOfRangeException(nameof(format))
        };
    }

    private string Heading(ReportLabels labels) => IsIncomplete ? labels.Incomplete : AreEqual ? labels.Equal : labels.Changed;

    private string Statistics(ReportLabels labels) => string.Join(" · ",
        new[] { (labels.Total, ChangeCount), (labels.Kind(DiffChangeKind.Added), AddedCount),
            (labels.Kind(DiffChangeKind.Removed), RemovedCount), (labels.Kind(DiffChangeKind.Modified), ModifiedCount),
            (labels.Kind(DiffChangeKind.Moved), MovedCount), (labels.Kind(DiffChangeKind.Renamed), RenamedCount) }
            .Select(pair => pair.Item1 + " " + pair.Item2.ToString(Culture))) +
        (IsIncomplete ? " · " + labels.Explain(Limit) : "");

    private static object? PathJson(DiffPath? path) => path?.Segments.Select(item => new { kind = item.Kind.ToString(), value = item.Value, keyType = item.KeyType });

    private static object ValueJson(DiffValue value) => new { present = value.IsPresent, isNull = value.IsNull, redacted = value.IsRedacted, text = value.Text };

    private static string DisplayPath(DiffChange item) => item.ByteCount is { } count
        ? item.Path + " +" + count.ToString(CultureInfo.InvariantCulture)
        : item.OldPath is not null && item.NewPath is not null ? item.OldPath + " → " + item.NewPath : item.Path.ToString();

    private static string DisplayValue(DiffValue value, ReportLabels labels) =>
        !value.IsPresent ? labels.Missing : value.IsRedacted ? labels.Redacted : value.IsNull ? "null" : value.Text ?? "";

    private static string H(string value) => HtmlEncoder.Default.Encode(value);
    private static string Markdown(string value) => string.Concat(SafeLine(value).Select(character =>
        character is (>= '!' and <= '/') or (>= ':' and <= '@') or (>= '[' and <= '`') or (>= '{' and <= '~')
            ? "\\" + character : character.ToString()));

    private static string Csv(string value)
    {
        var clean = SafeLine(value);
        if (clean.TrimStart() is { Length: > 0 } trimmed && trimmed[0] is '=' or '+' or '-' or '@')
            clean = "'" + clean;
        return "\"" + clean.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }

    private const string HtmlScript = """
        (() => {
          const list = document.getElementById('changes');
          if (!list) return;
          const search = document.getElementById('search');
          const filter = document.getElementById('filter');
          const rows = [...list.querySelectorAll('article')];
          const layout = document.getElementById('layout');
          const noMatch = document.getElementById('no-match');
          let current = null;
          function update() {
            const query = search.value.trim().toLocaleLowerCase();
            let visible = 0;
            for (const row of rows) {
              row.hidden = (filter.value !== '' && row.dataset.kind !== filter.value) ||
                !row.textContent.toLocaleLowerCase().includes(query);
              if (!row.hidden) visible++;
            }
            noMatch.hidden = visible !== 0 || layout.value === 'summary';
            current = null;
            if (query || filter.value)
              for (const section of list.querySelectorAll('details'))
                section.open = true;
          }
          function arrange() {
            const fragment = document.createDocumentFragment();
            const root = { element: fragment, branches: new Map() };
            list.dataset.layout = layout.value;
            list.hidden = layout.value === 'summary';
            for (const row of rows) {
              let parent = root;
              if (layout.value === 'tree') {
                for (const title of JSON.parse(row.dataset.parents)) {
                  if (!parent.branches.has(title)) {
                    const section = document.createElement('details');
                    const label = document.createElement('summary');
                    label.textContent = title;
                    section.append(label);
                    section.open = true;
                    parent.element.append(section);
                    parent.branches.set(title, { element: section, branches: new Map() });
                  }
                  parent = parent.branches.get(title);
                }
              }
              parent.element.append(row);
            }
            list.replaceChildren(fragment);
            update();
          }
          function navigate(direction) {
            if (list.hidden) return;
            const visible = rows.filter(row => !row.hidden);
            if (visible.length === 0) return;
            const index = current ? visible.indexOf(current) + direction : direction < 0 ? visible.length - 1 : 0;
            current = visible[(index + visible.length) % visible.length];
            for (let parent = current.parentElement; parent && parent !== list; parent = parent.parentElement)
              if (parent.tagName === 'DETAILS') parent.open = true;
            current.focus({ preventScroll: true });
            current.scrollIntoView({ block: 'center' });
          }
          function cell(text) {
            const clean = text.replace(/[\x00-\x1f\x7f]/g, ' ');
            const value = /^[=+@-]/.test(clean.trimStart()) ? "'" + clean : clean;
            return '"' + value.replaceAll('"', '""') + '"';
          }
          function exportVisible() {
            const items = [['path', 'kind', 'before', 'after']];
            for (const row of rows.filter(row => !row.hidden))
              items.push([row.querySelector('code').textContent, row.dataset.kind,
                row.querySelector('.old pre').textContent, row.querySelector('.new pre').textContent]);
            const csv = items.map(item => item.map(cell).join(',')).join('\r\n') + '\r\n';
            const url = URL.createObjectURL(new Blob([csv], { type: 'text/csv;charset=utf-8' }));
            const link = document.createElement('a');
            link.href = url;
            link.download = 'diff-filtered.csv';
            link.click();
            setTimeout(() => URL.revokeObjectURL(url), 1000);
          }
          search.addEventListener('input', update);
          filter.addEventListener('change', update);
          layout.addEventListener('change', arrange);
          document.getElementById('previous').addEventListener('click', () => navigate(-1));
          document.getElementById('next').addEventListener('click', () => navigate(1));
          document.getElementById('export').addEventListener('click', exportVisible);
          list.addEventListener('click', async event => {
            const button = event.target.closest('button[data-copy]');
            if (!button) return;
            const feedback = document.getElementById('feedback');
            try {
              await navigator.clipboard.writeText(button.closest('.values > div').querySelector('pre').textContent);
              feedback.textContent = feedback.dataset.success;
            } catch {
              feedback.textContent = feedback.dataset.failed;
            }
          });
          document.getElementById('theme').addEventListener('change', event => document.documentElement.dataset.theme = event.target.value);
        })();
        """;

    private static readonly string HtmlScriptHash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(HtmlScript)));

    private const string HtmlStyle = """
        :root{color-scheme:light;--page:#f3f6fb;--card:#fff;--ink:#15233a;--muted:#536684;--line:#d6e0ee;--focus:#1455a2;
          --old:#fff0ed;--new:#e8f8f0;--old-ink:#822b31;--new-ink:#185638;--hero:#142847;--hero-text:#f5f8fc}
        :root[data-theme=dark]{color-scheme:dark;--page:#101929;--card:#18243a;--ink:#ecf3fc;--muted:#b4c6df;--line:#38506d;
          --focus:#8fc0ff;--old:#402637;--new:#173b39;--old-ink:#ffd1d7;--new-ink:#a2f0cd;--hero:#0a213e;--hero-text:#e9f4ff}
        @media(prefers-color-scheme:dark){
          :root:not([data-theme=light]){color-scheme:dark;--page:#101929;--card:#18243a;--ink:#ecf3fc;--muted:#b4c6df;--line:#38506d;
            --focus:#8fc0ff;--old:#402637;--new:#173b39;--old-ink:#ffd1d7;--new-ink:#a2f0cd;--hero:#0a213e;--hero-text:#e9f4ff}}
        *{box-sizing:border-box}body{margin:0;background:var(--page);color:var(--ink);font:16px/1.5 system-ui,sans-serif}
        main{width:min(100% - 2rem,70rem);margin:2rem auto}header{padding:2.5rem;background:var(--hero);color:var(--hero-text);border-radius:1.15rem}
        .brand{display:block;font-size:.88rem;letter-spacing:.08em;font-weight:700}h1{margin:.55rem 0;font-size:clamp(1.75rem,5vw,3rem);line-height:1.15}
        header p{margin:.5rem 0 0;opacity:.9}.toolbar{display:flex;align-items:end;gap:.75rem;flex-wrap:wrap;padding:1.15rem 0}
        label{display:grid;gap:.25rem;color:var(--muted);font-size:.82rem;font-weight:650}label:first-child{flex:1;min-width:11rem}
        input,select,button{min-height:2.5rem;border:1px solid var(--line);border-radius:.55rem;background:var(--card);color:var(--ink);padding:.25rem .6rem;font:inherit}
        :focus-visible{outline:2px solid var(--focus);outline-offset:2px}article{background:var(--card);border:1px solid var(--line);border-radius:.75rem;margin-bottom:.75rem;overflow:hidden}
        button{cursor:pointer}.actions{display:flex;gap:.45rem;align-items:center;flex-wrap:wrap;margin:0 0 1rem}
        details{padding:.55rem .7rem;border:1px solid var(--line);border-radius:.65rem;margin-bottom:.75rem}
        summary{cursor:pointer;padding:.25rem .2rem;font-weight:650}details>article,details>details{margin:.5rem 0 .15rem}
        .value-header{display:flex;gap:.4rem;justify-content:space-between;align-items:center}
        .value-header button{min-height:1.65rem;font-size:.72rem;font-weight:600;padding:.15rem .45rem}
        [hidden]{display:none!important}
        .card-header{display:flex;gap:.8rem;justify-content:space-between;padding:.7rem .9rem;align-items:center}
        .card-header code{min-width:0;overflow-wrap:anywhere;font-weight:700}.card-header span{font-size:.78rem;color:var(--muted);white-space:nowrap}
        .values{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:1px;background:var(--line)}
        [data-layout=unified] .values{grid-template-columns:1fr}.values>div{padding:.65rem .9rem;min-width:0}
        .old{background:var(--old);color:var(--old-ink)}.new{background:var(--new);color:var(--new-ink)}
        .values span{font-size:.72rem;font-weight:700}.values pre{white-space:pre-wrap;overflow-wrap:anywhere;margin:.2rem 0 0;font-size:.92rem}
        @media(max-width:37rem){main{width:calc(100% - 1rem);margin:.5rem auto}header{padding:1.35rem}.values{grid-template-columns:1fr}}
        """;
}

internal sealed record ReportLabels(string Language, string Equal, string Changed, string Incomplete, string Total, string Missing,
    string Redacted, string Path, string KindLabel, string Before, string After, string Search, string All, string Layout,
    string SideBySide, string Inline, string Theme, string System, string Light, string Dark, string NoMatch,
    string Tree, string SummaryView, string Previous, string Next, string Export, string Copy, string Copied, string ClipboardUnavailable,
    string[] Kinds, string[] Limits)
{
    public string Kind(DiffChangeKind kind) => Kinds[(int)kind];
    public string Explain(DiffLimit limit) => Limits[(int)limit];

    public static ReportLabels English { get; } = new(
        "en", "No changes", "Comparison complete", "Comparison incomplete", "Total", "Absent", "Redacted",
        "Path", "Change type", "Before", "After", "Search paths and values", "All changes", "Layout", "Side by side", "Inline",
        "Theme", "System", "Light", "Dark", "No changes match the current filters.",
        "Tree", "Summary", "Previous change", "Next change", "Export visible CSV", "Copy", "Copied.", "Clipboard unavailable. Select the text to copy.",
        ["Added", "Removed", "Modified", "Moved", "Renamed", "Type changed", "Reference changed", "Metadata changed"],
        ["", "Depth limit", "Collection limit", "Work limit", "Change limit", "Stopped at the first difference", "Input size limit", "Report size limit"]);

    public static ReportLabels Ukrainian { get; } = new(
        "uk", "Змін немає", "Порівняння завершено", "Порівняння неповне", "Усього", "Відсутнє", "Приховано",
        "Шлях", "Тип зміни", "До", "Після", "Пошук за шляхами й значеннями", "Усі зміни", "Розташування", "Поруч", "Послідовно",
        "Тема", "Системна", "Світла", "Темна", "За поточними фільтрами змін не знайдено.",
        "Дерево", "Підсумок", "Попередня зміна", "Наступна зміна", "Експорт видимих змін у CSV", "Копіювати", "Скопійовано.",
        "Буфер обміну недоступний. Виділіть текст, щоб скопіювати його.",
        ["Додано", "Видалено", "Змінено", "Переміщено", "Перейменовано", "Змінено тип", "Змінено посилання", "Змінено метадані"],
        ["", "Межа глибини", "Межа розміру колекції", "Межа роботи", "Межа кількості змін", "Зупинено на першій відмінності", "Межа розміру вхідних даних", "Межа розміру звіту"]);
}
