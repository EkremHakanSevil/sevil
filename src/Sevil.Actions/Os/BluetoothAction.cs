using Sevil.Actions.Platform;
using Sevil.Core.Text;

namespace Sevil.Actions.Os;

/// <summary>"airpodsumu bağla" / "kulaklığın bağlantısını kes": eşleştirilmiş Bluetooth ses aygıtını bağlar ya da ayırır.</summary>
public sealed class BluetoothAction(bool connect) : ISevilAction
{
    static readonly HashSet<string> Generic = ["kulaklik", "kulakligi", "kulakligimi", "kulakliklar", "kulakliklarimi", "hoparlor", "hoparloru",
        "bluetooth", "bluetoothu", "cihaz", "cihazi", "cihazimi", "aygit", "benim", "bilgisayara", "pcye", "laptopa"];

    public string Intent => connect ? "bluetooth.connect" : "bluetooth.disconnect";
    public bool NeedsConfirmation => false;

    public async Task<ActionResult> RunAsync(ActionRequest r, CancellationToken ct)
    {
        var devices = await Task.Run(BluetoothAudio.List, ct);
        if (devices.Count == 0)
            return ActionResult.Fail("Eşleştirilmiş bir Bluetooth kulaklık ya da hoparlör bulamadım. Bir kez Ayarlar > Bluetooth'tan eşleştir; sonra ben bağlarım. Tıkla, ayarları aç.");
        var device = Pick(devices, r.Remainder);
        if (device is null)
            return ActionResult.Fail($"\"{r.Remainder}\" adında bir Bluetooth ses aygıtı bulamadım. Eşleşmiş olanlar: {string.Join(", ", devices.Select(d => d.Name))}.");
        if (connect && device.Connected) return ActionResult.Done($"{device.Name} zaten bağlı.");
        if (!connect && !device.Connected) return ActionResult.Done($"{device.Name} zaten bağlı değil.");

        if (!await Task.Run(() => BluetoothAudio.Send(device.Name, connect), ct))
            return ActionResult.Fail($"{device.Name} için istek gönderilemedi.");
        for (int i = 0; i < 20; i++)   // en fazla ~8 sn bağlanmasını bekle
        {
            await Task.Delay(400, ct);
            var now = (await Task.Run(BluetoothAudio.List, ct)).FirstOrDefault(d => d.Name == device.Name);
            if (now is not null && now.Connected == connect)
                return ActionResult.Done(connect ? $"{device.Name} bağlandı." : $"{device.Name} bağlantısı kesildi.");
        }
        return connect
            ? ActionResult.Fail($"{device.Name} bağlanamadı. Kulaklık kutusundan çıkmış ve yakında mı? Başka bir cihaza bağlıysa oradan ayırmak gerekebilir.")
            : ActionResult.Done($"{device.Name} için ayırma isteği gönderildi.");
    }

    /// <summary>Söylenen ada en uygun aygıt. Ad yoksa ya da "kulaklık" gibi genel bir sözse ve tek aygıt varsa o.</summary>
    public static BtAudioDevice? Pick(IReadOnlyList<BtAudioDevice> devices, string said)
    {
        var words = TextNormalizer.Key(said).Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => !Generic.Contains(w)).ToList();
        if (words.Count == 0) return devices.Count == 1 ? devices[0] : devices.FirstOrDefault(d => d.Connected) ?? devices[0];
        return devices
            .Select(d => (d, score: TextNormalizer.Key(d.Name).Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(x => x.Length >= 3)
                .Count(x => words.Any(w => w.Length >= 3 && (w.StartsWith(x, StringComparison.Ordinal) || x.StartsWith(w, StringComparison.Ordinal))))))
            .Where(t => t.score > 0).OrderByDescending(t => t.score).Select(t => t.d).FirstOrDefault();
    }
}
