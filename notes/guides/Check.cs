// Is the code in the guides still the code, and do the links between our pages go somewhere?
//   dotnet run notes/guides/Check.cs
// It can't tell if what a guide says is still true. Somebody has to read it for that.
using System.Text.RegularExpressions;

var root = Directory.GetCurrentDirectory();
while (!File.Exists(Path.Combine(root, "CLAUDE.md"))) root = Path.GetDirectoryName(root) ?? throw new Exception("Run this inside the repository.");

string[] pages = [Path.Combine(root, "README.md"), Path.Combine(root, "CLAUDE.md"), .. Directory.GetFiles(Path.Combine(root, "notes"), "*.md", SearchOption.AllDirectories)];
var wrong = new List<string>();
var (quotes, links) = (0, 0);

foreach (var page in pages)
{
    var text = Read(page);

    // A quote is a block of code under a link to its file: [`Program.cs`](../../SoftwareSolution/Catalog/Program.cs)
    foreach (Match quote in Regex.Matches(text, @"\[`[^`]+`\]\(([^)]+)\)\n\n```\w*\n(.*?)```", RegexOptions.Singleline))
    {
        quotes++;
        var file = Find(page, quote.Groups[1].Value);
        if (!File.Exists(file) || !Read(file).Contains(quote.Groups[2].Value))
            Wrong(page, text, quote.Index, $"this isn't in {quote.Groups[1].Value} any more:\n{quote.Groups[2].Value}");
    }

    foreach (Match link in Regex.Matches(text, @"\]\((?!\w+:)([^)#\s]*)(?:#([^)\s]+))?\)"))
    {
        links++;
        var (to, heading) = (link.Groups[1].Value, link.Groups[2].Value);
        var file = to == "" ? page : Find(page, to);
        if (!File.Exists(file) && !Directory.Exists(file)) Wrong(page, text, link.Index, $"there's no {to}");
        else if (heading != "" && file.EndsWith(".md") && !Headings(Read(file)).Contains(heading))
            Wrong(page, text, link.Index, $"there's no heading #{heading} in {Path.GetFileName(file)}");
    }
}

foreach (var problem in wrong) Console.WriteLine(problem);
Console.WriteLine($"{pages.Length} pages, {quotes} quotes, {links} links: {(wrong.Count == 0 ? "all good" : $"{wrong.Count} wrong")}.");
return wrong.Count == 0 ? 0 : 1;

string Read(string file) => File.ReadAllText(file).ReplaceLineEndings("\n");

string Find(string page, string link) => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(page)!, link));

void Wrong(string page, string text, int at, string what) =>
    wrong.Add($"{Path.GetRelativePath(root, page)}:{text[..at].Count(c => c == '\n') + 1}: {what}");

// The way GitHub makes them: small letters, no punctuation, and a dash for each space.
IEnumerable<string> Headings(string text) => Regex.Matches(text, "^#+ (.+)$", RegexOptions.Multiline)
    .Select(heading => Regex.Replace(heading.Groups[1].Value.Trim().ToLowerInvariant(), @"[^\w\- ]", "").Replace(' ', '-'));
