using System.Globalization;
using System.Text.RegularExpressions;

namespace ControlRoom.Server.Tests;

/// <summary>The severity pill of a security item (#188): its fixed list, markup and place in the served
/// <c>app.js</c> and its colours in <c>room.css</c>, as text (there is no JS test runtime). The behaviour in a browser
/// is checked by hand with <c>Browser/severity-pill.html</c>, which runs the real functions.</summary>
public sealed partial class SeverityWebAppTests : IClassFixture<EmptyRootServer>
{
    private static readonly string[] Levels = ["low", "medium", "high", "critical"];

    private readonly EmptyRootServer server;

    public SeverityWebAppTests(EmptyRootServer server)
    {
        this.server = server;
    }

    [Fact]
    public async Task Pill_IsTextOnly_AndItsClassIsBuiltOnlyAfterTheListCheck()
    {
        string app = await Script();
        string pill = Function(app, "severityPill(value)");

        Assert.Contains("const Severities = [\"low\", \"medium\", \"high\", \"critical\"];", app, StringComparison.Ordinal);
        InOrder(pill,
            "if (typeof value !== \"string\" || !Severities.includes(value)) { return null; }",
            "element(\"span\", \"severity-pill severity-\" + value);",
            "pill.appendChild(element(\"span\", \"visually-hidden\", \"Severity: \"));",
            "pill.append(value);",
            "return pill;");
        Assert.DoesNotContain("innerHTML", app, StringComparison.Ordinal);
        // The class name is built nowhere else.
        Assert.Single(Regex.Matches(app, "\"severity-pill severity-"));
    }

    [Fact]
    public async Task ListRow_ShowsThePillAfterTheCategoryAndBeforeTheBadges()
    {
        string row = Function(await Script(), "renderNumberedLine(projectName, version, entry, number, position)");

        InOrder(row,
            "head.appendChild(titleElement(entry.title));",
            "if (chip !== null) { head.appendChild(chip); }",
            "const severity = severityPill(entry.severity); if (severity !== null) { head.appendChild(severity); }",
            "claimBadge(projectName, number);",
            "Texts.waiting",
            "item.appendChild(head);");
    }

    [Fact]
    public async Task Story_ShowsThePillAfterTheCategoryAndBeforeTheText()
    {
        string article = Function(await Script(), "renderStoryArticle(data)");

        InOrder(article,
            "article.appendChild(title);",
            "if (chip !== null) { article.appendChild(chip); }",
            "const severity = severityPill(data && data.severity); if (severity !== null) { article.appendChild(severity); }",
            "for (const block of asList(data && data.blocks)) {");
    }

    [Fact]
    public async Task StatusAndPosition_GoAfterThePill()
    {
        string app = await Script();

        InOrder(Function(app, "storyHeaderAnchor(title)"),
            "let anchor = title;",
            "for (const name of [\"category-chip\", \"severity-pill\"]) {",
            "const next = anchor.nextElementSibling;",
            "if (next !== null && next.classList.contains(name)) { anchor = next; }",
            "return anchor;");
        InOrder(Function(app, "placeStatusChip(article, chip)"),
            "if (title === null) { return; }", "storyHeaderAnchor(title).after(chip);");
        InOrder(Function(app, "placeStoryPosition(article, node)"),
            "status.after(node); return;", "if (title === null) { return; }", "storyHeaderAnchor(title).after(node);");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Colours_AreGreyAmberRedAndDarkRed_DistinctAndReadable(bool dark)
    {
        string css = await Fetch("/room.css");
        // The dark block overrides the light one; the first ":root {" of each part is the pill's.
        int darkStart = css.IndexOf("@media (prefers-color-scheme: dark) {", StringComparison.Ordinal);
        Assert.True(darkStart > 0);
        string scheme = Between(dark ? css[darkStart..] : css[..darkStart], ":root {", "}");
        Dictionary<string, (Rgb Background, Rgb Text)> pairs = Levels.ToDictionary(
            level => level, level => (Colour(scheme, level, "bg"), Colour(scheme, level, "fg")));

        Assert.Equal(Levels.Length, pairs.Values.Select(pair => pair.Background).Distinct().Count());
        Assert.All(pairs, pair => Assert.True(Contrast(pair.Value.Background, pair.Value.Text) >= 4.5, pair.Key));

        Rgb low = pairs["low"].Background;
        Assert.True(low.Spread <= 10, "low is not neutral");
        Assert.InRange(pairs["medium"].Background.Hue, 35, 55);
        foreach (string red in new[] { "high", "critical" })
        {
            Rgb colour = pairs[red].Background;
            Assert.True(colour.Spread > 80 && (colour.Hue <= 10 || colour.Hue >= 350), red + " is not red");
        }

        Assert.True(pairs["critical"].Background.Luminance < pairs["high"].Background.Luminance / 2,
            "critical is not darker than high");
    }

    [Fact]
    public async Task Css_EachLevelUsesItsOwnPair_InTheCategoryChipsBox()
    {
        string css = await Fetch("/room.css");
        string kit = await Fetch("/app.css");

        foreach (string level in Levels)
        {
            Assert.Equal(
                "background: var(--severity-" + level + "-bg); color: var(--severity-" + level + "-fg);",
                Rule(css, ".severity-" + level));
        }

        Assert.Equal(Rule(kit, ".category-chip, .status-chip"), Rule(css, ".severity-pill"));
    }

    [Fact]
    public async Task Css_StoryHeaderMarginsWithThePillAreTheOnesRoomKitUses()
    {
        string css = await Fetch("/room.css");
        string kit = await Fetch("/app.css");

        Assert.Equal(Rule(kit, ".story-title + .category-chip"),
            Rule(css, ".story-title + .severity-pill, .story-title + .category-chip + .severity-pill"));
        Assert.Equal(Rule(kit, ".story-title + .status-chip, .story-title + .category-chip + .status-chip"),
            Rule(css, ".severity-pill + .status-chip"));
    }

    [Fact]
    public void BrowserFixtureAndDoc_AreInPlace()
    {
        string repo = RepoCopy.RepoFolder();
        string html = File.ReadAllText(Path.Combine(
            repo, "tests", "ControlRoom.Server.Tests", "Browser", "severity-pill.html"));

        Assert.Contains("<script src=\"../../../src/ControlRoom.Server/wwwroot/app.js\"></script>", html,
            StringComparison.Ordinal);
        Assert.Contains("<output id=\"result\">Running</output>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("setTimeout", html, StringComparison.Ordinal);
        Assert.DoesNotContain("setInterval", html, StringComparison.Ordinal);
        Assert.Contains("Browser/severity-pill.html", File.ReadAllText(Path.Combine(repo, "docs", "severity.md")),
            StringComparison.Ordinal);
        Assert.Contains("- `docs/severity.md`:", File.ReadAllText(Path.Combine(repo, "CLAUDE.md")),
            StringComparison.Ordinal);
    }

    /// <summary>An sRGB colour.</summary>
    private readonly record struct Rgb(int Red, int Green, int Blue)
    {
        /// <summary>The distance between the strongest and the weakest channel; near 0 for a grey.</summary>
        public int Spread => Math.Max(Red, Math.Max(Green, Blue)) - Math.Min(Red, Math.Min(Green, Blue));

        /// <summary>The HSL hue in degrees, 0 to 360.</summary>
        public double Hue
        {
            get
            {
                double spread = Spread;
                if (spread == 0)
                {
                    return 0;
                }

                int max = Math.Max(Red, Math.Max(Green, Blue));
                double sector = max == Red ? (Green - Blue) / spread
                    : max == Green ? 2 + ((Blue - Red) / spread)
                    : 4 + ((Red - Green) / spread);
                return ((sector * 60) + 360) % 360;
            }
        }

        /// <summary>WCAG relative luminance.</summary>
        public double Luminance => (0.2126 * Linear(Red)) + (0.7152 * Linear(Green)) + (0.0722 * Linear(Blue));

        private static double Linear(int channel)
        {
            double value = channel / 255.0;
            return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }
    }

    private static double Contrast(Rgb first, Rgb second)
    {
        double lighter = Math.Max(first.Luminance, second.Luminance);
        double darker = Math.Min(first.Luminance, second.Luminance);
        return (lighter + 0.05) / (darker + 0.05);
    }

    private static Rgb Colour(string scheme, string level, string part)
    {
        Match match = Regex.Match(scheme, "--severity-" + level + "-" + part + ": #([0-9a-f]{6});");
        Assert.True(match.Success, level + " " + part);
        int value = int.Parse(match.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return new Rgb(value >> 16, (value >> 8) & 0xff, value & 0xff);
    }

    /// <summary>The declarations of the rule with exactly this selector, whitespace collapsed.</summary>
    private static string Rule(string css, string selector)
    {
        string flat = Whitespace().Replace(Comment().Replace(css, ""), " ");
        return Between(flat, "} " + selector + " {", "}").Trim();
    }

    private static void InOrder(string text, params string[] parts)
    {
        int from = 0;
        foreach (string part in parts)
        {
            int at = text.IndexOf(part, from, StringComparison.Ordinal);
            Assert.True(at >= 0, "missing or out of order: " + part);
            from = at + part.Length;
        }
    }

    /// <summary>A top-level function's text, up to the next top-level function.</summary>
    private static string Function(string script, string signature)
    {
        int from = script.IndexOf("function " + signature + " {", StringComparison.Ordinal);
        Assert.True(from >= 0, signature);
        int to = script.IndexOf(" function ", from, StringComparison.Ordinal);
        return to < 0 ? script[from..] : script[from..to];
    }

    /// <summary>The text between the two markers, without them.</summary>
    private static string Between(string text, string start, string end)
    {
        int from = text.IndexOf(start, StringComparison.Ordinal);
        Assert.True(from >= 0, start);
        from += start.Length;
        int to = text.IndexOf(end, from, StringComparison.Ordinal);
        Assert.True(to >= from, end);
        return text[from..to];
    }

    private async Task<string> Script()
    {
        return Whitespace().Replace(await Fetch("/app.js"), " ");
    }

    private async Task<string> Fetch(string path)
    {
        using HttpClient client = server.Factory.CreateClient();
        return await client.GetStringAsync(path);
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex Comment();
}
