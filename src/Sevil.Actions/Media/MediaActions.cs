using Sevil.Actions.Apps;
using Sevil.Actions.Platform;
using Sevil.Core.Slots;

namespace Sevil.Actions.Media;

public sealed class PlayMusicAction(Func<Task<AppCatalog>> catalog) : ISevilAction
{
    public string Intent => "music.play";
    public bool NeedsConfirmation => false;

    public async Task<ActionResult> RunAsync(ActionRequest r, CancellationToken ct)
    {
        var hasSpotify = (await catalog()).Find("spotify") is not null;
        if (r.Remainder.Length == 0)
        {
            if (hasSpotify) { Shell.Open("spotify:"); await Task.Delay(1500, ct); Native.PressKey(Native.VK_MEDIA_PLAY_PAUSE); }
            return ActionResult.Done("Müzik çalınıyor.");
        }
        if (!hasSpotify)
        {
            Shell.Open("https://open.spotify.com/search/" + Uri.EscapeDataString(r.Remainder));
            return ActionResult.Done($"Spotify yüklü değil; web'de aranıyor: {r.Remainder}");
        }
        var played = await SpotifyPlayer.SearchAndPlayAsync(r.Remainder, ct);
        return played is null
            ? ActionResult.Done($"Spotify'da aradım ama çalamadım: {r.Remainder}")
            : ActionResult.Done($"{played} çalınıyor.");
    }
}

public sealed class MediaKeyAction(string intent, byte key, string message) : ISevilAction
{
    public string Intent => intent;
    public bool NeedsConfirmation => false;

    public Task<ActionResult> RunAsync(ActionRequest r, CancellationToken ct)
    {
        Native.PressKey(key);
        return Task.FromResult(ActionResult.Done(message));
    }

    public static IEnumerable<ISevilAction> All() =>
    [
        new MediaKeyAction("media.pause", Native.VK_MEDIA_PLAY_PAUSE, "Oynat/duraklat."),
        new MediaKeyAction("media.next", Native.VK_MEDIA_NEXT, "Sonraki şarkı."),
        new MediaKeyAction("media.previous", Native.VK_MEDIA_PREV, "Önceki şarkı."),
    ];
}

public sealed class VolumeAction(string intent) : ISevilAction
{
    public string Intent => intent;
    public bool NeedsConfirmation => false;

    public Task<ActionResult> RunAsync(ActionRequest r, CancellationToken ct)
    {
        switch (intent)
        {
            case "volume.mute":
                AudioEndpoint.SetMute(true);
                return Done("Ses kapatıldı.");
            case "volume.set":
                if (!NumberParser.TryParse(r.Text, out var n)) return Task.FromResult(ActionResult.Fail("Sesi kaça ayarlayayım?"));
                n = Math.Clamp(n, 0, 100);
                AudioEndpoint.SetLevel(n / 100f);
                return Done($"Ses %{n}.");
            default:
                var step = intent == "volume.up" ? 0.1f : -0.1f;
                var level = Math.Clamp(AudioEndpoint.GetLevel() + step, 0f, 1f);
                AudioEndpoint.SetLevel(level);
                return Done($"Ses %{Math.Round(level * 100)}.");
        }
    }

    static Task<ActionResult> Done(string m) => Task.FromResult(ActionResult.Done(m));

    public static IEnumerable<ISevilAction> All() =>
        new[] { "volume.up", "volume.down", "volume.mute", "volume.set" }.Select(i => (ISevilAction)new VolumeAction(i));
}
