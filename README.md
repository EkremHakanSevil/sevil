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
| `fifayı aç` | Steam/Epic kütüphanesindeki oyunu bulup başlatır (EA SPORTS FC) |
| `airpodsumu bağla` | Eşleşmiş Bluetooth kulaklığı bilgisayara bağlar |
| `elon musk hakkında haberleri araştır` | Google Haberler'den son başlıkları kaynaklarıyla gösterir |
| `osmanlı devleti ne zaman kuruldu` | Vikipedi'ye ve web'e bakıp kısa cevap verir, kaynakları gösterir |
| `trabzonspor teknik direktörü kim` | Güncel bilgiyi web'den bulur: "Thomas Reis" (Vikipedi'deki eski liste yerine) |
| `futurela drakenin bir feati vardı onu` | Tarifi anlar, müzik kataloğunda gerçek şarkıyı bulur (Future - Life Is Good) ve çalar; uyan diğer şarkıları da söyler |
| `indirilenleri aç` | İndirilenler klasörünü açar |
| `10 dakika sonra haber ver` | Zamanlayıcı kurar (S.E.V.I.L kapanıp açılsa da unutmaz) |
| `yarın 9'da su içmeyi hatırlat` | Hatırlatıcı kurar; zamanı gelince Windows bildirimi gösterir. `hatırlatıcılarım neler`, `su hatırlatıcısını iptal et` |
| `yarın hava nasıl` → `peki ya cuma?` → `izmirde?` | Önceki konuşmayı hatırlar: "cuma izmirde hava nasıl" diye anlar |
| `ekrandaki hatayı açıkla` | Öndeki pencereyi okur (Windows metin tanıma) ve hatanın ne demek olduğunu, nasıl çözüleceğini söyler; `bunu özetle`, `türkçeye çevir` de olur |
| `kulaklığa geç` / `sesi hoparlöre ver` | Varsayılan ses çıkışını değiştirir |
| `ekran çok parlak`, `koyu temaya geç`, `wifiyi kapat` | Parlaklığı kısar, Windows temasını değiştirir, Wi-Fi'yi kapatır; `bluetooth ayarlarını aç` ilgili ayar sayfasını açar |
| `notepadi aç sonra saat kaç` | İkisini sırayla yapar |

Yazım hatalarını, Türkçe karaktersiz yazmayı (`kaldir`, `sarki`) ve farklı söyleyişleri (`spotify'ı açar mısın`, `şu spotify'ı başlat`) anlar. Anlama tamamen bilgisayarda olur; yazdıkların ve ekran görüntüleri hiçbir yapay zeka sunucusuna gitmez. İnternete sadece hava durumu (Open-Meteo), haberler (Google Haberler RSS), bilgi soruları (Vikipedi ve Bing/DuckDuckGo araması), şarkı tarifleri (Apple iTunes Search) ve web araması için çıkılır.

<p align="center">
  <img src="docs/ekran/4_hava_acik.png" width="400" alt="Hava durumu kartı">
  <img src="docs/ekran/5_onay_koyu.png" width="400" alt="Onay sorusu">
</p>
<p align="center">
  <img src="docs/ekran/8_haber_acik.png" width="400" alt="Haber kartı">
  <img src="docs/ekran/9_bilgi_acik.png" width="400" alt="Bilgi cevabı">
</p>

## Nasıl anlıyor?

Düz kalıp eşleştirme (if-else) değil; küçük bir yapay zeka modeli ve üstünde bu proje için eğitilmiş bir karar katmanı:

```mermaid
flowchart LR
    A["vatsapı ac"] --> B["Metin temizleme<br/>küçük harf, noktalama"]
    B --> C["Anlam vektörü<br/>multilingual-e5-small, 384 boyut"]
    B --> D["Harf parçaları<br/>2-4 harf, 2048 boyut"]
    C --> E["Softmax sınıflandırıcı<br/>27 sınıf"]
    D --> E
    E -->|"app.open · %9x"| F["Ayrıntı çıkarma<br/>'whatsapp'"]
    F --> G["Kurulu programlarla<br/>bulanık eşleştirme"]
    G --> H["WhatsApp açılır"]
    E -->|"emin değil / komut değil"| L["Yerel dil modeli<br/>Qwen3-4B, ekran kartında"]
    L -->|"komut listesinden biri"| F
    L -->|"soru"| W["Vikipedi'ye bak<br/>kısa cevap yaz"]
```

- **Anlam modeli:** [intfloat/multilingual-e5-small](https://huggingface.co/intfloat/multilingual-e5-small) (MIT, 118 MB int8 ONNX). Türkçe biliyor ve cümlenin anlamını sayılara çeviriyor; böylece "mesajlaşma uygulamasını başlat" ile "whatsappı aç" yakın düşüyor. İşlemcide çalışıyor, cümle başına ~7 ms sürüyor.
- **Harf parçaları:** Yazım hatalarında kelimenin parçalarının çoğu aynı kaldığı için `spotfy` ile `spotify` yakın düşüyor.
- **Karar katmanı:** İki özellik birleştirilip ölçekleniyor ve uygulama içinde birkaç saniyede eğitilen softmax regresyondan geçiyor. 37 komut ve bir "komut değil" sınıfı için ~1570 örnek cümle, her biri için yazım hatalı varyantlar otomatik üretiliyor.
- **Dil modeli (ikinci kademe):** Sınıflandırıcı emin değilse ya da istek hiçbir komuta benzemiyorsa, cümle bilgisayarda çalışan küçük bir dil modeline gider: [Qwen3-4B-Instruct-2507](https://huggingface.co/Qwen/Qwen3-4B-Instruct-2507) (Apache 2.0, [unsloth](https://huggingface.co/unsloth/Qwen3-4B-Instruct-2507-GGUF) Q4_K_M, 2,5 GB), [LLamaSharp](https://github.com/SciSharp/LLamaSharp) ile Vulkan üstünden ekran kartında. Model çıktısı bir dilbilgisiyle (GBNF) sabit komut listesine bağlı; yani komut uyduramaz, sadece listeden seçer ve ayrıntıyı ("drake future") çıkarır. Tehlikeli komutlar yine onay ister. Yönlendirme ~1,2 sn, Vikipedi'li cevap ~3-6 sn. 10 dakika kullanılmazsa model bellekten atılır (oyunlar için ekran kartı belleği boşalır). Model yoksa ya da ayarlardan kapatılırsa S.E.V.I.L eskisi gibi çalışır.
- **Bilgi soruları (arka planda araştırma):** Vikipedi ve web araması aynı anda yapılır (Bing'in anahtarsız sonuç sayfası, olmazsa DuckDuckGo). İlk iki sonucun sayfası indirilip soruyla en ilgili paragrafları seçilir; model cevabı bu kaynaklardan çıkarır, kaynaklar çelişirse güncel olanı seçer ve kullandığı siteleri gösterir. Tarayıcı açılmaz. Kaynak bulunamazsa model kendi bilgisiyle kısa cevap verir; 4B'lik bir model zaman zaman yanlış ayrıntı uydurabilir. Araştırmalı cevap ~6-10 sn sürer.
- **Oyunlar:** Steam (`libraryfolders.vdf` + `appmanifest`) ve Epic kütüphaneleri taranır; `fifa` → EA SPORTS FC, `lol`, `cs2`, `gta` gibi takma adlar tanımlı.
- **Bluetooth:** Eşleşmiş ses aygıtına Windows ses sürücüsünün "yeniden bağlan" isteği gönderilir (Core Audio aygıt topolojisi → Bluetooth sürücüsünün `IKsControl` arayüzü). Ayarlar penceresine girmeden kulaklık telefondan bilgisayara alınır.
- **Konuşma hafızası:** Son 3 istek ve cevap 5 dakika hatırlanır. Kısa ve öncekine gönderme yapan bir mesaj ("peki ya cuma?", "ne zaman öldü", "daha kısa anlat") gelirse dil modeli onu tek başına anlaşılır bir isteğe çevirir, sonra her zamanki yoldan işlenir. Cevaplar yazılırken balonda kelime kelime görünür.
- **Hatırlatıcılar:** "yarın 9'da", "akşam 6'da", "pazartesi 14:30'da", "20 dakika sonra" gibi zamanlar kural tabanlı bir çözümleyiciyle okunur (küçük dil modelleri tarih hesabında yanılabiliyor). Hatırlatıcılar `hatirlaticilar.json`'da durur; S.E.V.I.L kapalıyken kaçırılanlar açılışta söylenir.
- **Ekranı anlama:** PgDn'e basıldığında öndeki pencere hatırlanır. Pencerenin görüntüsü `PrintWindow` ile alınır (balon üstünde olsa bile), Windows'un kendi metin tanımasıyla (`Windows.Media.Ocr`) okunur ve yerel dil modeli açıklar, özetler ya da çevirir. Görüntü bilgisayardan çıkmaz.
- **Windows ayarları:** Wi-Fi (`Windows.Devices.Radios`), dahili ekran parlaklığı (WMI), varsayılan ses çıkışı (Core Audio, adına ya da "hoparlör/kulaklık/monitör" sözüne göre), açık/koyu tema (kayıt defteri + `WM_SETTINGCHANGE`) ve `ms-settings:` ayar sayfaları.
- **Ayrıntılar:** Program adları Başlat menüsü ve kayıt defteri taranarak bulunuyor. `vs code` → Visual Studio Code, `notepad` → Not Defteri gibi eş adlar tanımlı.

### Doğruluk

Eğitimde hiç görülmemiş, ayrı yazılmış 268 test cümlesinde (çoğu yazım hatalı ya da günlük dille; haber ve genel sorular dahil):

| | |
|---|---|
| Sınıflandırıcı doğruluğu | **%95,9** (257/268) |
| Varsayılan eşikte (0,60) sorulmadan yapılan | %94,8; bunların doğruluğu %98,4 |
| Sınıflandırıcının dil modeline bıraktığı 11 hatalı cümle | 10'unu dil modeli doğru işe çeviriyor |
| İstek süresi | ~50-300 ms (program kapatma beklemesi hariç) |
| Açılışta hazırlanma | ilk sefer ~15 sn, sonra ~3 sn |

Test: `tests/Sevil.Tests/AccuracyTests.cs`, veri: `data/test/heldout.json`. Dil modeli yönlendirmesi: `Sevil.exe --route girdi.txt sonuc.txt`.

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
.\scripts\download-llm.ps1            # isteğe bağlı: dil modeli (~2,5 GB; ekran kartı varsa onu kullanır)
dotnet run --project src/Sevil.App -c Release
```

Sağ alttaki tepsi simgesinden ayarlara ve öğrenme listesine ulaşılır. Ayarlar: tema (Windows'a uy / açık / koyu), bilgi modeli açık/kapalı, kısayol tuşu, Windows ile başlat, efekt sesleri ve düzeyi, hava durumu konumu, anlama eşikleri, takma adlar.

Kullanıcı verileri `%APPDATA%\Sevil` klasöründe durur.

<p align="center"><img src="docs/ekran/7_ayarlar_koyu.png" width="420" alt="Ayarlar"></p>

## Komutlar

`app.open` program aç · `app.close` kapat · `app.uninstall` kaldır · `music.play` Spotify'da çal · `media.pause / next / previous` · `volume.up / down / mute / set` · `web.search` · `youtube.search` · `site.open` · `folder.open` · `screenshot` · `pc.lock` · `power.shutdown / restart / sleep` · `time.now` · `timer.set` · `weather` hava durumu · `news` haber araştır · `answer` soru cevapla (dil modeli) · `bluetooth.connect / disconnect` kulaklık bağla/ayır · `reminder.set / list / cancel` hatırlatıcı · `screen.explain` ekrandakini açıkla/özetle/çevir · `wifi.on / off` · `brightness.set` parlaklık · `audio.output` ses çıkışı · `theme.dark / light` · `settings.open` ayar sayfası

Spotify masaüstü uygulamasında şarkı aranır ve ilk sonuç otomatik çalınır (Windows UI Automation ile; API anahtarı gerekmez). Spotify öne gelmez: simge durumundaysa öyle kalır, tepsiye gizlenmişse odak almadan kullanılıp tepsiye geri döner, hiç açık değilse simge durumunda başlatılır. Şarkı adı yerine tarif yazılırsa ("X ile Y'nin bir feati vardı") dil modeli sanatçıları çıkarır, Apple'ın açık müzik kataloğunda tarife uyan gerçek şarkılar bulunur; model şarkı uyduramaz. Spotify kurulu değilse web'de arama açılır.

Hava durumu için konum sırasıyla şuradan alınır: ayarlarda yazdığın yer → Windows konum hizmeti (açıksa, ilçe düzeyinde) → internet adresinden şehir. Tahmin Open-Meteo'dan, yer adı OpenStreetMap'ten gelir; anahtar gerekmez.

## Proje yapısı

```
src/Sevil.Core      metin, özellikler, sınıflandırıcı, ayrıntı çıkarma, öğrenme (arayüzden bağımsız)
src/Sevil.Actions   Windows işleri: programlar ve oyunlar, ses (Core Audio), Bluetooth, medya, güç; haber, Vikipedi, yerel dil modeli (Llm/)
src/Sevil.App       WPF arayüz: sağ üst baloncuk ve animasyonlar, açık/koyu tema, kısayol, tepsi, ayarlar (WPF UI)
tests/Sevil.Tests   204 test: birim testleri, doğruluk testi, gerçek kullanıcı cümleleri
data/intents        komut başına eğitim örnekleri
scripts/            model indirme (anlam modeli, dil modeli), efekt seslerini üretme
```

Testler: `dotnet test`. Geliştirici kipleri (sessiz çalışır, ekranda bir şey açmaz): `Sevil.exe --say "saat kaç" sonuc.png` bir cümleyi gerçekten işler ve sonucu kaydeder (sorular otomatik "vazgeç" ile cevaplanır; `"a || b"` ile konuşma sırayla denenir, `--image resim.png` ile ekran okuma ekran yerine resme bakar); `Sevil.exe --demo-states klasör` arayüz hallerinin görüntülerini, `Sevil.exe --demo-anim klasör dark|light` animasyon karelerini kaydeder.

**Yapay zeka desteğiyle:** Anthropic'in Claude'u ile birlikte geliştirildi. Fikir, kararlar ve testler benim; Claude tasarım, kod ve dokümantasyonda yardım etti. Eğitim/test cümleleri ve efekt sesleri Google Gemini ile üretilip elden geçirildi.

---

## English summary

**S.E.V.I.L** is a small, fully local desktop assistant for Windows that understands Turkish. Press a hotkey, type what you want ("open whatsapp", "play tarkan on spotify", "what's the weather tomorrow", "connect my airpods", "news about X", "launch fifa") and it does it in the background, answering in a small animated bubble at the top right (light and dark themes).

- **Not if-else:** a pretrained multilingual sentence model (multilingual-e5-small, ONNX, CPU) plus character n-grams feed a softmax classifier trained in-app on ~1570 examples with auto-generated typo variants. **95.9%** intent accuracy on 268 unseen, mostly misspelled or casual test sentences.
- **Local LLM fallback:** unclear or unknown requests go to Qwen3-4B-Instruct-2507 (Q4_K_M GGUF) running on the GPU via LLamaSharp/Vulkan. Its output is grammar-constrained (GBNF) to the fixed command list, so it can route but never invent commands; general questions are researched in the background (Wikipedia plus Bing/DuckDuckGo results and the most relevant paragraphs of the top pages) and answered with the sources shown. Unloaded after 10 idle minutes.
- **More skills:** Google News headlines, Steam/Epic game launching, Bluetooth headphone reconnect via the Core Audio device topology and the BT driver's `IKsControl`, persistent reminders with Windows notifications (rule-based Turkish time parser), follow-up questions rewritten from the last turns by the LLM, on-screen text explained/summarized/translated (PrintWindow + Windows OCR + local LLM, nothing leaves the PC), and Windows settings (Wi-Fi, brightness, default audio output, dark/light theme).
- **Learns while you use it:** when unsure it offers the top choices, and your pick is added to the training set and the model retrains in the background. Unknown requests are logged for new skills.
- **Safe by design:** uninstall/shutdown always ask for confirmation (focus on "No"), user text is never executed as a command.
- **Stack:** C# / .NET 10, WPF + WPF UI, ONNX Runtime, Microsoft.ML.Tokenizers, LLamaSharp (llama.cpp), Windows UI Automation, Windows OCR, Open-Meteo, xUnit (204 tests).

Setup: `.\scripts\download-model.ps1` (and optionally `.\scripts\download-llm.ps1`), then `dotnet run --project src/Sevil.App -c Release`.

Built with AI assistance (Anthropic's Claude; training sentences and sound effects drafted with Google Gemini and reviewed).

## Lisans

MIT. Anlam modeli [intfloat/multilingual-e5-small](https://huggingface.co/intfloat/multilingual-e5-small) MIT lisanslıdır ve depoya dahil değildir; kurulum betiği indirir.
