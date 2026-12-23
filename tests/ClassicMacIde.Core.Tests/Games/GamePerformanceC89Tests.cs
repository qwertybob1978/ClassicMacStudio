using System.Globalization;
using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.Core.Tests.Games;

public sealed class GamePerformanceC89Tests
{
    [GameHostFact]
    public void DirtyRunsCoverExactlyTheTouchedCells()
    {
        var files = new Dictionary<string, string>
        {
            ["main.c"] = """
                #include <assert.h>
                #include <stdio.h>
                #include "retro_gfx.h"
                #include "retro_gfx_dirty.h"

                static unsigned char seen[RETRO_GFX_ROWS][DIRTY_COLS];
                static unsigned char expected[RETRO_GFX_ROWS][DIRTY_COLS];
                static int calls;

                static void record(short left, short top, short right, short bottom)
                {
                    short x, y;
                    assert(left >= 0 && right <= DIRTY_COLS && left < right);
                    assert(top >= 0 && bottom <= RETRO_GFX_ROWS && top < bottom);
                    ++calls;
                    for (y = top; y < bottom; ++y)
                        for (x = left; x < right; ++x) ++seen[y][x];
                }

                int main(void)
                {
                    int x, y;
                    dirty_rect(-2, -3, 16, 8);
                    dirty_cell(3, 0);
                    dirty_cell(DIRTY_COLS - 1, RETRO_GFX_ROWS - 1);
                    dirty_rect(DIRTY_COLS * 8, 0, DIRTY_COLS * 8 + 4, 20);
                    for (y = 0; y < 2; ++y)
                        for (x = 0; x <= 2; ++x) expected[y][x] = 1;
                    expected[0][3] = 1;
                    expected[RETRO_GFX_ROWS - 1][DIRTY_COLS - 1] = 1;
                    dirty_flush(record);
                    assert(calls == 3 && memcmp(seen, expected, sizeof seen) == 0);
                    dirty_flush(record);
                    assert(calls == 3);

                    calls = 0;
                    memset(seen, 0, sizeof seen);
                    memset(expected, 1, sizeof expected);
                    dirty_rect(0, 0, DIRTY_COLS * 8 - 1, RETRO_GFX_HEIGHT - 1);
                    dirty_flush(record);
                    assert(calls == 1 && memcmp(seen, expected, sizeof seen) == 0);
                    puts("ok");
                    return 0;
                }
                """,
        };
        EditorC89.AddRuntime(files, "retro_gfx.h", "retro_gfx_dirty.h");
        Assert.Equal(["ok"], EditorC89.Run(files, ""));
        Assert.Equal(["ok"], EditorC89.Run(files, "", "-DDIRTY_COLS=40"));
    }

    [GameHostFact]
    public void MeshTablesMatchArithmetic()
    {
        var sine = Enumerable.Range(0, 256).Select(i =>
            Math.Round(256 * Math.Sin(i * (Math.PI / 128))).ToString(CultureInfo.InvariantCulture));
        var files = new Dictionary<string, string>
        {
            ["sine_reference.h"] = "static const short sine_reference[256] = {" + string.Join(", ", sine) + "};",
            ["retro_mesh_tables.c"] = MeshExporters.TablesToC(),
            ["main.c"] = """
                #include <assert.h>
                #include <stdio.h>
                #include "sine_reference.h"
                #include "retro_mesh_impl.h"

                void retro_gfx_line(short x, short y, short a, short b, unsigned char c)
                { (void)x; (void)y; (void)a; (void)b; (void)c; }
                void retro_gfx_fill(short x, short y, short w, short h, unsigned char c)
                { (void)x; (void)y; (void)w; (void)h; (void)c; }

                int main(void)
                {
                    static const long wide[] = {65535L, 65536L, 1000000L, 2147483647L, -2147483647L - 1L};
                    static const long coordinates[] = {-65536L, -65535L, -257L, -1L, 0L, 255L, 256L, 65535L, 65536L};
                    int a, b;
                    unsigned int i;
                    long n;
                    for (a = 0; a < 256; ++a) {
                        assert(retro_mesh_sine[a] == sine_reference[a]);
                        for (b = 0; b < 256; ++b)
                            assert(multiply_bytes((unsigned char)a, (unsigned char)b) == (unsigned)a * (unsigned)b);
                        for (i = 0; i < sizeof coordinates / sizeof coordinates[0]; ++i) {
                            n = coordinates[i];
                            assert(rotate_product(n, retro_mesh_sine[a]) == n * retro_mesh_sine[a]);
                        }
                    }
                    for (b = 1; b <= 4000; ++b) {
                        for (n = -512L; n <= 512L; ++n)
                            assert(divide(n, b) == n / b);
                        for (i = 0; i < sizeof wide / sizeof wide[0]; ++i)
                            assert(divide(wide[i], b) == wide[i] / b);
                    }
                    puts("ok");
                    return 0;
                }
                """,
        };
        EditorC89.AddRuntime(files, "retro_gfx.h", "retro_mesh.h");
        files.Add("retro_mesh_impl.h", EditorAssetExport.RuntimeFile("retro_mesh.c"));
        Assert.Equal(["ok"], EditorC89.Run(files, "", "-DRETRO_MESH_QS_TABLE", "-DRETRO_MESH_RECIP_TABLE"));
    }
}
