# S.E.V.I.L: yerel masaüstü asistanı — tasarım

Tarih: 2026-12-18 · Durum: onay bekliyor

## Amaç ve neden

Windows'ta tamamen yerel çalışan, filmlerdeki yapay zekâ asistanları havasında küçük bir asistan. Kullanıcı atadığı bir tuşa basar, ekranda küçük bir kutu açılır, isteğini çoğunlukla **klavyeden** yazar (ses ikinci adım), asistan isteği anlayıp birkaç saniye içinde yapar.

İki neden var: kullanıcı bunu her gün kendisi kullanacak, proje de GitHub portfolyosuna girecek (Ocak'taki staj başvurularından önce profil dolsun). Bir yere yayınlanmayacak; kodun yeri kullanıcının bilgisayarı ve kendi GitHub hesabı.

## Hedefler

- Yazım hatalı, Türkçe karakter kullanılmadan yazılmış ve farklı söylenmiş istekleri anlamak. "spotfydan tarkan çal", "vatsapı ac", "discrodu kaldır" doğru işe gitmeli.
- Düz kalıp eşleştirme (if-else) olmamalı: anlamı çıkaran önceden eğitilmiş küçük bir dil modelinin üstüne **kendi eğittiğimiz** bir karar katmanı.
- Az kaynak: ekran kartı gerekmez, işlemcide yazılı komuta 1 saniyenin altında cevap verir. Toplam model boyutu birkaç yüz MB'ı aşmaz.
- Kullandıkça öğrenmek: emin olmadığında seçenek sunar, kullanıcının seçimi örneklere eklenir ve model yeniden eğitilir.
- Bilimkurgu HUD havasında, şık, küçük bir arayüz; açılış, dinleme, başarı ve hata sesleri.

## Hedef olmayanlar

- ChatGPT gibi sohbet ya da genel soru cevaplama.
- İnternete bağlı yapay zeka servisi. Tek istisnalar: ilk kurulumda modelin indirilmesi, istenirse Spotify hesabı.
- Mağaza ya da kurulum paketiyle dağıtım. Kaynak kod GitHub'da, kullanıcı kendi derler.
- İlk sürümde ses. Ayrı adımda gelecek (aşağıda).

## Kesinlikle olmaması gerekenler

- Onay almadan geri alınamaz bir iş yapmak: program kaldırma, kapatma/yeniden başlatma, dosya silme. Bunlar her seferinde "X'i kaldırayım mı?" diye sorar, Evet'e basılmadan yapılmaz.
- Yazılan metni komut satırında çalıştırmak. Asistan sadece kodda tanımlı işleri yapar.
- Kullanıcının yazdıklarını bilgisayar dışına göndermek.
- Başka bir yapımın logosunu, görselini, sesini ya da repliğini kullanmak; görünüm ve sesler özgün.

## Kısıtlar

- Windows 10/11. Kullanıcının bilgisayarı: Ryzen 5 7235HS, 16 GB RAM, RTX 3050 6 GB (kullanılmayacak), .NET SDK 11 kurulu.
- Kullanıcı C#'ı Unity'den biliyor; kodu okuyup anlayabilmeli.
- Kod D:\sevil'te, git ile adım adım commit'lenir (GitHub geçmişine bakılacak). Commit'lerde Claude imzası olmaz.
- Büyük model dosyaları git'e girmez; kurulum betiği indirir.

## Yaklaşımlar

| Yol | Özeti | Artısı | Eksisi |
|---|---|---|---|
| A) Hazır küçük dil modeli (Ollama, Qwen 3B) | Model cümleyi anlar ve komut seçer | Esnek, neredeyse her söyleyişi anlar | Ollama kurmak gerekir, 2 GB+ model, daha yavaş, "kendi modelim" değil |
| **B) Kendi eğittiğimiz karar katmanı (seçilen)** | Önceden eğitilmiş küçük bir anlam modeli cümleyi sayılara çevirir, üstüne bizim örneklerimizle eğitilmiş sınıflandırıcı karar verir | Hafif, hızlı, kendi modeli, kullandıkça öğrenir | Hiç örneği olmayan türde isteklerde zayıf, çok adımlı karmaşık istekleri çözemez |
| C) Karışık | Sık komutlar eşleştiriciyle, kalanlar A'daki modelle | En hızlısı | İki sistem birlikte yürütülür, en karmaşığı |

Kullanıcı B'yi seçti. Şartı: düz kalıp olmayacak, yazım hatalarını ve farklı söyleyişleri anlayacak. Bu yüzden B, anlamı çıkaran hazır bir model ile harf parçası özelliklerini birleştirir.

## Kullanıcının kararları

- Yaklaşım B; eğitim verisini Claude ve Gemini hazırlar.
- Bir uygulama olacak, adı önce Jarvis düşünüldü, sonra **S.E.V.I.L** oldu (kodda `Sevil`); hafif bilimkurgu HUD havasında tasarım.
- Tuşa basınca ekranda küçük bir yazı/ses kutusu açılır; istek 5-10 saniye içinde yapılır.
- Çoğunlukla klavyeden yazılacak; ses de olacak.
- Bilinmeyen istekler öğretilebilmeli (aşağıda "Öğrenme").
- Gemini arayüz görsellerini dener; olmazsa ses efektlerini hazırlar.
- Yayın yok: sadece kullanıcının bilgisayarı ve GitHub'ı.

## Tasarım

### Akış

1. Kullanıcı kısayol tuşuna basar (varsayılan Ctrl+Alt+J, ayarlardan herhangi bir tuş veya kombinasyon atanabilir).
2. Ekranın alt ortasında yarı saydam, parlayan halkalı küçük bir kutu açılır, açılış sesi çalar, yazı alanı odaklanır.
3. Kullanıcı yazar, Enter'a basar.
4. S.E.V.I.L isteği anlar: komutu bulur, ayrıntıları (program adı, şarkı, sayı) çıkarır.
5. Güven yüksekse işi yapar, kısa bir cevap gösterir ("WhatsApp açılıyor"), başarı sesi çalar, kutu 1-2 saniye sonra kapanır.
6. Güven orta düzeydeyse en olası 2-3 seçeneği düğme olarak gösterir. Seçilen iş yapılır, cümle örneklere eklenir.
7. Hiçbir komuta benzemiyorsa "Bunu henüz bilmiyorum" der ve isteği öğrenme listesine yazar.
8. Esc kutuyu kapatır. Sistem tepsisinde simge: ayarlar, öğrenme listesi, çıkış.

### Anlama katmanı

- **Normalleştirme:** küçük harf, Türkçe karakterlerin ASCII karşılıklarıyla da denenmesi (ç→c, ş→s, ı→i, ğ→g, ö→o, ü→u), noktalama temizliği.
- **Anlam vektörü:** önceden eğitilmiş, Türkçe bilen küçük bir cümle modeli (aday: `intfloat/multilingual-e5-small`, ONNX, işlemcide). İlk çalıştırmada ya da kurulum betiğiyle indirilir.
- **Harf parçası özellikleri:** 2-4 harflik parçalar; yazım hatalarına dayanıklılık sağlar.
- **Sınıflandırıcı:** iki özellik grubunu birleştiren, uygulama içinde saniyeler içinde eğitilen softmax (lojistik) regresyon. Çıktı: her komut için olasılık.
- **Eşikler:** yüksek güven → doğrudan yap; orta → seçenek göster; düşük → bilmiyorum. Eşikler ayar dosyasında.
- **Çok adımlı istek:** "ve", "sonra", "ardından" ile bölünür, parçalar sırayla işlenir (en fazla 3).

### Ayrıntı çıkarma

- **Program adları:** Başlat menüsü kısayolları ve kayıt defterindeki kurulu programlar listesi taranır. Komut kelimeleri atıldıktan sonra kalan metin bu listeyle benzerlik puanına (Levenshtein + harf parçası) göre eşleştirilir. Kullanıcı takma ad tanımlayabilir ("wp" → WhatsApp).
- **Şarkı / arama metni:** komut ve platform kelimeleri atıldıktan sonra kalan kısım.
- **Sayılar:** "sesi 30 yap", "sesi yüzde elli yap" (yazıyla sayılar da).

### İlk sürümdeki komutlar

| Komut | Örnek | Onay |
|---|---|---|
| Program aç | "vatsapı aç" | – |
| Program kapat | "chromeu kapat" | – |
| Program kaldır | "discordu kaldır" | **Evet** |
| Spotify'da şarkı/sanatçı çal | "spotifyda tarkan çal" | – |
| Müzik oynat/duraklat, sonraki, önceki | "şarkıyı geç" | – |
| Ses aç/kıs/kapat/belli bir seviyeye ayarla | "sesi 30 yap" | – |
| Web'de ara | "googleda hava durumu ara" | – |
| YouTube'da ara | "youtubeda lofi aç" | – |
| Site aç | "github aç" | – |
| Klasör aç | "indirilenleri aç" | – |
| Ekran görüntüsü al | "ekran görüntüsü al" | – |
| Bilgisayarı kilitle | "pcyi kilitle" | – |
| Uyku / yeniden başlat / kapat | "bilgisayarı kapat" | **Evet** |
| Saat / tarih | "saat kaç" | – |
| Zamanlayıcı | "10 dakika sonra haber ver" | – |

- **Program kaldırma:** programın kayıt defterindeki kendi kaldırıcısı (Denetim Masası'nın kullandığı) çalıştırılır; yoksa `winget uninstall`. Yönetici izni gerekirse Windows'un kendi onay penceresi çıkar.
- **Spotify:** Premium gerektirmeyen yol: Spotify uygulamasında arama açılır, ilk sonuç çalınmaya çalışılır, medya tuşlarıyla kontrol edilir. Hesap Premium ise Spotify Web API ile doğrudan çalma eklenebilir (açık soru).

### Öğrenme

- **Farklı söyleyiş:** Seçenek düğmesinden seçilen ya da "hayır, şunu demek istedim" ile düzeltilen cümle `%APPDATA%\Sevil\ogrenilenler.json`'a eklenir. Model arka planda yeniden eğitilir (birkaç saniye).
- **Yeni yetenek:** Bilinmeyen istekler tarih ve metinle `%APPDATA%\Sevil\bilinmeyenler.md`'ye yazılır. Kullanıcı bir Claude oturumunda "listeye bak" deyince Claude kodu yazar, Gemini örnek cümleleri üretir.
- **Eğitim verisi:** depoda `data/intents/*.json`, her komut için en az 40 elle yazılmış örnek (Claude + Gemini). Bir betik bunları otomatik yazım hatalarıyla (harf düşürme, yer değiştirme, Türkçe karaktersiz) çoğaltır.

### Arayüz

- WPF, kenarlıksız, yarı saydam koyu kutu; camgöbeği/turkuaz parlayan halkalar, hafif dönen HUD çizgileri, ince yazı tipi. Görseller öncelikle XAML vektörleriyle çizilir; Gemini simge ve arka plan görseli dener, olursa kullanılır.
- Durumlar: bekliyor, düşünüyor (halka döner), başarı (yeşilimsi parlama), hata (turuncu), onay bekliyor (Evet/Hayır düğmeleri).
- Ayarlar penceresi: kısayol tuşu, kutunun konumu, ses düzeyi, takma adlar, eşikler, Windows ile başlatma.

### Sesler

- Açılış, dinleme, başarı, hata, onay sesleri. Gemini bir Node WAV sentez betiği yazar, Claude gözden geçirip çalıştırır; WAV dosyaları depoya girer.

### Ses ile kullanım (2. adım)

- Kutudaki mikrofon düğmesi ya da kısayola basılı tutma ile konuşma. Yerel Whisper (`Whisper.net`, küçük model) sesi yazıya çevirir, sonra aynı anlama katmanından geçer. İsteğe bağlı Türkçe sesli cevap (Windows'un kendi sesi).

### Proje yapısı

```
D:\sevil
  src/Sevil.App        WPF arayüz, kısayol, tepsi simgesi
  src/Sevil.Core       normalleştirme, özellikler, sınıflandırıcı, ayrıntı çıkarma (arayüzden bağımsız)
  src/Sevil.Actions    Windows işleri (aç, kaldır, ses, Spotify...)
  tests/Sevil.Tests    birim testleri + doğruluk testi
  data/intents          eğitim örnekleri
  assets/sounds         sesler
  scripts/              model indirme, veri çoğaltma
```

### Bağımlılıklar (yeni proje, kurulum gerektirmeyen NuGet paketleri)

- `Microsoft.ML.OnnxRuntime` (anlam modeli), `Microsoft.ML.Tokenizers` (modelin kelime bölücüsü), test için xUnit. Ses adımında `Whisper.net`.
- Bilgisayara ayrıca program kurulmaz.

### Başarı ölçütü

- Ayrı tutulan, eğitimde görülmemiş ve yazım hatalı test cümlelerinde komut doğruluğu en az %90.
- Yazılı komutta tuşa basıştan işin başlamasına kadar 1 saniyenin altında; model ilk açılışta belleğe yüklenir.
- Kaldırma ve kapatma testlerde onaysız asla çalışmaz.
- README (Türkçe + İngilizce), ekran görüntüleri ve kısa bir GIF; MIT lisansı.

## Claude'un verdiği küçük kararlar

- Program kapatma önce pencereyi düzgün kapatmayı dener, 3 saniyede kapanmazsa sorar ("Zorla kapatayım mı?").
- Ekran görüntüsü `Resimler\Ekran Görüntüleri`'ne kaydedilir ve panoya kopyalanır.
- Zamanlayıcı dolunca S.E.V.I.L kutusu açılır ve ses çalar; S.E.V.I.L kapalıysa zamanlayıcı kaybolur (ilk sürümde kalıcı değil).
- Kısayol tek tuş da olabilir (örneğin klavyedeki makro tuşu); ayarlardan tuşa basılarak atanır.
- Anlam modeli Hugging Face'teki hazır ONNX sürümünden indirilir; indirme bozulursa betik açık bir hata verir.
- Gemini'ye sadece örnek cümle, ses ve görsel işi gider; kullanıcının kişisel bilgisi gitmez.

## Uygulayıcıya kalanlar

- Hedef .NET sürümü (10 LTS ya da kurulu 11), anlam modelinin tam seçimi ve boyutu (doğruluk testine göre), eşik değerleri, sınıflandırıcının ayrıntıları, HUD animasyonlarının ayrıntısı.
- Çalışma sırası: önce anlama katmanı ve doğruluk testi, sonra işler, sonra arayüz, en son sesler ve README.

## Açık sorular (kullanıcıya)

1. Spotify hesabın Premium mu? Premium'sa şarkı doğrudan çalar; değilse arar ve ilk sonucu çalmaya çalışır.
