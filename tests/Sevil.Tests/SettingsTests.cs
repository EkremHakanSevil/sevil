using Sevil.Actions.Os;
using Sevil.Actions.Platform;

namespace Sevil.Tests;

public class SettingsTextTests
{
    [Theory]
    [InlineData("parlaklığı 70 yap", 50, 70)]
    [InlineData("parlaklığı artır", 50, 70)]
    [InlineData("ekranı biraz karart", 50, 40)]
    [InlineData("parlaklığı en yükseğe çıkar", 50, 100)]
    [InlineData("parlaklığı düşür", 10, 0)]
    [InlineData("ekran parlaklığını biraz aç", 50, 60)]
    [InlineData("parlaklık kaç", 50, null)]
    [InlineData("gözüm yanıyor ekran çok parlak", 50, 30)]
    [InlineData("ekran çok karanlık göremiyorum", 50, 70)]
    public void BrightnessTarget(string text, int current, int? expected) =>
        Assert.Equal(expected, SettingsText.BrightnessTarget(text, current));

    static readonly AudioOutput Speakers = new("1", "Hoparlörler (Realtek(R) Audio)", true);
    static readonly AudioOutput Phones = new("2", "Kulaklık (Kablosuz Stereo)", false);
    static readonly AudioOutput Monitor = new("3", "LG ULTRAGEAR (NVIDIA High Definition Audio)", false);

    [Theory]
    [InlineData("kulaklığa geç", "2")]
    [InlineData("sesi monitöre ver", "3")]
    [InlineData("sesi ultragear'a ver", "3")]
    [InlineData("ses çıkışını değiştir", "2")]
    public void PickOutput(string text, string expectedId) =>
        Assert.Equal(expectedId, SettingsText.PickOutput([Speakers, Phones, Monitor], text)?.Id);

    [Fact]
    public void PickOutput_BackToSpeakers_WhenHeadphonesAreDefault() =>
        Assert.Equal("1", SettingsText.PickOutput([Speakers with { IsDefault = false }, Phones with { IsDefault = true }], "hoparlöre geç")?.Id);

    [Theory]
    [InlineData("bluetooth ayarlarını aç", "ms-settings:bluetooth")]
    [InlineData("ekran ayarlarını aç", "ms-settings:display")]
    [InlineData("wifi ayarlarını aç", "ms-settings:network-wifi")]
    [InlineData("duvar kağıdı ayarlarını aç", "ms-settings:personalization")]
    [InlineData("ayarları aç", "ms-settings:")]
    public void FindPage(string text, string uri) => Assert.Equal(uri, SettingsText.FindPage(text).Uri);
}
