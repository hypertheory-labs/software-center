// Is the code in the guides still the code, do the links between our pages go somewhere, are the NATS subjects in
// notes/services.md the ones the services use, and does every service have a test that it hears what it's told?
//   dotnet run guides/Check.cs
// It can't tell if what a page says is still true. Somebody has to read it for that.
using System.Text.RegularExpressions;

var root = Directory.GetCurrentDirectory();
while (!File.Exists(Path.Combine(root, "CLAUDE.md"))) root = Path.GetDirectoryName(root) ?? throw new Exception("Run this inside the repository.");

string[] pages = [Path.Combine(root, "README.md"), Path.Combine(root, "CLAUDE.md"), .. Directory.GetFiles(Path.Combine(root, "notes"), "*.md", SearchOption.AllDirectories), .. Directory.GetFiles(Path.Combine(root, "guides"), "*.md")];
var wrong = new List<string>();
var (quotes, links) = (0, 0);

foreach (var page in pages)
{
    var text = Read(page);

    // A quote is a block of code under a link to its file: [`Program.cs`](../SoftwareSolution/Catalog/Program.cs)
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

var subjects = CheckSubjects(Path.Combine(root, "notes", "services.md"));

foreach (var problem in wrong) Console.WriteLine(problem);
Console.WriteLine($"{pages.Length} pages, {quotes} quotes, {links} links, {subjects} subjects: {(wrong.Count == 0 ? "all good" : $"{wrong.Count} wrong")}.");
return wrong.Count == 0 ? 0 : 1;

// The table "Every subject" has to say what each Program.cs says: who sends it, who listens, and which stream it's on.
// And whoever listens needs a test that puts one on NATS, or nothing would notice if they couldn't hear it.
int CheckSubjects(string page)
{
    var sends = new List<(string Service, string Subject, string Stream)>();
    var hears = new List<(string Service, string Subject, string Stream)>();
    var tested = new List<(string Service, string Subject)>();
    foreach (var program in Directory.GetDirectories(Path.Combine(root, "SoftwareSolution")).Select(d => Path.Combine(d, "Program.cs")).Where(File.Exists))
    {
        var (code, name) = (Read(program), Path.GetFileName(Path.GetDirectoryName(program)!));
        var service = name == "Bff.Yarp" ? "BFF" : name;
        var found = Regex.Matches(code, @"(Listen|Publish)?\w*ToNatsSubject(?:<\w+>)?\((?:\w+ => )?\$?""(.+?)""\)\s*\.UseJetStream\(""([^""]+)""");
        foreach (Match use in found)
            (use.Groups[1].Value == "Listen" ? hears : sends).Add((service, AnyId(use.Groups[2].Value), use.Groups[3].Value));

        // app.Put("catalog.cmd.close", ...)
        var tests = Path.Combine(root, "SoftwareSolution", $"{name}.Tests");
        foreach (var test in Directory.Exists(tests) ? Directory.GetFiles(tests, "*.cs") : [])
            tested.AddRange(Regex.Matches(Read(test), @"\bPut\((?:NatsUrl, )?\$?""([^""]+)""").Select(put => (service, AnyId(put.Groups[1].Value))));

        if (found.Count != Regex.Count(code, "ToNatsSubject")) wrong.Add($"{service}'s Program.cs sets up a subject in a way this can't read.");
    }

    var text = Read(page);
    var rows = new List<string>();
    foreach (Match row in Regex.Matches(text, @"^\| (`.+`) \| `([^`]+)` \| ([^|]+) \| ([^|]+) \|$", RegexOptions.Multiline))
    {
        // `vendors.cmd.create` / `.remove` is two subjects that only differ at the end.
        var names = Regex.Matches(row.Groups[1].Value, "`([^`]+)`").Select(m => m.Groups[1].Value).ToArray();
        foreach (var subject in names.Select(n => AnyId(n[0] == '.' ? names[0][..names[0].LastIndexOf('.')] + n : n)))
        {
            rows.Add(subject);
            Same("From", row.Groups[3].Value, sends);
            Same("To", row.Groups[4].Value, hears);
            foreach (var service in hears.Where(h => h.Stream == row.Groups[2].Value && Matches(h.Subject, subject)).Select(h => h.Service).Distinct())
                if (!tested.Any(t => t.Service == service && Matches(t.Subject, subject)))
                    Wrong(page, text, row.Index, $"{service} listens for {subject}, and none of its tests puts one on NATS");

            void Same(string column, string said, List<(string Service, string Subject, string Stream)> code)
            {
                var really = string.Join(", ", code.Where(c => c.Stream == row.Groups[2].Value && Matches(c.Subject, subject)).Select(c => c.Service).Distinct().Order());
                // A name in small letters, like "the help desk", is somebody outside, and no Program.cs of ours can say.
                var ours = string.Join(", ", said.Split(',').Select(n => n.Trim()).Where(n => !char.IsLower(n[0])));
                if (ours != really) Wrong(page, text, row.Index, $"{subject} on {row.Groups[2].Value}: \"{column}\" says {(ours == "" ? "nobody of ours" : ours)}, and the code says {(really == "" ? "nobody" : really)}");
            }
        }
    }

    foreach (var (service, subject, _) in sends.Concat(hears).Where(c => !rows.Any(r => Matches(c.Subject, r))))
        Wrong(page, text, text.IndexOf("## Every subject"), $"{service} uses {subject}, and it isn't in the table");

    // And the ones in the diagrams and the words.
    var first = string.Join('|', sends.Select(s => s.Subject.Split('.')[0]).Distinct());
    foreach (Match used in Regex.Matches(text, $@"(?<![\w./-])(?:{first})(?:\.(?:[\w-]+|\{{\w+\}}))+"))
        if (!sends.Any(s => Matches(s.Subject, AnyId(used.Value)))) Wrong(page, text, used.Index, $"nobody sends {used.Value}");

    return rows.Count;
}

// {vendorId} in the page, and {v.Id} in the code, are both "any one word". So is a word the code works out, such as an item's status.
string AnyId(string subject) => Regex.Replace(subject, @"\{[^{}]*\}", "*");

bool Matches(string pattern, string subject)
{
    var (p, s) = (pattern.Split('.'), subject.Split('.'));
    return p[^1] == ">"
        ? s.Length >= p.Length && p[..^1].Zip(s).All(Word)
        : s.Length == p.Length && p.Zip(s).All(Word);

    static bool Word((string A, string B) w) => w.A == w.B || w.A == "*" || w.B == "*";
}

string Read(string file) => File.ReadAllText(file).ReplaceLineEndings("\n");

string Find(string page, string link) => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(page)!, link));

void Wrong(string page, string text, int at, string what) =>
    wrong.Add($"{Path.GetRelativePath(root, page)}:{text[..at].Count(c => c == '\n') + 1}: {what}");

// The way GitHub makes them: small letters, no punctuation, and a dash for each space.
IEnumerable<string> Headings(string text) => Regex.Matches(text, "^#+ (.+)$", RegexOptions.Multiline)
    .Select(heading => Regex.Replace(heading.Groups[1].Value.Trim().ToLowerInvariant(), @"[^\w\- ]", "").Replace(' ', '-'));
