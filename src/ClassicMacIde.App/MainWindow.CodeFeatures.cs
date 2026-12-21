using System.IO;
using System.Windows.Threading;
using ClassicMacIde.Core;
using ICSharpCode.AvalonEdit.Folding;
using ICSharpCode.AvalonEdit.Indentation.CSharp;
using ICSharpCode.AvalonEdit.Search;

namespace ClassicMacIde.App;

/// <summary>C/C++ editor features: folding, find/replace, indentation, current line.</summary>
public partial class MainWindow
{
    private FoldingManager? _foldingManager;
    private DispatcherTimer? _foldingTimer;

    private void InitializeCodeEditorFeatures()
    {
        CodeEditor.Options.HighlightCurrentLine = true;
        CodeEditor.Options.EnableHyperlinks = false;
        CodeEditor.Options.ConvertTabsToSpaces = true;
        CodeEditor.Options.IndentationSize = 4;
        CodeEditor.TextArea.IndentationStrategy =
            new CSharpIndentationStrategy(CodeEditor.Options);
        SearchPanel.Install(CodeEditor);

        _foldingManager = FoldingManager.Install(CodeEditor.TextArea);
        _foldingTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _foldingTimer.Tick += (_, _) =>
        {
            _foldingTimer.Stop();
            UpdateFoldings();
        };
        CodeEditor.TextChanged += (_, _) =>
        {
            _foldingTimer.Stop();
            _foldingTimer.Start();
        };
    }

    private void UpdateFoldings()
    {
        if (_foldingManager is null)
        {
            return;
        }

        var extension = _openCodeFilePath is null
            ? string.Empty
            : Path.GetExtension(_openCodeFilePath).ToLowerInvariant();
        if (extension is not (".c" or ".h" or ".r" or ".cpp" or ".hpp" or ".cc" or ".cs"))
        {
            _foldingManager.UpdateFoldings([], -1);
            return;
        }

        var folds = CCodeFolding.Find(CodeEditor.Text)
            .Select(region => new NewFolding(region.Start, region.End) { Name = region.Title });
        _foldingManager.UpdateFoldings(folds, -1);
    }
}
