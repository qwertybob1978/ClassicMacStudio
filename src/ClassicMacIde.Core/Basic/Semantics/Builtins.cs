namespace ClassicMacIde.Core.Basic;

/// <summary>
/// A built-in function: <see cref="Arguments"/> is one letter per argument, N for a number and S for a string;
/// <see cref="Required"/> says how many must be given.
/// </summary>
public sealed record Builtin(string Name, string Arguments, int Required, bool ReturnsString, string Signature, string Summary);

public static class Builtins
{
    public static IReadOnlyList<Builtin> All { get; } =
    [
        new("ABS", "N", 1, false, "ABS(n)", "The value without its sign."),
        new("SGN", "N", 1, false, "SGN(n)", "-1, 0 or 1."),
        new("INT", "N", 1, false, "INT(n)", "The whole part of a number."),
        new("FIX", "N", 1, false, "FIX(n)", "The number cut at the point."),
        new("CINT", "N", 1, false, "CINT(n)", "The number as an INTEGER."),
        new("MIN", "NN", 2, false, "MIN(a, b)", "The smaller value."),
        new("MAX", "NN", 2, false, "MAX(a, b)", "The larger value."),
        new("SQR", "N", 1, false, "SQR(n)", "The whole part of the square root."),
        new("RND", "N", 1, false, "RND(n)", "A random number from 0 to n - 1."),
        new("LEN", "S", 1, false, "LEN(s$)", "The number of characters."),
        new("ASC", "S", 1, false, "ASC(s$)", "The code of the first character."),
        new("VAL", "S", 1, false, "VAL(s$)", "The number written at the start of a string."),
        new("INSTR", "NSS", 2, false, "INSTR([start,] s$, find$)", "Where a string occurs in another, or 0."),
        new("CHR$", "N", 1, true, "CHR$(code)", "The character with a code."),
        new("STR$", "N", 1, true, "STR$(n)", "A number as text, with a space in place of a plus sign."),
        new("HEX$", "N", 1, true, "HEX$(n)", "A number in hexadecimal."),
        new("LEFT$", "SN", 2, true, "LEFT$(s$, n)", "The first n characters."),
        new("RIGHT$", "SN", 2, true, "RIGHT$(s$, n)", "The last n characters."),
        new("MID$", "SNN", 2, true, "MID$(s$, start [, n])", "Characters from a position."),
        new("UCASE$", "S", 1, true, "UCASE$(s$)", "In capitals."),
        new("LCASE$", "S", 1, true, "LCASE$(s$)", "In small letters."),
        new("LTRIM$", "S", 1, true, "LTRIM$(s$)", "Without leading spaces."),
        new("RTRIM$", "S", 1, true, "RTRIM$(s$)", "Without trailing spaces."),
        new("SPACE$", "N", 1, true, "SPACE$(n)", "n spaces."),
        new("STRING$", "NS", 2, true, "STRING$(n, c)", "n copies of a character (a string or a code)."),
        new("INKEY$", "", 0, true, "INKEY$", "The key that was pressed, or an empty string."),
        new("INPUT$", "N", 1, true, "INPUT$(n)", "Waits for n keys."),
        new("TIMER", "", 0, false, "TIMER", "Seconds since the program started."),
        new("CSRLIN", "", 0, false, "CSRLIN", "The row of the cursor, from 1."),
        new("POS", "N", 0, false, "POS(0)", "The column of the cursor, from 1."),
        new("CONFIRM", "SS", 1, false, "CONFIRM(question$ [, title$])", "Asks Yes or No: -1 for Yes, 0 for No."),
        new("INPUTBOX$", "SSS", 1, true, "INPUTBOX$(prompt$ [, default$ [, title$]])", "Asks for a line of text; empty when cancelled."),
        new("SENDER", "", 0, false, "SENDER", "The control of the event being handled."),
        new("KEYCODE", "", 0, false, "KEYCODE", "The key of the ON KEY event being handled."),
        new("POINT", "NN", 2, false, "POINT(x, y)", "The colour number at a pixel of the picture."),
        new("EOF", "N", 1, false, "EOF(file)", "-1 when a file has been read to its end."),
        new("FILEEXISTS", "S", 1, false, "FILEEXISTS(name$)", "-1 when a file can be opened for reading."),
        new("HAS", "S", 1, false, "HAS(\"capability\")", "-1 when the target has the capability (a compile-time constant)."),
        new("PLATFORM", "S", 1, false, "PLATFORM(\"name\")", "-1 when building for that platform (a compile-time constant)."),
        new("TAB", "N", 1, false, "TAB(column)", "PRINT only: moves to a column."),
        new("SPC", "N", 1, false, "SPC(n)", "PRINT only: writes n spaces."),
    ];

    private static readonly Dictionary<string, Builtin> ByName = All.ToDictionary(item => item.Name, StringComparer.OrdinalIgnoreCase);

    public static Builtin? Find(string name, char suffix) =>
        ByName.GetValueOrDefault(suffix == '$' ? name + "$" : suffix == '\0' ? name : "");

    /// <summary>True for a name no variable may take, with or without a suffix.</summary>
    public static bool IsReserved(string name) => ByName.ContainsKey(name) || ByName.ContainsKey(name + "$");
}
