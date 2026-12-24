using System.Text;
using System.Text.RegularExpressions;

namespace ClassicMacIde.Core.CodeAssist;

/// <summary>A code template. <c>${1:name}</c> is a placeholder, <c>$0</c> the final caret position; four spaces are one indent level.</summary>
public sealed record CodeSnippet(string Trigger, string Description, string Template, string[] Platforms);

/// <summary>The result of expanding a snippet: the text to insert and where the caret (and optional selection) goes inside it.</summary>
public sealed record SnippetExpansion(string Text, int CaretOffset, int SelectionLength);

/// <summary>The built-in snippets and the expander that adapts a template to the indentation of the line it is inserted on.</summary>
public static partial class SnippetCatalog
{
    private static readonly string[] AllPlatforms = [];

    public static IReadOnlyList<CodeSnippet> All { get; } =
    [
        new("main", "Program entry point", "int main(void)\n{\n    $0\n    return 0;\n}", AllPlatforms),
        new("for", "Counting loop", "for (${1:i} = 0; ${1:i} < ${2:count}; ${1:i}++)\n{\n    $0\n}", AllPlatforms),
        new("fori", "Counting loop with a declared counter (use unsigned char on 8-bit targets)", "unsigned char ${1:i};\nfor (${1:i} = 0; ${1:i} < ${2:count}; ${1:i}++)\n{\n    $0\n}", AllPlatforms),
        new("while", "While loop", "while (${1:condition})\n{\n    $0\n}", AllPlatforms),
        new("dowhile", "Do-while loop", "do\n{\n    $0\n} while (${1:condition});", AllPlatforms),
        new("if", "If statement", "if (${1:condition})\n{\n    $0\n}", AllPlatforms),
        new("ifelse", "If with else", "if (${1:condition})\n{\n    $0\n}\nelse\n{\n}", AllPlatforms),
        new("switch", "Switch statement", "switch (${1:value})\n{\n    case ${2:0}:\n        $0\n        break;\n    default:\n        break;\n}", AllPlatforms),
        new("func", "Function definition", "${1:void} ${2:name}(${3:void})\n{\n    $0\n}", AllPlatforms),
        new("struct", "Struct type", "typedef struct ${1:Name}\n{\n    $0\n} ${1:Name};", AllPlatforms),
        new("enum", "Enum type", "typedef enum ${1:Name}\n{\n    ${2:First},\n    $0\n} ${1:Name};", AllPlatforms),
        new("inc", "Include a header", "#include <${1:header.h}>$0", AllPlatforms),
        new("incl", "Include a project header", "#include \"${1:header.h}\"$0", AllPlatforms),
        new("guard", "Include guard", "#ifndef ${1:HEADER_H}\n#define ${1:HEADER_H}\n\n$0\n\n#endif", AllPlatforms),
        new("define", "Macro definition", "#define ${1:NAME} ${2:value}$0", AllPlatforms),
        new("ifdef", "Conditional compilation", "#ifdef ${1:SYMBOL}\n$0\n#endif", AllPlatforms),
        new("gameloop", "Game loop on the portable game layer", "while (!retro_input_quit())\n{\n    retro_input_poll();\n    $0\n    retro_gfx_present();\n}", AllPlatforms),
        new("gfxinit", "Open and close the graphics layer", "if (retro_gfx_open(\"${1:Title}\") != 0)\n{\n    return 1;\n}\n$0\nretro_gfx_close();", AllPlatforms),
        new("gwmain", "Window toolkit start and event loop", "if (gw_init() != 0)\n{\n    return 1;\n}\ngw_win_show(&${1:win_main});\n$0\ngw_run();\ngw_done();", ["c64", "c64u", "c128"]),
        new("gwhandler", "Window toolkit event handler", "static void ${1:on_click}(void)\n{\n    $0\n}", ["c64", "c64u", "c128"]),
        new("pwmain", "Text-mode window toolkit start and event loop", "pw_init(${1:0}, ${2:0});\npw_win_show(&${3:win_main});\n$0\npw_run();\npw_done();", ["c64", "c64u", "c128"]),
        new("conio", "Console output with cc65 conio", "#include <conio.h>\n\nclrscr();\ngotoxy(${1:0}, ${2:0});\ncputs(\"${3:text}\");$0", ["c64", "c64u", "c128", "apple2", "atari8", "vic20", "pet", "plus4", "oric"]),
        new("poke", "Write a hardware register", "POKE(${1:0xD020}, ${2:0});$0", ["c64", "c64u", "c128", "apple2"]),
        new("toolboxinit", "Macintosh Toolbox start-up", "InitGraf(&qd.thePort);\nInitFonts();\nInitWindows();\nInitMenus();\nTEInit();\nInitDialogs(NULL);\nInitCursor();\n$0", ["mac"]),
        new("eventloop", "Macintosh event loop", "EventRecord event;\nBoolean done = false;\nwhile (!done)\n{\n    if (WaitNextEvent(everyEvent, &event, 10, NULL))\n    {\n        switch (event.what)\n        {\n            case mouseDown:\n                $0\n                break;\n            case keyDown:\n                done = true;\n                break;\n        }\n    }\n}", ["mac"]),
        new("openlib", "Open an Amiga library", "struct Library *${1:LibBase} = OpenLibrary(\"${2:graphics.library}\", ${3:0});\nif (${1:LibBase} == NULL)\n{\n    return 20;\n}\n$0\nCloseLibrary(${1:LibBase});", ["amiga"]),
        new("dosmain", "MS-DOS video mode switch", "_setvideomode(${1:_VRES16COLOR});\n$0\n_setvideomode(_DEFAULTMODE);", ["dos-x86"]),
    ];

    /// <summary>Snippets that apply to a platform.</summary>
    public static IReadOnlyList<CodeSnippet> For(string platformId) =>
        [.. All.Where(snippet => snippet.Platforms.Length == 0 ||
            snippet.Platforms.Contains(platformId, StringComparer.OrdinalIgnoreCase) ||
            snippet.Platforms.Contains(Platforms.PlatformFamily.Base(platformId), StringComparer.OrdinalIgnoreCase))];

    [GeneratedRegex(@"\$\{(?<n>\d+):(?<text>[^}]*)\}|\$(?<n2>\d+)")]
    private static partial Regex Placeholder();

    /// <summary>
    /// Expands a template: placeholders become their default text, lines after the first get <paramref name="indent"/>,
    /// and the caret goes to the lowest-numbered placeholder (selecting its default text) or to <c>$0</c>.
    /// </summary>
    public static SnippetExpansion Expand(string template, string indent = "")
    {
        var builder = new StringBuilder();
        var first = (Index: -1, Length: 0, Number: int.MaxValue);
        var final = -1;
        var position = 0;
        foreach (Match match in Placeholder().Matches(template))
        {
            AppendIndented(builder, template[position..match.Index], indent);
            position = match.Index + match.Length;
            var numberText = match.Groups["n"].Success ? match.Groups["n"].Value : match.Groups["n2"].Value;
            var number = int.Parse(numberText, System.Globalization.CultureInfo.InvariantCulture);
            var text = match.Groups["text"].Success ? match.Groups["text"].Value : string.Empty;
            if (number == 0)
            {
                final = builder.Length;
                continue;
            }

            if (number < first.Number && (first.Index < 0 || number < first.Number))
            {
                first = (builder.Length, text.Length, number);
            }

            builder.Append(text);
        }

        AppendIndented(builder, template[position..], indent);
        if (first.Index >= 0)
        {
            return new SnippetExpansion(builder.ToString(), first.Index, first.Length);
        }

        return new SnippetExpansion(builder.ToString(), final >= 0 ? final : builder.Length, 0);
    }

    private static void AppendIndented(StringBuilder builder, string text, string indent)
    {
        builder.Append(text.Replace("\n", "\n" + indent, StringComparison.Ordinal));
    }
}
