using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using ClassicMacIde.Core.Help;
using Markdig;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace ClassicMacIde.App;

/// <summary>
/// Shows a help topic as HTML in WebView2: Markdig turns the Markdown (including raw HTML, tables, task lists) into a page,
/// Mermaid (bundled locally) draws <c>```mermaid</c> blocks, images load from the source checkout's docs folder, and the page
/// follows the IDE theme. Clicks on links are sent back to the help window, which resolves them against the help index.
/// When the WebView2 runtime is missing, <see cref="InitializeAsync"/> returns false and the window keeps the plain viewer.
/// </summary>
internal sealed class HelpHtmlView
{
    private const string MermaidHost = "mermaid.classicstudio.local";
    private const string DocsHost = "docs.classicstudio.local";

    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().UseAdvancedExtensions().Build();

    private readonly WebView2 _browser;
    private readonly Action<string> _linkClicked;
    private bool _ready;

    public HelpHtmlView(WebView2 browser, Action<string> linkClicked)
    {
        _browser = browser;
        _linkClicked = linkClicked;
    }

    public bool IsReady => _ready;

    /// <summary>The number of diagrams the last page drew and the errors of those that failed (null while rendering).</summary>
    public async Task<(int Diagrams, IReadOnlyList<string> Errors)?> MermaidResultAsync()
    {
        if (!_ready)
        {
            return null;
        }

        var json = await _browser.ExecuteScriptAsync("JSON.stringify(window.helpMermaid && window.helpMermaid.done ? window.helpMermaid : null)");
        var text = System.Text.Json.JsonSerializer.Deserialize<string>(json);
        if (text is null or "null")
        {
            return null;
        }

        using var document = System.Text.Json.JsonDocument.Parse(text);
        var root = document.RootElement;
        return (root.GetProperty("count").GetInt32(), root.GetProperty("errors").EnumerateArray().Select(e => e.GetString() ?? string.Empty).ToList());
    }

    public async Task<bool> InitializeAsync()
    {
        try
        {
            var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClassicStudio", "WebView2");
            var environment = await CoreWebView2Environment.CreateAsync(null, data);
            await _browser.EnsureCoreWebView2Async(environment);
            var core = _browser.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled = true;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.SetVirtualHostNameToFolderMapping(MermaidHost, ExtractMermaid(), CoreWebView2HostResourceAccessKind.Allow);
            if (FindDocsRoot() is { } root)
            {
                core.SetVirtualHostNameToFolderMapping(DocsHost, root, CoreWebView2HostResourceAccessKind.Allow);
            }

            core.WebMessageReceived += (_, e) =>
            {
                var href = e.TryGetWebMessageAsString();
                if (!string.IsNullOrEmpty(href))
                {
                    _linkClicked(href);
                }
            };
            core.NavigationStarting += (_, e) =>
            {
                // The page is loaded from a string; any other navigation (a link that slipped through) is not ours to follow.
                if (e.Uri.StartsWith("http", StringComparison.OrdinalIgnoreCase) && !e.Uri.Contains(".classicstudio.local", StringComparison.Ordinal))
                {
                    e.Cancel = true;
                }
            };
            _ready = true;
            return true;
        }
        catch (Exception error) when (error is WebView2RuntimeNotFoundException or InvalidOperationException or IOException
                                          or System.Runtime.InteropServices.COMException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Shows <paramref name="markdown"/> (the text of one topic) in the page.</summary>
    public void Show(string markdown, string sourceId)
    {
        if (!_ready)
        {
            return;
        }

        var body = Markdown.ToHtml(markdown, Pipeline);
        body = RewriteImages(body);
        _browser.CoreWebView2.NavigateToString(Page(body, sourceId));
    }

    private static string RewriteImages(string html) =>
        Regex.Replace(html, "(<img\\b[^>]*?\\bsrc=\")([^\"]+)(\")", match =>
        {
            var source = match.Groups[2].Value;
            if (Regex.IsMatch(source, "^[a-z][a-z0-9+.-]*:", RegexOptions.IgnoreCase) || source.StartsWith("//", StringComparison.Ordinal))
            {
                return match.Value;
            }

            var path = Regex.Replace(source.Replace('\\', '/'), @"^(\./|\.\./)+", string.Empty);
            path = path.StartsWith("docs/", StringComparison.OrdinalIgnoreCase) ? path : "docs/" + path;
            return match.Groups[1].Value + "https://" + DocsHost + "/" + path + match.Groups[3].Value;
        });

    private static string ExtractMermaid()
    {
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClassicStudio", "help-cache");
        Directory.CreateDirectory(folder);
        var target = Path.Combine(folder, "mermaid.min.js");
        var assembly = Assembly.GetExecutingAssembly();
        using var stream = assembly.GetManifestResourceStream("Mermaid/mermaid.min.js")
            ?? throw new InvalidOperationException("mermaid.min.js is not embedded.");
        if (!File.Exists(target) || new FileInfo(target).Length != stream.Length)
        {
            using var output = File.Create(target);
            stream.CopyTo(output);
        }

        return folder;
    }

    /// <summary>The checkout (or install) folder that holds <c>docs/images</c>, or null when the images are not available.</summary>
    private static string? FindDocsRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "docs", "images")))
            {
                return directory.FullName;
            }
        }

        return null;
    }

    private static string Css(string name, string resource, string fallback) =>
        $"--{name}:{(Application.Current.TryFindResource(resource) is SolidColorBrush brush ? Hex(brush.Color) : fallback)};";

    private static string Hex(Color color) => $"#{color.R:x2}{color.G:x2}{color.B:x2}";

    private static string Page(string body, string sourceId)
    {
        var dark = ThemeManager.Current.IsDark;
        var variables = Css("bg", "Theme.Window", dark ? "#1e1f22" : "#ffffff") + Css("fg", "Theme.WindowText", dark ? "#dddddd" : "#1f2328") +
            Css("muted", "Theme.MutedText", "#808080") + Css("accent", "Theme.Accent", "#2f6fb5") +
            Css("surface", "Theme.Surface", dark ? "#2b2d30" : "#f3f3f3") + Css("border", "Theme.SurfaceBorder", dark ? "#43454a" : "#d0d0d0");
        return $$"""
            <!DOCTYPE html>
            <html data-theme="{{(dark ? "dark" : "light")}}" data-source="{{sourceId}}"><head><meta charset="utf-8">
            <style>
              :root { {{variables}} }
              html, body { margin: 0; background: var(--bg); color: var(--fg); }
              body { font: 14px/1.55 "Segoe UI", sans-serif; padding: 12px 22px 40px; }
              h1, h2, h3, h4 { margin: 1.2em 0 .5em; line-height: 1.25; }
              h2 { border-bottom: 1px solid var(--border); padding-bottom: .2em; }
              a { color: var(--accent); }
              code { font: 12.5px Consolas, monospace; background: var(--surface); padding: .1em .3em; border-radius: 3px; }
              pre { background: var(--surface); padding: 10px 12px; overflow: auto; border-radius: 4px; border: 1px solid var(--border); }
              pre code { background: none; padding: 0; }
              table { border-collapse: collapse; margin: .8em 0; }
              th, td { border: 1px solid var(--border); padding: 4px 9px; vertical-align: top; }
              th { background: var(--surface); }
              blockquote { margin: .8em 0; padding: .2em 1em; border-left: 4px solid var(--border); color: var(--muted); }
              img { max-width: 100%; height: auto; }
              hr { border: 0; border-top: 1px solid var(--border); }
              .mermaid { margin: 1em 0; overflow: auto; text-align: center; }
              .mermaid svg { max-width: 100%; height: auto; }
              .mermaid-error { color: #d1242f; white-space: pre-wrap; font-family: Consolas, monospace; text-align: left; }
            </style></head><body>
            {{body}}
            <script src="https://{{MermaidHost}}/mermaid.min.js"></script>
            <script>
              document.addEventListener('click', event => {
                const link = event.target instanceof Element ? event.target.closest('a') : null;
                if (link) {
                  event.preventDefault();
                  const href = link.getAttribute('href');
                  if (href) window.chrome.webview.postMessage(href);
                }
              }, true);
              window.helpMermaid = { done: false, count: 0, errors: [] };
              (async () => {
                const diagrams = [];
                // Markdig's diagram extension turns a mermaid fence into <pre class="mermaid">; a plain fence is <pre><code>.
                for (const code of document.querySelectorAll('pre.mermaid, pre > code.language-mermaid')) {
                  const diagram = document.createElement('div');
                  diagram.className = 'mermaid';
                  diagram.textContent = code.textContent;
                  (code.closest('pre') || code).replaceWith(diagram);
                }
                for (const diagram of document.querySelectorAll('div.mermaid')) {
                  diagram.dataset.source = diagram.textContent;
                  diagrams.push(diagram);
                }
                const errors = [];
                if (diagrams.length > 0 && window.mermaid) {
                  const dark = document.documentElement.dataset.theme === 'dark';
                  mermaid.initialize({ startOnLoad: false, securityLevel: 'strict', theme: dark ? 'dark' : 'default' });
                  let index = 0;
                  for (const diagram of diagrams) {
                    index++;
                    const source = diagram.dataset.source;
                    try {
                      const { svg } = await mermaid.render('help-mermaid-' + index + '-' + Date.now(), source);
                      diagram.innerHTML = svg;
                    } catch (error) {
                      const message = (error && (error.message || error.str)) || String(error);
                      errors.push('diagram ' + index + ': ' + message);
                      diagram.innerHTML = '';
                      const pre = document.createElement('pre');
                      pre.className = 'mermaid-error';
                      pre.textContent = 'Diagram error: ' + message + '\n\n' + source;
                      diagram.appendChild(pre);
                    }
                  }
                } else if (diagrams.length > 0) {
                  errors.push('the Mermaid library did not load');
                }
                window.helpMermaid = { done: true, count: diagrams.length, errors };
              })();
            </script></body></html>
            """;
    }
}
