using ClassicMacIde.Core.Platforms.Dos;
using Xunit;

namespace ClassicMacIde.Core.Tests.Dos;

public sealed class DosNativePreviewTests
{
    private static string? RepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "platforms", "dos", "runtime")))
            {
                return directory.FullName;
            }
        }

        return null;
    }

    [Fact]
    public void ParsesHostOutputAndRejectsGarbage()
    {
        var data = new byte[] { (byte)'C', (byte)'M', (byte)'S', (byte)'P', 2, 0, 1, 0, 1, 0, 1, 0 };
        var image = DosNativePreview.ParseOutput(data);
        Assert.Equal((2, 1, 1), (image.Width, image.Height, image.DepthBits));
        Assert.Equal(new byte[] { 1, 0 }, image.Pixels);
        Assert.Throws<InvalidDataException>(() => DosNativePreview.ParseOutput(new byte[12]));
    }

    [Fact]
    public void ConvertsPreviewsToBgra()
    {
        var mono = DosNativePreview.ToBgra32(new NativePreviewImage(2, 1, 1, new byte[] { 1, 0 }));
        Assert.Equal(new byte[] { 255, 255, 255, 255, 0, 0, 0, 255 }, mono);
        var colour = DosNativePreview.ToBgra32(new NativePreviewImage(1, 1, 16, new byte[] { 10, 20, 30, 255 }));
        Assert.Equal(new byte[] { 30, 20, 10, 255 }, colour);
    }

    [Fact]
    public void ParsesColourOutput()
    {
        var data = new byte[] { (byte)'C', (byte)'M', (byte)'S', (byte)'P', 1, 0, 1, 0, 16, 0, 1, 2, 3, 255 };
        var image = DosNativePreview.ParseOutput(data);
        Assert.Equal(new byte[] { 1, 2, 3, 255 }, image.Pixels);
    }

    [Theory]
    [InlineData(8)]
    [InlineData(16)]
    [InlineData(32)]
    public async Task RendersColourDepthsWhenGccIsAvailable(int depth)
    {
        var root = RepositoryRoot();
        var gcc = root is null ? null : DosNativePreview.LocateGcc(new[] { root });
        if (root is null || gcc is null)
        {
            return;
        }

        var image = await DosNativePreview.RenderAsync(new NativePreviewRequest(
            Path.Combine(root, "platforms", "dos", "runtime", "examples", "hercules-lvgl-demo"),
            Path.Combine(root, "platforms", "dos", "runtime"),
            Path.Combine(root, "platforms", "dos", "preview"),
            Path.Combine(Path.GetTempPath(), "cms-native-preview-test"),
            320,
            200,
            gcc,
            depth));
        Assert.Equal((320, 200, depth), (image.Width, image.Height, image.DepthBits));
        Assert.Equal(320 * 200 * 4, image.Pixels.Length);
        Assert.Equal(320 * 200 * 4, DosNativePreview.ToBgra32(image).Length);
    }

    [Fact]
    public async Task RendersTheDemoFormWithRealLvglWhenGccIsAvailable()
    {
        var root = RepositoryRoot();
        var gcc = root is null ? null : DosNativePreview.LocateGcc(new[] { root });
        if (root is null || gcc is null)
        {
            return; // No host C compiler on this machine.
        }

        var cache = Path.Combine(Path.GetTempPath(), "cms-native-preview-test");
        var image = await DosNativePreview.RenderAsync(new NativePreviewRequest(
            Path.Combine(root, "platforms", "dos", "runtime", "examples", "hercules-lvgl-demo"),
            Path.Combine(root, "platforms", "dos", "runtime"),
            Path.Combine(root, "platforms", "dos", "preview"),
            cache,
            720,
            348,
            gcc));
        Assert.Equal((720, 348, 1), (image.Width, image.Height, image.DepthBits));
        Assert.Contains(image.Pixels, p => p != 0);
        Assert.Contains(image.Pixels, p => p == 0);
    }
}
