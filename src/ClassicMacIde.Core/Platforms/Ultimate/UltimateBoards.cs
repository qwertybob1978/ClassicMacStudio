namespace ClassicMacIde.Core.Platforms.Ultimate;

/// <summary>
/// The CPU speed tables of the Ultimate 64 family: the speed index (bits 0 to 3 of <c>$D031</c>) means a different clock
/// on each board. The same two tables are in the shipped runtime header <c>u64_turbo.c</c> (a test compares them).
/// </summary>
public static class UltimateBoards
{
    public const string U64 = "u64";
    public const string Elite2 = "elite2";

    /// <summary>Ultimate 64, Ultimate 64 Elite, Commodore 64 Ultimate: 1 to 48 MHz.</summary>
    public static IReadOnlyList<int> U64Mhz { get; } = [1, 2, 3, 4, 5, 6, 8, 10, 12, 14, 16, 20, 24, 32, 40, 48];

    /// <summary>Ultimate 64 Elite-II: 1 to 64 MHz.</summary>
    public static IReadOnlyList<int> Elite2Mhz { get; } = [1, 2, 3, 4, 6, 8, 10, 12, 14, 16, 20, 24, 32, 40, 48, 64];

    public static IReadOnlyList<string> BoardIds { get; } = [U64, Elite2];

    /// <summary>The board of a hardware profile id (<c>c64u-elite2</c> is the Elite-II, everything else the U64 table).</summary>
    public static string BoardOfProfile(string? profileId) => profileId == PlatformFamily.UltimateElite2 ? Elite2 : U64;

    public static IReadOnlyList<int> Table(string board) => board == Elite2 ? Elite2Mhz : U64Mhz;

    /// <summary>Clock in MHz of a speed index (0 to 15) on a board.</summary>
    public static int Mhz(string board, int index) => Table(board)[Math.Clamp(index, 0, 15)];

    /// <summary>The index of the fastest speed that is at most <paramref name="mhz"/>; below 1 MHz gives 0.</summary>
    public static int IndexFor(string board, int mhz)
    {
        var table = Table(board);
        var best = 0;
        for (var i = 0; i < table.Count; i++)
        {
            if (table[i] <= mhz)
            {
                best = i;
            }
        }

        return best;
    }

    /// <summary>The 24-bit REU address of an offset in a 64 KB bank (the helper of <c>u64_reu.h</c>).</summary>
    public static uint ReuAddress24(byte bank, ushort offset) => ((uint)bank << 16) | offset;
}
