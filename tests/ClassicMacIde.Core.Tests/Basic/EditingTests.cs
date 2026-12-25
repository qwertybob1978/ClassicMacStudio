using ClassicMacIde.Core.Basic;

namespace ClassicMacIde.Core.Tests.Basic;

/// <summary>Completion, outline and RENUM of the code editor.</summary>
public sealed class EditingTests
{
    private const string Program =
        "DIM SHARED total, names$(3, 4)\nWINDOW main, \"T\", 0, 0, 20, 5\n  BUTTON addBtn, \"Add\", 1, 1\nEND WINDOW\n" +
        "again:\nSUB AddUp\n  total = total + 1 ' SUB not\nEND SUB\n";

    [Fact]
    public void OutlineListsWindowsLabelsAndProcedures()
    {
        Assert.Equal(
            [new BasicOutlineItem("WINDOW", "main", 2), new BasicOutlineItem("LABEL", "again", 5), new BasicOutlineItem("SUB", "AddUp", 6)],
            BasicEditing.Outline(Program));
    }

    [Theory]
    [InlineData("to", "total")]
    [InlineData("nam", "names$")]
    [InlineData("addB", "addBtn")]
    [InlineData("MSG", "MSGBOX")]
    [InlineData("INPUTB", "INPUTBOX$")]
    public void CompletesNamesAndWords(string typed, string expected)
    {
        var suggestions = BasicEditing.Complete(Program + typed, Program.Length + typed.Length, out var start);

        Assert.Equal(Program.Length, start);
        Assert.Contains(suggestions, item => item.Text == expected);
    }

    [Fact]
    public void CompletesPropertiesAfterAControlAndNothingInStringsOrComments()
    {
        var text = Program + "addBtn.EN";

        Assert.Equal(["ENABLED"], BasicEditing.Complete(text, text.Length, out _).Select(item => item.Text));
        Assert.Empty(BasicEditing.Complete("PRINT \"to", 9, out _));
        Assert.Empty(BasicEditing.Complete("' to", 4, out _));
    }

    [Fact]
    public void RenumberKeepsReferencesAndNumbersEachScopeOnItsOwn()
    {
        const string source = "5 GOTO 7\r\n7 IF 1 THEN 5 ELSE GOSUB 100: PRINT \"GOTO 5\" ' GOTO 7\r\n100 RETURN\r\n" +
                              "SUB s\r\n3 GOTO 3\r\n8 ON 1 GOTO 3, 8\r\nEND SUB\r\n";

        Assert.Equal(
            "10 GOTO 20\r\n20 IF 1 THEN 10 ELSE GOSUB 30: PRINT \"GOTO 5\" ' GOTO 7\r\n30 RETURN\r\n" +
            "SUB s\r\n10 GOTO 10\r\n20 ON 1 GOTO 10, 20\r\nEND SUB\r\n",
            BasicEditing.Renumber(source));
    }
}
