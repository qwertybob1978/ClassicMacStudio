using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ClassicMacIde.Core;

/// <summary>
/// The Preferences component: a struct of typed settings that is loaded from and
/// saved to a file in the System Folder's Preferences folder (the application's
/// folder on System 6). Settings are declared as <c>name:type:default</c> entries
/// separated by semicolons, where type is <c>int</c>, <c>bool</c> or <c>string</c>.
/// </summary>
public sealed partial class MacPreferencesComponentCodeGenerator : MacNonVisualComponentCodeGenerator
{
    private const int StringCapacity = 64;

    public override string ComponentTypeId => "preferences";

    /// <summary>One declared setting.</summary>
    public sealed record Setting(string Name, string Type, string Default);

    /// <summary>Parses and validates the <c>settings</c> property.</summary>
    public static IReadOnlyList<Setting> ParseSettings(string? text)
    {
        var settings = new List<Setting>();
        foreach (var entry in (text ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = entry.Split(':', 3, StringSplitOptions.TrimEntries);
            if (parts.Length < 2 || !IdentifierPattern().IsMatch(parts[0]))
            {
                throw new ArgumentException($"Preference setting '{entry}' must look like name:type[:default].");
            }

            var type = parts[1].ToLowerInvariant();
            var value = parts.Length == 3 ? parts[2] : string.Empty;
            switch (type)
            {
                case "int":
                    if (value.Length == 0)
                    {
                        value = "0";
                    }

                    if (!int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _))
                    {
                        throw new ArgumentException($"Preference '{parts[0]}' needs an integer default.");
                    }

                    break;
                case "bool":
                    if (value.Length == 0)
                    {
                        value = "false";
                    }

                    if (!bool.TryParse(value, out _))
                    {
                        throw new ArgumentException($"Preference '{parts[0]}' needs a true or false default.");
                    }

                    break;
                case "string":
                    if (value.Length >= StringCapacity || value.Any(c => c < 0x20 || c > 0x7e || c == '"' || c == '\\'))
                    {
                        throw new ArgumentException(
                            $"Preference '{parts[0]}' default must be printable ASCII without quotes or backslashes, under {StringCapacity} characters.");
                    }

                    break;
                default:
                    throw new ArgumentException($"Preference '{parts[0]}' has unknown type '{parts[1]}' (use int, bool or string).");
            }

            if (settings.Any(setting => setting.Name == parts[0]))
            {
                throw new ArgumentException($"Preference '{parts[0]}' is declared twice.");
            }

            settings.Add(new Setting(parts[0], type, value));
        }

        if (settings.Count == 0)
        {
            throw new ArgumentException("A Preferences component needs at least one setting.");
        }

        return settings;
    }

    private static string FileName(MacNonVisualComponentCodeGenerationContext context)
    {
        var name = context.Component.Properties.GetValueOrDefault("fileName");
        return string.IsNullOrWhiteSpace(name) ? "Application Prefs" : name.Trim();
    }

    /// <summary>Validates the component's properties; called by the form generator.</summary>
    public static void Validate(DesignerNonVisualComponent component)
    {
        ParseSettings(component.Properties.GetValueOrDefault("settings"));
        var name = component.Properties.GetValueOrDefault("fileName") ?? "Application Prefs";
        if (name.Length is 0 or > 31 || name.Any(c => c < 0x20 || c > 0x7e || c is ':' or '"' or '\\'))
        {
            throw new ArgumentException("The preferences file name must be 1 to 31 printable characters without colons or quotes.");
        }
    }

    private static string Fields(IReadOnlyList<Setting> settings)
    {
        var text = new StringBuilder();
        foreach (var setting in settings)
        {
            text.AppendLine(setting.Type switch
            {
                "int" => $"    long {setting.Name};",
                "bool" => $"    unsigned char {setting.Name};",
                _ => $"    char {setting.Name}[{StringCapacity}];",
            });
        }

        return text.ToString();
    }

    public override void AppendHeaderDeclarations(
        StringBuilder source,
        MacNonVisualComponentCodeGenerationContext context)
    {
        var id = context.Component.Id;
        var settings = ParseSettings(context.Component.Properties.GetValueOrDefault("settings"));
        source.AppendLine($"/** Settings of preferences component '{id}'. Change fields directly, then call MacStudioPrefsSave{id}(). */");
        source.AppendLine("typedef struct");
        source.AppendLine("{");
        source.Append(Fields(settings));
        source.AppendLine($"}} MacStudioPrefs{id}Data;");
        source.AppendLine($"extern MacStudioPrefs{id}Data gMacStudioPrefs{id};");
        source.AppendLine($"/** Resets every setting of '{id}' to its designed default. */");
        source.AppendLine($"void MacStudioPrefsDefaults{id}(void);");
        source.AppendLine($"/** Loads '{id}' from its preferences file; returns noErr, or an error with the settings left at their defaults. */");
        source.AppendLine($"short MacStudioPrefsLoad{id}(void);");
        source.AppendLine($"/** Saves '{id}' to its preferences file; returns noErr or an error. */");
        source.AppendLine($"short MacStudioPrefsSave{id}(void);");
        source.AppendLine();
    }

    public override void AppendSource(
        StringBuilder source,
        MacNonVisualComponentCodeGenerationContext context)
    {
        var id = context.Component.Id;
        var settings = ParseSettings(context.Component.Properties.GetValueOrDefault("settings"));
        var file = FileName(context);
        source.AppendLine($"MacStudioPrefs{id}Data gMacStudioPrefs{id};");
        source.AppendLine();
        source.AppendLine($"void MacStudioPrefsDefaults{id}(void)");
        source.AppendLine("{");
        source.AppendLine($"    memset(&gMacStudioPrefs{id}, 0, sizeof(gMacStudioPrefs{id}));");
        foreach (var setting in settings)
        {
            switch (setting.Type)
            {
                case "int":
                    source.AppendLine($"    gMacStudioPrefs{id}.{setting.Name} = {setting.Default};");
                    break;
                case "bool":
                    source.AppendLine($"    gMacStudioPrefs{id}.{setting.Name} = {(setting.Default.Equals("true", StringComparison.OrdinalIgnoreCase) ? 1 : 0)};");
                    break;
                default:
                    source.AppendLine($"    strcpy(gMacStudioPrefs{id}.{setting.Name}, \"{setting.Default}\");");
                    break;
            }
        }

        source.AppendLine("}");
        source.AppendLine();
        source.AppendLine($"static OSErr MacStudioPrefsSpec{id}(FSSpec *spec, Boolean create)");
        source.AppendLine("{");
        source.AppendLine("    unsigned char name[32];");
        source.AppendLine("    short volume = 0;");
        source.AppendLine("    long directory = 0;");
        source.AppendLine("    long response;");
        source.AppendLine($"    const char *fileName = \"{file}\";");
        source.AppendLine("    OSErr error;");
        source.AppendLine("    name[0] = (unsigned char)strlen(fileName);");
        source.AppendLine("    memcpy(name + 1, fileName, name[0]);");
        source.AppendLine("    if (Gestalt(gestaltFindFolderAttr, &response) == noErr && (response & 1))");
        source.AppendLine("    {");
        source.AppendLine("        error = FindFolder(-32768, kPreferencesFolderType, create ? true : false, &volume, &directory);");
        source.AppendLine("        if (error != noErr)");
        source.AppendLine("            return error;");
        source.AppendLine("    }");
        source.AppendLine("    error = FSMakeFSSpec(volume, directory, name, spec);");
        source.AppendLine("    if (error == fnfErr && create)");
        source.AppendLine("        return noErr;");
        source.AppendLine("    return error;");
        source.AppendLine("}");
        source.AppendLine();
        source.AppendLine($"short MacStudioPrefsLoad{id}(void)");
        source.AppendLine("{");
        source.AppendLine("    FSSpec spec;");
        source.AppendLine("    short file;");
        source.AppendLine("    long count;");
        source.AppendLine($"    MacStudioPrefs{id}Data loaded;");
        source.AppendLine("    OSErr error;");
        source.AppendLine($"    MacStudioPrefsDefaults{id}();");
        source.AppendLine($"    error = MacStudioPrefsSpec{id}(&spec, false);");
        source.AppendLine("    if (error != noErr)");
        source.AppendLine("        return error;");
        source.AppendLine("    error = FSpOpenDF(&spec, fsRdPerm, &file);");
        source.AppendLine("    if (error != noErr)");
        source.AppendLine("        return error;");
        source.AppendLine("    count = sizeof(loaded);");
        source.AppendLine("    error = FSRead(file, &count, &loaded);");
        source.AppendLine("    FSClose(file);");
        source.AppendLine("    if (error != noErr || count != (long)sizeof(loaded))");
        source.AppendLine("        return error != noErr ? error : eofErr;");
        source.AppendLine($"    gMacStudioPrefs{id} = loaded;");
        source.AppendLine("    return noErr;");
        source.AppendLine("}");
        source.AppendLine();
        source.AppendLine($"short MacStudioPrefsSave{id}(void)");
        source.AppendLine("{");
        source.AppendLine("    FSSpec spec;");
        source.AppendLine("    short file;");
        source.AppendLine("    long count = sizeof(gMacStudioPrefs" + id + ");");
        source.AppendLine("    OSErr error;");
        source.AppendLine($"    error = MacStudioPrefsSpec{id}(&spec, true);");
        source.AppendLine("    if (error != noErr)");
        source.AppendLine("        return error;");
        source.AppendLine("    error = FSpCreate(&spec, '????', 'pref', smSystemScript);");
        source.AppendLine("    if (error != noErr && error != dupFNErr)");
        source.AppendLine("        return error;");
        source.AppendLine("    error = FSpOpenDF(&spec, fsWrPerm, &file);");
        source.AppendLine("    if (error != noErr)");
        source.AppendLine("        return error;");
        source.AppendLine($"    error = FSWrite(file, &count, &gMacStudioPrefs{id});");
        source.AppendLine("    if (error == noErr)");
        source.AppendLine("        error = SetEOF(file, count);");
        source.AppendLine("    FSClose(file);");
        source.AppendLine("    return error;");
        source.AppendLine("}");
        source.AppendLine();
    }

    public override void AppendInitialization(
        StringBuilder source,
        MacNonVisualComponentCodeGenerationContext context)
    {
        var id = context.Component.Id;
        source.AppendLine($"    (void)MacStudioPrefsLoad{id}();");
    }

    [GeneratedRegex("^[A-Za-z][A-Za-z0-9_]{0,30}$")]
    private static partial Regex IdentifierPattern();
}
