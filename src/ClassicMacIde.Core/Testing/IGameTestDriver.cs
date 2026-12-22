namespace ClassicMacIde.Core.Testing;

/// <summary>What a driver reports after it played the first steps of a script.</summary>
/// <param name="State">The game's observable state (the key=value lines of its test_dump).</param>
/// <param name="Ending">The id of the ending reached, or "none" while the game was still running.</param>
/// <param name="ScreenText">The text rows on the screen, trimmed.</param>
/// <param name="Frames">Frames the game presented.</param>
/// <param name="Endings">The game's ending table.</param>
public sealed record GameTestSnapshot(
    IReadOnlyDictionary<string, string> State,
    string Ending,
    IReadOnlyList<string> ScreenText,
    long Frames,
    IReadOnlyList<string> Endings);

/// <summary>
/// Feeds a script's inputs to a running game and reads its state back. <see cref="HostGameTestDriver"/> does this with the
/// portable game compiled for the host (retro_gfx_host.c). An emulator driver has to: boot the game's disk or image,
/// inject the keys, joystick or mouse events frame by frame (the emulator's own input injection), stop after the last
/// step, then read the same state back, for example by reading the game's test table from memory (its address comes
/// from the map file) or by an agent that prints the dump over the serial line.
/// </summary>
public interface IGameTestDriver
{
    string Name { get; }

    /// <summary>Whether this driver can play the script (a host driver has no mouse).</summary>
    bool CanRun(GameTestScript script, out string reason);

    /// <summary>Plays the first <paramref name="stepCount"/> top-level steps of the script on a fresh game and reports the state.</summary>
    GameTestSnapshot Play(GameTestScript script, int stepCount);
}
