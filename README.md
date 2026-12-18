# parlak i2

Windows’ta her monitörün parlaklığını ve gece ışığını ayrı ayarla. Örneğin bir ekranda renkleri olduğu gibi bırakırken diğerinde akşamları daha sıcak bir okuma ışığı kullanabilirsin.

**[Windows x64 için indir](https://github.com/rehondy/parlak-i2/releases/latest/download/parlak-i2-windows-x64.zip)** · [Sürümler](https://github.com/rehondy/parlak-i2/releases)

![İki ekranlı örnek panelde solda gece ışığı kapalı, sağda Okuma profili açık](panel.png)

## Başlarken

1. Windows 10 veya 11 (x64) üzerinde ZIP dosyasını bir klasöre çıkar. Uygulama .NET Framework 4.8 kullanır.
2. **parlak i2.exe** dosyasını aç. Kurulum sihirbazı, hesap veya Twinkle Tray gerekmez. Bu sürüm dijital olarak imzalanmamıştır.
3. **Ekranları tanı** düğmesi her ekranda numarasını kısa süre gösterir. Kartlar soldan sağa sıralanır. Ek ekranlar için üstteki sayfa düğmesini kullan.
4. **Parlaklık** sürgüsünü hareket ettir. Seçili sürgüyü sağ ve sol ok tuşlarıyla birer puan değiştirebilirsin. Donanım destekliyorsa panel kısa bir beklemenin ardından monitörün bildirdiği değeri gösterir.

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

## Veriler ve derleme

Uygulama ağ bağlantısı kurmaz ve Windows başlangıcına otomatik eklenmez. Gece ışığı tercihleri ve yerel ekran kimlikleri yalnızca **%LOCALAPPDATA%\ParlakI2\ekranlar.json** içinde tutulur. Paylaşırken yalnızca sürüm ZIP’ini gönder.

Kaynak koddan derlemek için Windows PowerShell’de depo klasöründe aşağıdaki komutu çalıştır.

~~~powershell
.\build.ps1 -Test
~~~

Çıktı **dist\parlak i2.exe** dosyasıdır. Testler saat aralıklarını, parlaklık ölçeğini, renk dönüşümünü ve panelin açılışını denetler. Fiziksel parlaklık ayarlarını değiştirmez. Donanım doğrulaması için her monitörde birer kademe değişiklik yapıp diğer ekranın değerini ve monitör menüsünü kontrol et.
