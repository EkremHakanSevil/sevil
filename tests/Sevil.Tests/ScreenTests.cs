using System.Drawing;
using Sevil.Actions.Os;

namespace Sevil.Tests;

public class ScreenTests
{
    [Theory]
    [InlineData("ekrandaki hatayı açıkla", ScreenExplainAction.ScreenJob.Explain)]
    [InlineData("şunu türkçeye çevir", ScreenExplainAction.ScreenJob.Translate)]
    [InlineData("bu sayfayı özetle", ScreenExplainAction.ScreenJob.Summarize)]
    [InlineData("ekranda ne yazıyor", ScreenExplainAction.ScreenJob.Read)]
    public void KindOf(string text, ScreenExplainAction.ScreenJob expected) => Assert.Equal(expected, ScreenExplainAction.KindOf(text));

    [Fact]
    public void Trim_DropsButtonNoise_AndCuts()
    {
        Assert.Equal("Runtime Error!\n42", ScreenReader.Trim("X\nRuntime Error!\nOK\n42", 100));
        Assert.Equal("abcde…", ScreenReader.Trim("abcdefgh", 5));
    }

    [Fact]
    public async Task ReadText_FindsTextInPicture()
    {
        using var bmp = new Bitmap(700, 120);
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.White);
            g.DrawString("The application was unable to start", new Font("Segoe UI", 16), Brushes.Black, 10, 40);
        }
        var text = await ScreenReader.ReadTextAsync(bmp);
        Assert.NotNull(text);   // bu bilgisayarda metin tanıma dili kurulu
        Assert.Contains("application", text, StringComparison.OrdinalIgnoreCase);
    }
}
