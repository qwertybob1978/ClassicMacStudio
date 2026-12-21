using ClassicMacIde.Core;

namespace ClassicMacIde.Core.Tests;

public sealed class IdeThemeTests : IDisposable
{
    private readonly string _folder = Path.Combine(
        Path.GetTempPath(), "cms-themes-" + Guid.NewGuid().ToString("N"));

    public IdeThemeTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void BuiltInThemesDefineEveryToken()
    {
        foreach (var theme in IdeThemeCatalog.BuiltIn)
        {
            foreach (var token in IdeTheme.RequiredTokens)
            {
                Assert.True(theme.Colors.ContainsKey(token), $"{theme.Id} lacks {token}");
            }
        }

        Assert.False(IdeTheme.Light.IsDark);
        Assert.True(IdeTheme.Dark.IsDark);
    }

    [Fact]
    public void CustomThemeOverridesOnlyTheTokensItNames()
    {
        var theme = IdeTheme.FromJson(
            """{"id":"mine","name":"Mine","dark":true,"colors":{"Accent":"#FF00AA"}}""");

        Assert.Equal("#FF00AA", theme.Colors["Accent"]);
        Assert.Equal(IdeTheme.Dark.Colors["Window"], theme.Colors["Window"]);
    }

    [Theory]
    [InlineData("""{"id":"x","name":"X","colors":{"Nope":"#000000"}}""")]
    [InlineData("""{"id":"x","name":"X","colors":{"Accent":"red"}}""")]
    [InlineData("""{"name":"X"}""")]
    [InlineData("{ not json")]
    public void InvalidThemeFilesAreRejected(string json) =>
        Assert.Throws<InvalidDataException>(() => IdeTheme.FromJson(json));

    [Fact]
    public void CatalogLoadsCustomThemesAndReportsBrokenOnes()
    {
        File.WriteAllText(Path.Combine(_folder, "a.theme.json"),
            """{"id":"sepia","name":"Sepia","colors":{"Window":"#F4ECD8"}}""");
        File.WriteAllText(Path.Combine(_folder, "b.theme.json"), "{ broken");
        File.WriteAllText(Path.Combine(_folder, "c.theme.json"),
            """{"id":"dark","name":"Clash"}""");
        var problems = new List<string>();

        var themes = IdeThemeCatalog.LoadAll(_folder, problems);

        Assert.Contains(themes, theme => theme.Id == "sepia");
        Assert.Equal(3, themes.Count);
        Assert.Equal(2, problems.Count);
        Assert.Equal("sepia", IdeThemeCatalog.Find(themes, "SEPIA").Id);
        Assert.Equal("light", IdeThemeCatalog.Find(themes, "missing").Id);
    }

    [Fact]
    public void ThemeRoundTripsThroughJson()
    {
        var copy = IdeTheme.FromJson(IdeTheme.Dark.ToJson());

        Assert.Equal(IdeTheme.Dark.Colors, copy.Colors);
        Assert.True(copy.IsDark);
    }

    [Fact]
    public void ThemeSettingSurvivesTheSettingsStore()
    {
        var path = Path.Combine(_folder, "settings.json");
        var store = new ClassicMacIdeSettingsStore(path);

        store.Save(new ClassicMacIdeSettings { Theme = "dark" });

        Assert.Equal("dark", store.Load().Theme);
        Assert.Equal("light", new ClassicMacIdeSettings().Theme);
    }
}
