using System.Globalization;
using System.Text;

namespace ClassicMacIde.Core;

/// <summary>
/// Generates the Timer component: an <c>OnTimer</c> event driven by
/// <c>TickCount()</c> (60 ticks per second) from the application event loop.
/// </summary>
public sealed class MacTimerComponentCodeGenerator : MacNonVisualComponentCodeGenerator
{
    public override string ComponentTypeId => "timer";

    /// <summary>Converts milliseconds to ticks (rounded up, at least one).</summary>
    public static long MillisecondsToTicks(long milliseconds) =>
        Math.Max(1, ((milliseconds * 60) + 999) / 1000);

    private static bool StartsEnabled(MacNonVisualComponentCodeGenerationContext context) =>
        !bool.TryParse(context.Component.Properties.GetValueOrDefault("enabled"), out var enabled) || enabled;

    /// <summary>
    /// Emits the timer's state variables. Called near the top of the C file
    /// because the event loop uses them before component sources are emitted.
    /// </summary>
    internal static void AppendState(
        StringBuilder source,
        DesignerNonVisualComponent component,
        int componentIndex)
    {
        var ticks = MillisecondsToTicks(long.Parse(
            component.Properties.GetValueOrDefault("intervalMs") ?? "1000",
            CultureInfo.InvariantCulture));
        source.AppendLine($"static int gMacStudioTimerEnabled{componentIndex} = 0;");
        source.AppendLine($"static unsigned long gMacStudioTimerInterval{componentIndex} = {ticks};");
        source.AppendLine($"static unsigned long gMacStudioTimerNext{componentIndex} = 0;");
    }

    public override void AppendHeaderDeclarations(
        StringBuilder source,
        MacNonVisualComponentCodeGenerationContext context)
    {
        var id = context.Component.Id;
        source.AppendLine($"/** Starts timer '{id}'; the next OnTimer fires one interval from now. */");
        source.AppendLine($"void MacStudioTimerStart{id}(void);");
        source.AppendLine($"/** Stops timer '{id}'. */");
        source.AppendLine($"void MacStudioTimerStop{id}(void);");
        source.AppendLine($"/** Changes the interval of timer '{id}' in milliseconds (resolution 1/60 s). */");
        source.AppendLine($"void MacStudioTimerSetInterval{id}(long milliseconds);");
        source.AppendLine();
    }

    public override void AppendSource(
        StringBuilder source,
        MacNonVisualComponentCodeGenerationContext context)
    {
        var id = context.Component.Id;
        var i = context.ComponentIndex;
        source.AppendLine($"void MacStudioTimerStart{id}(void)");
        source.AppendLine("{");
        source.AppendLine($"    gMacStudioTimerEnabled{i} = 1;");
        source.AppendLine($"    gMacStudioTimerNext{i} = TickCount() + gMacStudioTimerInterval{i};");
        source.AppendLine("}");
        source.AppendLine();
        source.AppendLine($"void MacStudioTimerStop{id}(void)");
        source.AppendLine("{");
        source.AppendLine($"    gMacStudioTimerEnabled{i} = 0;");
        source.AppendLine("}");
        source.AppendLine();
        source.AppendLine($"void MacStudioTimerSetInterval{id}(long milliseconds)");
        source.AppendLine("{");
        source.AppendLine("    long ticks;");
        source.AppendLine("    if (milliseconds < 1)");
        source.AppendLine("        milliseconds = 1;");
        source.AppendLine("    ticks = (milliseconds * 60 + 999) / 1000;");
        source.AppendLine("    if (ticks < 1)");
        source.AppendLine("        ticks = 1;");
        source.AppendLine($"    gMacStudioTimerInterval{i} = (unsigned long)ticks;");
        source.AppendLine($"    if (gMacStudioTimerEnabled{i})");
        source.AppendLine($"        gMacStudioTimerNext{i} = TickCount() + gMacStudioTimerInterval{i};");
        source.AppendLine("}");
        source.AppendLine();
    }

    public override void AppendInitialization(
        StringBuilder source,
        MacNonVisualComponentCodeGenerationContext context)
    {
        if (StartsEnabled(context))
        {
            source.AppendLine($"    MacStudioTimerStart{context.Component.Id}();");
        }
    }

    public override void AppendEventLoopHandling(
        StringBuilder source,
        MacNonVisualComponentCodeGenerationContext context)
    {
        var i = context.ComponentIndex;
        source.AppendLine($"        if (gMacStudioTimerEnabled{i} && TickCount() >= gMacStudioTimerNext{i})");
        source.AppendLine("        {");
        source.AppendLine("            unsigned long timerNow = TickCount();");
        source.AppendLine($"            gMacStudioTimerNext{i} += gMacStudioTimerInterval{i};");
        source.AppendLine($"            if (gMacStudioTimerNext{i} <= timerNow)");
        source.AppendLine($"                gMacStudioTimerNext{i} = timerNow + gMacStudioTimerInterval{i};");
        source.AppendLine($"            DispatchNonVisualComponentEvent(dialog, {i}, 1);");
        source.AppendLine("        }");
    }
}
