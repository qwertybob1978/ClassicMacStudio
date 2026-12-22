using ClassicMacIde.Core.Platforms.Source;

namespace ClassicMacIde.Core.Platforms;

/// <summary>Example games: complete game workspaces generated from the game templates.</summary>
public static class ExampleGames
{
    public sealed record Example(string TemplateId, string Title);

    public static IReadOnlyList<Example> List { get; } =
    [
        new(PortableGameTemplate.PuzzleId, "Portable puzzle"),
        new(PortableGameTemplate.DepotId, PortableGameTemplate.Depot.DisplayName),
        new(PortableGameTemplate.TouchlineId, PortableGameTemplate.Touchline.DisplayName),
        new(PortableGameTemplate.HarborId, PortableGameTemplate.Harbor.DisplayName),
        new(PortableGameTemplate.WatershedId, PortableGameTemplate.Watershed.DisplayName),
        new(PortableGameTemplate.HcmId, PortableGameTemplate.Hcm.DisplayName),
        .. PortableGameTemplate.TableGames.Select(game => new Example(game.Id, game.DisplayName)),
    ];

    /// <summary>The examples a platform offers: every text game, plus the graphical variants whose backend exists.</summary>
    public static IReadOnlyList<Example> For(string platformId, string? profileId = null)
    {
        var platform = DesignerPlatforms.For(platformId);
        var profile = ProfileFor(platform, profileId);
        var graphics = PortableGameTemplate.GraphicsTemplatesFor(platformId, profile.Id)
            .Select(template => new Example(template.Id, template.DisplayName));
        return [.. List, .. graphics];
    }

    /// <summary>The target profile the examples of a platform are created for.</summary>
    public static MacTargetProfile ProfileOf(string platformId) => ProfileFor(DesignerPlatforms.For(platformId));

    private static MacTargetProfile ProfileFor(IDesignerPlatform platform, string? profileId = null) =>
        platform.TargetProfiles.FirstOrDefault(item => item.Id == profileId) ??
        platform.TargetProfiles.FirstOrDefault(item => PortableGameTemplate.GraphicsAvailable(platform.Id, item.Id))
        ?? platform.TargetProfiles[0];

    /// <summary>Platforms that can create the example (those with a game backend).</summary>
    public static IReadOnlyList<string> PlatformIds { get; } = ["mac", "dos-x86", "amiga", "c64", "apple2", "cpm-z80"];

    /// <summary>Creates the example as a workspace in <paramref name="directory"/> and returns the project file path.</summary>
    public static string Create(string platformId, string templateId, string directory, string? profileId = null)
    {
        var platform = DesignerPlatforms.For(platformId);
        var profile = ProfileFor(platform, profileId);
        var name = platformId + "-" + templateId;
        var output = platform.CreateProject(templateId, name, profile);
        Directory.CreateDirectory(directory);
        var file = Path.Combine(directory, name + ".cmideproj");
        if (platformId == "mac")
        {
            MacProjectTemplates.WriteProject(output, file);
        }
        else
        {
            ClassicMacProjectSerializer.Save(file, output.Project);
            var source = Path.Combine(directory, platform.SourceFolderName);
            Directory.CreateDirectory(source);
            foreach (var (fileName, content) in output.SourceFiles)
            {
                File.WriteAllText(Path.Combine(source, fileName), content);
            }

            platform.WriteGeneratedSources(output.Project, directory);
            LicenseHeader.WriteNotice(directory);
        }

        GameWorkspace.Scaffold(directory, platformId, platform.SourceFolderName, name);
        return file;
    }
}
