<p align="center"><img src="assets/icon.svg" width="110" alt="S.E.V.I.L simgesi"></p>

<h1 align="center">S.E.V.I.L</h1>

<p align="center">Windows için tamamen yerel çalışan, Türkçe anlayan küçük masaüstü asistanı.<br>
Kısayola bas, ne istediğini yaz; S.E.V.I.L anlar ve yapar.</p>

<p align="center"><img src="docs/ekran/05_cift.png" width="620" alt="İki komutlu istek"></p>

*English summary below.*

## Ne yapıyor?

Atadığın tuşa (varsayılan **Ctrl+Alt+J**) basınca ekranın altında küçük bir kutu açılır. İsteğini günlük dille yazarsın:

| Yazdığın | S.E.V.I.L'in yaptığı |
|---|---|
| `vatsapı ac` | WhatsApp'ı açar |
| `spotfydan tarkan çal` | Spotify'da Tarkan'ı arar |
| `not defterini kapat` | Not Defteri penceresini kapatır |
| `discordu kaldır` | Önce sorar, onaylarsan Discord'un kaldırıcısını açar |
| `sesi yüzde 30 yap` | Sistem sesini %30'a ayarlar |
| `googleda istanbul hava durumu ara` | Google'da arar |
| `indirilenleri aç` | İndirilenler klasörünü açar |
| `10 dakika sonra haber ver` | Zamanlayıcı kurar |
| `notepadi aç sonra saat kaç` | İkisini sırayla yapar |

Yazım hatalarını, Türkçe karaktersiz yazmayı (`kaldir`, `sarki`) ve farklı söyleyişleri (`spotify'ı açar mısın`, `şu spotify'ı başlat`) anlar. İnternet gerekmez; yazdıkların bilgisayardan çıkmaz.

<p align="center">
  <img src="docs/ekran/03_onay.png" width="410" alt="Onay sorusu">
  <img src="docs/ekran/04_secenek.png" width="410" alt="Seçenek sorusu">
</p>

## Nasıl anlıyor?

Düz kalıp eşleştirme (if-else) değil; küçük bir yapay zeka modeli ve üstünde bu proje için eğitilmiş bir karar katmanı:

```mermaid
flowchart LR
    A["vatsapı ac"] --> B["Metin temizleme<br/>küçük harf, noktalama"]
    B --> C["Anlam vektörü<br/>multilingual-e5-small, 384 boyut"]
    B --> D["Harf parçaları<br/>2-4 harf, 2048 boyut"]
    C --> E["Softmax sınıflandırıcı<br/>23 sınıf"]
    D --> E
    E -->|"app.open · %9x"| F["Ayrıntı çıkarma<br/>'whatsapp'"]
    F --> G["Kurulu programlarla<br/>bulanık eşleştirme"]
    G --> H["WhatsApp açılır"]
```

- **Anlam modeli:** [intfloat/multilingual-e5-small](https://huggingface.co/intfloat/multilingual-e5-small) (MIT, 118 MB int8 ONNX). Türkçe biliyor ve cümlenin anlamını sayılara çeviriyor; böylece "mesajlaşma uygulamasını başlat" ile "whatsappı aç" yakın düşüyor. İşlemcide çalışıyor, cümle başına ~7 ms sürüyor.
- **Harf parçaları:** Yazım hatalarında kelimenin parçalarının çoğu aynı kaldığı için `spotfy` ile `spotify` yakın düşüyor.
- **Karar katmanı:** İki özellik birleştirilip ölçekleniyor ve uygulama içinde birkaç saniyede eğitilen softmax regresyondan geçiyor. 22 komut ve bir "komut değil" sınıfı için ~1050 örnek cümle, her biri için yazım hatalı varyantlar otomatik üretiliyor.
- **Ayrıntılar:** Program adları Başlat menüsü ve kayıt defteri taranarak bulunuyor. `vs code` → Visual Studio Code, `notepad` → Not Defteri gibi eş adlar tanımlı.

### Doğruluk

Eğitimde hiç görülmemiş, ayrı yazılmış 198 test cümlesinde (üçte biri yazım hatalı):

| | |
|---|---|
| Komut doğruluğu | **%96,5** (191/198) |
| Varsayılan eşikte (0,60) sorulmadan yapılan | %93,9; bunların doğruluğu %98,9 |
| İstek süresi | ~50-300 ms (program kapatma beklemesi hariç) |
| Açılışta hazırlanma | ilk sefer ~15 sn, sonra ~3 sn |

Test: `tests/Sevil.Tests/AccuracyTests.cs`, veri: `data/test/heldout.json`.

## Kullandıkça öğrenir

- **Emin olmadığında sorar:** En olası 2-3 komutu düğme olarak gösterir. Seçtiğin cevap `ogrenilenler.json`'a eklenir ve model arka planda yeniden eğitilir; aynı cümleyi bir dahaki sefere sormadan yapar.
- **Bilmediğini not eder:** Hiçbir komuta benzemeyen istekler `bilinmeyenler.md`'ye yazılır. Yeni yetenekler bu listeye bakılarak ekleniyor.
- **Takma adlar:** Ayarlardan `dc = discord` gibi kısaltmalar tanımlanabilir.

<p align="center"><img src="docs/ekran/06_bilinmiyor.png" width="560" alt="Bilinmeyen istek"></p>

## Güvenlik

- Program kaldırma, kapatma, yeniden başlatma ve uyku **her seferinde onay ister**; odak "Hayır" düğmesindedir, yani yanlışlıkla Enter'a basmak bir şey kaldırmaz. Program bulunamazsa hiç sormadan "bulamadım" der.
- Yazdığın metin hiçbir zaman komut satırında çalıştırılmaz. Sadece kodda tanımlı işler, sabit program + ayrı argümanlarla yapılır.
- Program kaldırırken o programın kendi kaldırıcısı açılır; Windows yönetici izni isterse kendi onay penceresini gösterir.

## Kurulum

Gerekenler: Windows 10/11, [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
git clone https://github.com/EkremHakanSevil/sevil.git
cd sevil
.\scripts\download-model.ps1          # anlam modelini models/ klasörüne indirir (~123 MB)
dotnet run --project src/Sevil.App -c Release
```

Sağ alttaki tepsi simgesinden ayarlara (kısayol tuşu, eşikler, ses, takma adlar, Windows ile başlat) ve öğrenme listesine ulaşılır. Kullanıcı verileri `%APPDATA%\Sevil` klasöründe durur.

## Komutlar

`app.open` program aç · `app.close` kapat · `app.uninstall` kaldır · `music.play` Spotify'da çal · `media.pause / next / previous` · `volume.up / down / mute / set` · `web.search` · `youtube.search` · `site.open` · `folder.open` · `screenshot` · `pc.lock` · `power.shutdown / restart / sleep` · `time.now` · `timer.set`

Spotify'da şarkı, Premium gerektirmeyen yolla aranıyor (uygulamada arama sonucu açılır).

## Proje yapısı

```
src/Sevil.Core      metin, özellikler, sınıflandırıcı, ayrıntı çıkarma, öğrenme (arayüzden bağımsız)
src/Sevil.Actions   Windows işleri: programlar, ses (Core Audio), medya tuşları, pencereler, güç
src/Sevil.App       WPF arayüz: HUD halkaları, kısayol, tepsi, ayarlar
tests/Sevil.Tests   71 test: birim testleri, doğruluk testi, uçtan uca yardımcılar
data/intents        komut başına eğitim örnekleri
scripts/            model indirme, efekt seslerini üretme
```

Testler: `dotnet test`. Geliştirici kipleri: `Sevil.exe --say "saat kaç" sonuc.png` bir cümleyi gerçekten işler ve sonucu kaydeder (sorular otomatik "vazgeç" ile cevaplanır); `Sevil.exe --demo-states klasör` arayüz hallerinin görüntülerini alır.

**Yapay zeka desteğiyle:** Anthropic'in Claude'u ile birlikte geliştirildi. Fikir, kararlar ve testler benim; Claude tasarım, kod ve dokümantasyonda yardım etti. Eğitim/test cümleleri ve efekt sesleri Google Gemini ile üretilip elden geçirildi.

---

## English summary

**S.E.V.I.L** is a small, fully local desktop assistant for Windows that understands Turkish. Press a hotkey, type what you want ("open whatsapp", "play tarkan on spotify", "uninstall discord", "set volume to 30") and it does it.

- **Not if-else:** a pretrained multilingual sentence model (multilingual-e5-small, ONNX, CPU) plus character n-grams feed a softmax classifier trained in-app on ~1050 examples with auto-generated typo variants. **96.5%** intent accuracy on 198 unseen, partly misspelled test sentences.
- **Learns while you use it:** when unsure it offers the top choices, and your pick is added to the training set and the model retrains in the background. Unknown requests are logged for new skills.
- **Safe by design:** uninstall/shutdown always ask for confirmation (focus on "No"), user text is never executed as a command.
- **Stack:** C# / .NET 10, WPF, ONNX Runtime, Microsoft.ML.Tokenizers, xUnit (71 tests).

Setup: `.\scripts\download-model.ps1`, then `dotnet run --project src/Sevil.App -c Release`.

Built with AI assistance (Anthropic's Claude; training sentences and sound effects drafted with Google Gemini and reviewed).

## Lisans

MIT. Anlam modeli [intfloat/multilingual-e5-small](https://huggingface.co/intfloat/multilingual-e5-small) MIT lisanslıdır ve depoya dahil değildir; kurulum betiği indirir.
