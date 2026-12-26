using System.Text;

namespace ClassicMacIde.Core;

/// <summary>
/// Generates a project's C/Rez sources and writes them into its
/// <c>src</c> folder. Shared by the IDE's Build commands and the compile
/// tests, so both exercise exactly the same files.
/// </summary>
public static class MacProjectSourceWriter
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    public const string StandaloneGameBackend = "retro_game_mac.c";

    /// <summary>The user interface of the spreadsheet application template (a standalone app with its own main).</summary>
    public const string SpreadsheetBackend = "ss_mac.c";

    /// <summary>The backend of a graphical portable game (built with RETRO_GRAPHICS=1).</summary>
    public const string GraphicsGameBackend = "retro_gfx_mac.c";

    /// <summary>The user interface of the word processor example, a complete application with its own main().</summary>
    public const string WordProcessorBackend = "wp_mac.c";

    internal const string SkipLegacyFormSources = """
        # Older IDE versions left Toolbox form scaffolding in standalone workspaces.
        list(REMOVE_ITEM APP_SOURCES "${CMAKE_CURRENT_SOURCE_DIR}/designer_form.c")
        foreach(legacy_name IN ITEMS main.c user_events.c)
            set(legacy_file "${CMAKE_CURRENT_SOURCE_DIR}/${legacy_name}")
            if(EXISTS "${legacy_file}")
                file(STRINGS "${legacy_file}" legacy_include REGEX "^[ \t]*#[ \t]*include.*designer_form[.]h" LIMIT_COUNT 1)
                if(legacy_include)
                    list(REMOVE_ITEM APP_SOURCES "${legacy_file}")
                endif()
            endif()
        endforeach()
        """;

    /// <summary>The standalone-game backend present in a project's source folder, or null for a form project.</summary>
    public static string? FindStandaloneBackend(string sourceDirectory)
    {
        foreach (var backend in new[] { StandaloneGameBackend, GraphicsGameBackend, SpreadsheetBackend, WordProcessorBackend })
        {
            if (File.Exists(Path.Combine(sourceDirectory, backend)))
            {
                return backend;
            }
        }

        return null;
    }

    /// <summary>Writes the Retro68 build for a standalone QuickDraw game.</summary>
    public static IReadOnlyList<string> WriteStandaloneGameBuild(string sourceDirectory, string appName)
    {
        const string fileName = "CMakeLists.txt";
        var project = Path.GetDirectoryName(Path.GetFullPath(sourceDirectory))!;
        var source = Path.GetFileName(sourceDirectory);
        string[] assetFiles = [.. Platforms.Source.WorkshopGameAssets.Refresh(project, source, "mac"),
            .. Platforms.Source.MarsProjectAssets.Refresh(project, source),
            .. Platforms.Source.MonoGameArt.Refresh(project, source),
            .. Platforms.Source.MonoGameArt.RefreshHires(project, source),
            .. Assets.LevelProjectAssets.Refresh(project, source, "mac"),
            .. Platforms.Source.FlightGameAssets.Refresh(project, source, "mac")];
        var backend = FindStandaloneBackend(sourceDirectory) ?? StandaloneGameBackend;
        if (backend == SpreadsheetBackend)
        {
            return WriteIfChanged(Path.Combine(sourceDirectory, fileName), Platforms.Source.Apps.SpreadsheetApp.MacCMake(appName)) ? [fileName] : [];
        }

        var editorSources = Directory.EnumerateFiles(sourceDirectory, "*.c").Select(Path.GetFileName)
            .OfType<string>().Where(Assets.EditorAssetExport.IsRuntimeSource).Order(StringComparer.Ordinal)
            .Select(name => " \"" + name + "\"");
        var application = backend == WordProcessorBackend
            ? $"add_application({appName} CREATOR \"MWPR\" wp_mac.c wp_core.c wp_mac.r)"
            : $"add_application({appName} main.c {backend}{string.Concat(editorSources)})";
        var graphicsOptions = backend == GraphicsGameBackend ? $"""
            target_compile_definitions({appName} PRIVATE RETRO_GRAPHICS=1 RETRO_GFX_CELL_DIFF=1)
            target_compile_options({appName} PRIVATE -O2 -m68000)
            option(RETRO_FPS "Show the game frame counter" OFF)
            option(RETRO_MAC_MONO_BUFFER "Draw into a packed 1-bit game buffer" OFF)
            option(RETRO_ASM_MAC_SPAN "Use 68000 longword stores for monochrome spans" OFF)
            if(RETRO_FPS)
                target_compile_definitions({appName} PRIVATE RETRO_FPS=1)
            endif()
            if(RETRO_MAC_MONO_BUFFER)
                target_compile_definitions({appName} PRIVATE RETRO_MAC_MONO_BUFFER=1)
            endif()
            if(RETRO_ASM_MAC_SPAN)
                target_compile_definitions({appName} PRIVATE RETRO_ASM_MAC_SPAN=1)
            endif()
            """ : "";
        var content = $"""
            cmake_minimum_required(VERSION 3.13)
            project({appName} C)
            {application}
            set_target_properties({appName} PROPERTIES
                COMPILE_OPTIONS -ffunction-sections
                LINK_FLAGS "-Wl,-gc-sections -Wl,--mac-single"
            )
            {graphicsOptions}
            """;
        return WriteIfChanged(Path.Combine(sourceDirectory, fileName), content) ? [.. assetFiles, fileName] : assetFiles;
    }

    /// <summary>The default user event source created for new projects.</summary>
    public const string DefaultUserEventsSource =
        """
        #include "designer_form.h"

        void MacStudioUserControlClicked(DialogPtr dialog, const char *controlId, short item)
        {
            /* Add application behavior for the selected control here. */
            (void)dialog;
            (void)controlId;
            (void)item;
        }
        """;

    /// <summary>
    /// Writes generated files (always overwritten) and the editable
    /// <c>main.c</c> and <c>user_events.c</c> (only when absent).
    /// </summary>
    public static GeneratedMacForm Write(
        ClassicMacProject project,
        string sourceDirectory,
        string appName,
        DesignerWidgetRegistry widgetRegistry,
        DesignerNonVisualComponentRegistry componentRegistry)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceDirectory);
        ArgumentNullException.ThrowIfNull(widgetRegistry);
        ArgumentNullException.ThrowIfNull(componentRegistry);

        var profile = MacTargetProfiles.All.Single(p => p.Id == project.TargetProfileId);
        var generated = MacFormCodeGenerator.Generate(
            profile,
            appName,
            project.FormTitle,
            project.FormTypeName,
            project.Controls.ToArray(),
            widgetRegistry,
            project.Components.ToArray(),
            componentRegistry,
            project.FormProperties,
            project.ApplicationInfo);

        WriteGeneratedFiles(generated, sourceDirectory);
        return generated;
    }

    /// <summary>
    /// Writes the generated files and the missing user files. A generated file
    /// is rewritten only when its content changed, so unchanged files keep
    /// their timestamps and the build system skips recompiling them.
    /// Returns the names of the files that were actually written.
    /// </summary>
    public static IReadOnlyList<string> WriteGeneratedFiles(
        GeneratedMacForm generated,
        string sourceDirectory)
    {
        ArgumentNullException.ThrowIfNull(generated);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceDirectory);
        Directory.CreateDirectory(sourceDirectory);
        var written = new List<string>();
        foreach (var (name, content) in new[]
        {
            ("designer_form.c", generated.CSource),
            ("designer_form.h", generated.HeaderSource),
            ("designer_form.r", generated.ResourceSource),
            ("CMakeLists.txt", generated.CMakeLists),
        })
        {
            if (WriteIfChanged(Path.Combine(sourceDirectory, name), content))
            {
                written.Add(name);
            }
        }

        EnsureUserSourceFiles(sourceDirectory, generated.MainSource);
        return written;
    }

    /// <summary>Writes <paramref name="content"/> unless the file already holds exactly it.</summary>
    public static bool WriteIfChanged(string path, string content)
    {
        var bytes = Utf8NoBom.GetBytes(LicenseHeader.Apply(path, content));
        if (File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes))
        {
            return false;
        }

        File.WriteAllBytes(path, bytes);
        return true;
    }

    /// <summary>Creates <c>main.c</c> and <c>user_events.c</c> if they do not exist.</summary>
    public static void EnsureUserSourceFiles(string sourceDirectory, string? mainSource = null)
    {
        Directory.CreateDirectory(sourceDirectory);
        var mainPath = Path.Combine(sourceDirectory, "main.c");
        if (!File.Exists(mainPath))
        {
            File.WriteAllText(
                mainPath, LicenseHeader.Apply(mainPath, mainSource ?? MacFormCodeGenerator.CreateMainSource()), Utf8NoBom);
        }

        var userEventsPath = Path.Combine(sourceDirectory, "user_events.c");
        if (!File.Exists(userEventsPath))
        {
            File.WriteAllText(userEventsPath, LicenseHeader.Apply(userEventsPath, DefaultUserEventsSource), Utf8NoBom);
        }
    }
}
