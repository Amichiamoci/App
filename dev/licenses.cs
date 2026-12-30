using System.Net;
using System.Text.Json;
using System.Xml.Linq;

static JsonElement Read(string file) => JsonElement.Parse(File.ReadAllText(file));
static string Encode(string value) => WebUtility.HtmlEncode(value).Replace("@", "&#64;");

var packages = new List<(string Source, string Name, string Version, string License)>();
var npm = Read("package-lock.json").GetProperty("packages");
var tools = npm.GetProperty("").GetProperty("devDependencies");
foreach (var entry in npm.EnumerateObject())
{
    var package = entry.Value;
    var name = entry.Name.Split("node_modules/")[^1];
    var isTool = package.TryGetProperty("dev", out var dev) && dev.GetBoolean();
    if (name == "" || isTool && !tools.TryGetProperty(name, out _))
        continue;
    // This package ships an MIT LICENSE file but does not declare it in its metadata.
    var license = name == "@tabler/icons-webfont" ? "MIT" : package.GetProperty("license").ToString();
    packages.Add((isTool ? "Strumenti di sviluppo" : "Librerie dell’interfaccia", name, package.GetProperty("version").ToString(),
        license == "https://aka.ms/jqueryunobtrusivelicense" ? "MIT" : license));
}
var assets = Read("obj/project.assets.json");
var cache = assets.GetProperty("packageFolders").EnumerateObject().First().Name;
foreach (var library in assets.GetProperty("libraries").EnumerateObject())
{
    var id = library.Name.Split('/');
    var directory = Path.Combine(cache, library.Value.GetProperty("path").ToString());
    var spec = XDocument.Load(Directory.GetFiles(directory, "*.nuspec").Single());
    string? Field(string key) => spec.Descendants().FirstOrDefault(e => e.Name.LocalName == key)?.Value;
    var license = Field("license") ?? Field("licenseUrl") ?? "Licenza non indicata";
    // Some packages name a license file, whose first line is the title of the license.
    if (File.Exists(Path.Combine(directory, license)))
        license = File.ReadLines(Path.Combine(directory, license)).First().Trim();
    packages.Add(("Librerie del server", id[0], id[1], license));
}
using var output = File.AppendText("Views/Home/Credits.cshtml");
output.WriteLine("<div class=\"tone-cycle\">");
foreach (var group in packages.Distinct().Order().GroupBy(p => p.Source))
{
    output.WriteLine($"""
        <details class="card mb-3">
            <summary class="p-3">
                {group.Key} ({group.Count()})
            </summary>
            <ul class="credits-list">
        """);
    foreach (var (_, name, version, license) in group)
        output.WriteLine($"""
                    <li>
                        {Encode(name)} {Encode(version)}
                        <span class="text-secondary">
                            {Encode(license)}
                        </span>
                    </li>
            """);
    output.WriteLine("""
            </ul>
        </details>
        """);
}
output.WriteLine("</div>");
