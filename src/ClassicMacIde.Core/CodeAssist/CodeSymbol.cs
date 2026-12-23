using System.Text.RegularExpressions;

namespace ClassicMacIde.Core.CodeAssist;

public enum CodeSymbolKind
{
    Function,
    Macro,
    Struct,
    Enum,
    EnumConstant,
    Typedef,
    Variable,
    Member,
    Keyword,
    Snippet,
    Header,
}

/// <summary>
/// One named thing the editor can offer: a function, macro, type, variable, struct member, keyword, snippet or header.
/// <see cref="Parameters"/> holds the parameter declarations of a function (used by signature help).
/// </summary>
public sealed record CodeSymbol(
    string Name,
    CodeSymbolKind Kind,
    string Signature,
    string Description,
    string Source,
    IReadOnlyList<string> Parameters,
    string ReturnType = "",
    string Parent = "",
    bool Variadic = false)
{
    public static CodeSymbol Simple(string name, CodeSymbolKind kind, string description, string source = "") =>
        new(name, kind, name, description, source, []);

    /// <summary>Splits a parameter list at top-level commas ("int a, void (*cb)(int, int)" gives two items).</summary>
    public static IReadOnlyList<string> SplitParameters(string parameters)
    {
        var result = new List<string>();
        var depth = 0;
        var start = 0;
        for (var i = 0; i < parameters.Length; i++)
        {
            switch (parameters[i])
            {
                case '(' or '[' or '<':
                    depth++;
                    break;
                case ')' or ']' or '>':
                    depth--;
                    break;
                case ',' when depth == 0:
                    result.Add(parameters[start..i].Trim());
                    start = i + 1;
                    break;
            }
        }

        var last = parameters[start..].Trim();
        if (last.Length > 0 && last != "void")
        {
            result.Add(last);
        }

        return result;
    }

    private static readonly Regex FunctionShape = new(
        @"^(?<ret>[\w\s\*]+?)[\s\*]+(?<name>[A-Za-z_]\w*)\s*\((?<args>.*)\)$",
        RegexOptions.Compiled | RegexOptions.Singleline);

    /// <summary>Builds a function symbol from a prototype such as <c>int gw_init(void)</c>; null when it does not parse.</summary>
    public static CodeSymbol? FromPrototype(string prototype, string description, string source)
    {
        var text = Regex.Replace(prototype.Trim().TrimEnd(';'), @"\s+", " ");
        var match = FunctionShape.Match(text);
        if (!match.Success)
        {
            return null;
        }

        var parameters = SplitParameters(match.Groups["args"].Value);
        var variadic = parameters.Count > 0 && parameters[^1] == "...";
        if (variadic)
        {
            parameters = parameters.Take(parameters.Count - 1).ToArray();
        }

        // The return type keeps pointer stars that the regex moved next to the name.
        var returnType = text[..match.Groups["name"].Index].Trim();
        return new CodeSymbol(
            match.Groups["name"].Value, CodeSymbolKind.Function, text, description, source, parameters, returnType, string.Empty, variadic);
    }
}
