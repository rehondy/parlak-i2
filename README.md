# parlak i2

Windows’ta her monitörün parlaklığını ve gece ışığını ayrı ayarla. Örneğin bir ekranda renkleri olduğu gibi bırakırken diğerinde akşamları daha sıcak bir okuma ışığı kullanabilirsin.

**[Windows x64 için indir](https://github.com/rehondy/parlak-i2/releases/latest/download/parlak-i2-windows-x64.zip)** · [Sürümler](https://github.com/rehondy/parlak-i2/releases)

![İki ekranlı örnek panelde solda gece ışığı kapalı, sağda Okuma profili açık](panel.png)

## Başlarken

1. Windows 10 veya 11 (x64) üzerinde ZIP dosyasını bir klasöre çıkar. Uygulama .NET Framework 4.8 kullanır.
2. **parlak i2.exe** dosyasını aç. Kurulum sihirbazı, hesap veya Twinkle Tray gerekmez. Bu sürüm dijital olarak imzalanmamıştır.
3. **Ekranları tanı** düğmesi her ekranda numarasını kısa süre gösterir. Kartlar soldan sağa sıralanır. Ek ekranlar için üstteki sayfa düğmesini kullan.
4. **Parlaklık** sürgüsünü hareket ettir. Seçili sürgüyü sağ ve sol ok tuşlarıyla birer puan değiştirebilirsin. Donanım destekliyorsa panel kısa bir beklemenin ardından monitörün bildirdiği değeri gösterir.

## Tek tıkla mod değiştir

Ekranları ayrı ayrı ayarla. **+ Mod kaydet** düğmesine bas, örneğin “Akşam çalışması” yaz ve Enter’a bas. Tek sütunlu görünümde düğme **+ Kaydet** olarak görünür.

- **Uygula** — Üst sırada modun adına tıkla. Bağlı ekranların parlaklığı, gece ışığı durumu, şiddeti ve saatleri birlikte değişir. Diğer sayfalardaki ekranlar da dahildir.
- **Düzenle** — Modun adına sağ tıklayarak adını değiştir, mevcut ayarlarla güncelle veya sil. Sürgüleri oynatmak kayıtlı modu değiştirmez.
- **Tüm modlar** — Üç nokta menüsü tüm kayıtları listeler. Panel gizliyken ay simgesine sağ tıkla ve **Modlar** menüsünü kullan.
- **Monitör eşleştirme** — Kişisel modlar Windows ekran kimliklerine göre uygulanır. Kayıtta bulunmayan ekran aynı kalır. Kabloyu başka bir porta takmak kimliği değiştirebilir. Böyle bir durumda modu güncelle.

Ders, Oyun ve Gece başlangıç örnekleridir. Tıklayana kadar hiçbir örnek uygulanmaz. Saatli bir mod seçildiğinde gece ışığı o anki yerel saate göre çalışır. Uygulama açılışta kendiliğinden bir modun parlaklığını uygulamaz.

## Parlaklık nasıl çalışıyor?

| Paneldeki gösterge | Etkisi |
| --- | --- |
| Monitör parlaklığı · DDC/CI | Uyumlu harici monitörün kendi parlaklık ayarını değiştirir. |
| Dahili ekran · Windows | Uyumlu dizüstü panellerinde WMI üzerinden parlaklığı ayarlar. |
| Yazılımla karartma | Donanım kontrolü yoksa görüntüyü saydam bir katmanla koyulaştırır. %100 katmanı kaldırır. |

Donanım parlaklığı çıkışta korunur. Yazılımla karartma geçicidir. Panel bu moda geçerse monitör menüsünde DDC/CI seçeneğini kontrol et. Bazı kablolar, dönüştürücüler ve bağlantı istasyonları kontrol komutlarını iletmez. Birden fazla ekranı bağımsız yönetmek için Windows’ta **Genişlet** modunu kullan.

## Gece ışığı

- **Hafif**, **Okuma** ve **Gece** sırasıyla %25, %50 ve %85 sıcaklık uygular. Günlük kullanımda şiddeti ayrıca ayarlayabilirsin.
- **Saatli** her ekranın kendi başlangıç ve bitiş saatini kullanır. Varsayılan aralık 21.00–07.00’dır. Zamanlama için uygulama açık kalmalıdır.
- **Işıkları kapat** tüm gece ışıklarını kapatır. Donanım parlaklığını değiştirmez.
- **X** paneli bildirim alanına gizler. Ay simgesine sol tıklayarak açabilir, sağ tıklayıp **Çıkış** ile kapatabilirsin.

Renk filtresi önce ekranın gamma eğrisini kullanır. Sürücü izin vermezse renk katmanına geçer. HDR, tam ekran oyunlar, renk profilleri ve Windows Gece Işığı sonucu etkileyebilir. Ortam ışığı sensörü kullanılmaz.

### Tam ekran oyunlar

1.2.1 sürümü, çözünürlük veya yenileme hızı değiştiğinde aynı monitördeki filtreyi ve yazılımla karartmayı korur. Ekran ayarı veya etkin pencere değiştiğinde gamma eğrisini kontrol eder. Filtre yerindeyse yeniden yazmaz. Oyun ya da sürücü renkleri sıfırladığında gece ışığını tekrar uygular. Tam ekran geçişinde kısa bir parlama devam ederse oyunda kenarlıksız pencere modunu deneyebilirsin.

## Veriler ve derleme

Uygulama ağ bağlantısı kurmaz ve Windows başlangıcına otomatik eklenmez. Gece ışığı tercihleri ve modlar **%LOCALAPPDATA%\ParlakI2** klasöründeki **ekranlar.json** ve **modlar.json** içinde saklanır. Modların önceki kaydı **modlar.json.bak** içinde tutulabilir. Paylaşırken yalnızca sürüm ZIP’ini gönder.

Kaynak koddan derlemek için Windows PowerShell’de depo klasöründe aşağıdaki komutu çalıştır.

~~~powershell
.\build.ps1 -Test
~~~

Çıktı **dist\parlak i2.exe** dosyasıdır. Testler saat aralıklarını, parlaklık ölçeğini, renk dönüşümünü, panelin açılışını, modların saklanmasını ve uygulanmasını denetler. Fiziksel parlaklık ayarlarını değiştirmez. Donanım doğrulaması için her monitörde birer kademe değişiklik yapıp diğer ekranın değerini ve monitör menüsünü kontrol et.
