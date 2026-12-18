<p align="center"><img src="assets/icon.svg" width="110" alt="S.E.V.I.L simgesi"></p>

<h1 align="center">S.E.V.I.L</h1>

<p align="center">Windows için tamamen yerel çalışan, Türkçe anlayan küçük masaüstü asistanı.<br>
Kısayola bas, ne istediğini yaz; S.E.V.I.L anlar ve yapar.</p>

<p align="center">
  <img src="docs/ekran/akis_koyu.gif" width="400" alt="Yaz, düşünürken topa dönüşsün, sonuç kartı">
  <img src="docs/ekran/akis_acik.gif" width="400" alt="Açık tema">
</p>

*English summary below.*

## Ne yapıyor?

Atadığın tuşa (varsayılan **Ctrl+Alt+J**) basınca ekranın sağ üstünde küçük bir baloncuk açılır. İsteğini günlük dille yazarsın; S.E.V.I.L düşünürken baloncuk logolu bir topa dönüşür, iş bitince sonucu kısa bir kartla söyler ve kendiliğinden kapanır. İşler arka planda yapılır: şarkı çalarken Spotify öne gelmez, hava durumu için site açılmaz.

| Yazdığın | S.E.V.I.L'in yaptığı |
|---|---|
| `vatsapı ac` | WhatsApp'ı açar |
| `spotifydan gods plan başlat` | Spotify'da bulur ve çalar |
| `not defterini kapat` | Not Defteri penceresini kapatır |
| `discordu kaldır` | Önce sorar, onaylarsan Discord'un kaldırıcısını açar |
| `sesi yüzde 30 yap` | Sistem sesini %30'a ayarlar |
| `yarın hava nasıl` | Konumuna göre tahmini söyler: "Yarın Ankara: -4° ile 3° arası, kapalı." |
| `googleda menemen tarifi ara` | Google'da arar |
| `indirilenleri aç` | İndirilenler klasörünü açar |
| `10 dakika sonra haber ver` | Zamanlayıcı kurar |
| `notepadi aç sonra saat kaç` | İkisini sırayla yapar |

Yazım hatalarını, Türkçe karaktersiz yazmayı (`kaldir`, `sarki`) ve farklı söyleyişleri (`spotify'ı açar mısın`, `şu spotify'ı başlat`) anlar. Anlama tamamen bilgisayarda olur; yazdıkların hiçbir yapay zeka sunucusuna gitmez. İnternete sadece hava durumu (Open-Meteo) ve web araması için çıkılır.

<p align="center">
  <img src="docs/ekran/4_hava_acik.png" width="400" alt="Hava durumu kartı">
  <img src="docs/ekran/5_onay_koyu.png" width="400" alt="Onay sorusu">
</p>

## Nasıl anlıyor?

Düz kalıp eşleştirme (if-else) değil; küçük bir yapay zeka modeli ve üstünde bu proje için eğitilmiş bir karar katmanı:

```mermaid
flowchart LR
    A["vatsapı ac"] --> B["Metin temizleme<br/>küçük harf, noktalama"]
    B --> C["Anlam vektörü<br/>multilingual-e5-small, 384 boyut"]
    B --> D["Harf parçaları<br/>2-4 harf, 2048 boyut"]
    C --> E["Softmax sınıflandırıcı<br/>24 sınıf"]
    D --> E
    E -->|"app.open · %9x"| F["Ayrıntı çıkarma<br/>'whatsapp'"]
    F --> G["Kurulu programlarla<br/>bulanık eşleştirme"]
    G --> H["WhatsApp açılır"]
```

- **Anlam modeli:** [intfloat/multilingual-e5-small](https://huggingface.co/intfloat/multilingual-e5-small) (MIT, 118 MB int8 ONNX). Türkçe biliyor ve cümlenin anlamını sayılara çeviriyor; böylece "mesajlaşma uygulamasını başlat" ile "whatsappı aç" yakın düşüyor. İşlemcide çalışıyor, cümle başına ~7 ms sürüyor.
- **Harf parçaları:** Yazım hatalarında kelimenin parçalarının çoğu aynı kaldığı için `spotfy` ile `spotify` yakın düşüyor.
- **Karar katmanı:** İki özellik birleştirilip ölçekleniyor ve uygulama içinde birkaç saniyede eğitilen softmax regresyondan geçiyor. 23 komut ve bir "komut değil" sınıfı için ~1100 örnek cümle, her biri için yazım hatalı varyantlar otomatik üretiliyor.
- **Ayrıntılar:** Program adları Başlat menüsü ve kayıt defteri taranarak bulunuyor. `vs code` → Visual Studio Code, `notepad` → Not Defteri gibi eş adlar tanımlı.

### Doğruluk

Eğitimde hiç görülmemiş, ayrı yazılmış 218 test cümlesinde (çoğu yazım hatalı ya da günlük dille):

| | |
|---|---|
| Komut doğruluğu | **%97,2** (212/218) |
| Varsayılan eşikte (0,60) sorulmadan yapılan | %94,0; bunların doğruluğu %99,5 |
| İstek süresi | ~50-300 ms (program kapatma beklemesi hariç) |
| Açılışta hazırlanma | ilk sefer ~15 sn, sonra ~3 sn |

Test: `tests/Sevil.Tests/AccuracyTests.cs`, veri: `data/test/heldout.json`.

## Kullandıkça öğrenir

- **Emin olmadığında sorar:** En olası 2-3 komutu düğme olarak gösterir. Seçtiğin cevap `ogrenilenler.json`'a eklenir ve model arka planda yeniden eğitilir; aynı cümleyi bir dahaki sefere sormadan yapar.
- **Bilmediğini not eder:** Hiçbir komuta benzemeyen istekler `bilinmeyenler.md`'ye yazılır. Yeni yetenekler bu listeye bakılarak ekleniyor.
- **Takma adlar:** Ayarlardan `dc = discord` gibi kısaltmalar tanımlanabilir.

<p align="center"><img src="docs/ekran/6_secenek_koyu.png" width="400" alt="Seçenek sorusu"></p>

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

Sağ alttaki tepsi simgesinden ayarlara ve öğrenme listesine ulaşılır. Ayarlar: tema (Windows'a uy / açık / koyu), kısayol tuşu, Windows ile başlat, efekt sesleri ve düzeyi, hava durumu konumu, anlama eşikleri, takma adlar.

Kullanıcı verileri `%APPDATA%\Sevil` klasöründe durur.

<p align="center"><img src="docs/ekran/7_ayarlar_koyu.png" width="420" alt="Ayarlar"></p>

## Komutlar

`app.open` program aç · `app.close` kapat · `app.uninstall` kaldır · `music.play` Spotify'da çal · `media.pause / next / previous` · `volume.up / down / mute / set` · `web.search` · `youtube.search` · `site.open` · `folder.open` · `screenshot` · `pc.lock` · `power.shutdown / restart / sleep` · `time.now` · `timer.set` · `weather` hava durumu

Spotify masaüstü uygulamasında şarkı aranır ve ilk sonuç otomatik çalınır (Windows UI Automation ile; API anahtarı gerekmez). Spotify kurulu değilse web'de arama açılır.

Hava durumu için konum sırasıyla şuradan alınır: ayarlarda yazdığın yer → Windows konum hizmeti (açıksa, ilçe düzeyinde) → internet adresinden şehir. Tahmin Open-Meteo'dan, yer adı OpenStreetMap'ten gelir; anahtar gerekmez.

## Proje yapısı

```
src/Sevil.Core      metin, özellikler, sınıflandırıcı, ayrıntı çıkarma, öğrenme (arayüzden bağımsız)
src/Sevil.Actions   Windows işleri: programlar, ses (Core Audio), medya tuşları, pencereler, güç
src/Sevil.App       WPF arayüz: sağ üst baloncuk ve animasyonlar, açık/koyu tema, kısayol, tepsi, ayarlar (WPF UI)
tests/Sevil.Tests   84 test: birim testleri, doğruluk testi, uçtan uca yardımcılar
data/intents        komut başına eğitim örnekleri
scripts/            model indirme, efekt seslerini üretme
```

Testler: `dotnet test`. Geliştirici kipleri: `Sevil.exe --say "saat kaç" sonuc.png` bir cümleyi gerçekten işler ve sonucu kaydeder (sorular otomatik "vazgeç" ile cevaplanır); `Sevil.exe --demo-states klasör` arayüz hallerinin görüntülerini, `Sevil.exe --demo-anim klasör dark|light` animasyon karelerini kaydeder.

**Yapay zeka desteğiyle:** Anthropic'in Claude'u ile birlikte geliştirildi. Fikir, kararlar ve testler benim; Claude tasarım, kod ve dokümantasyonda yardım etti. Eğitim/test cümleleri ve efekt sesleri Google Gemini ile üretilip elden geçirildi.

---

## English summary

**S.E.V.I.L** is a small, fully local desktop assistant for Windows that understands Turkish. Press a hotkey, type what you want ("open whatsapp", "play tarkan on spotify", "what's the weather tomorrow", "uninstall discord") and it does it in the background, answering in a small animated bubble at the top right (light and dark themes).

- **Not if-else:** a pretrained multilingual sentence model (multilingual-e5-small, ONNX, CPU) plus character n-grams feed a softmax classifier trained in-app on ~1100 examples with auto-generated typo variants. **97.2%** intent accuracy on 218 unseen, mostly misspelled or casual test sentences.
- **Learns while you use it:** when unsure it offers the top choices, and your pick is added to the training set and the model retrains in the background. Unknown requests are logged for new skills.
- **Safe by design:** uninstall/shutdown always ask for confirmation (focus on "No"), user text is never executed as a command.
- **Stack:** C# / .NET 10, WPF + WPF UI, ONNX Runtime, Microsoft.ML.Tokenizers, Windows UI Automation, Open-Meteo, xUnit (84 tests).

Setup: `.\scripts\download-model.ps1`, then `dotnet run --project src/Sevil.App -c Release`.

Built with AI assistance (Anthropic's Claude; training sentences and sound effects drafted with Google Gemini and reviewed).

## Lisans

MIT. Anlam modeli [intfloat/multilingual-e5-small](https://huggingface.co/intfloat/multilingual-e5-small) MIT lisanslıdır ve depoya dahil değildir; kurulum betiği indirir.
