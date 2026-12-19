# parlak i2

Windows’ta her monitörün parlaklığını ve gece ışığını ayrı ayarla. Örneğin bir ekranda renkleri olduğu gibi bırakırken diğerinde akşamları daha sıcak bir okuma ışığı kullanabilirsin.

**[Windows x64 için indir](https://github.com/rehondy/parlak-i2/releases/latest/download/parlak-i2-windows-x64.zip)** · [Sürümler](https://github.com/rehondy/parlak-i2/releases)

![İki monitörde Standart modu ve ortak zamanlayıcı ayarları](panel.png)

## Başlarken

1. Windows 10 veya 11 (x64) üzerinde ZIP dosyasını bir klasöre çıkar. Uygulama .NET Framework 4.8 kullanır.
2. **parlak i2.exe** dosyasını aç. Kurulum sihirbazı, hesap veya Twinkle Tray gerekmez. Bu sürüm dijital olarak imzalanmamıştır.
3. **Ekranları tanı** düğmesi her ekranda numarasını kısa süre gösterir. Kartlar soldan sağa sıralanır. Ek ekranlar için üstteki sayfa düğmesini kullan.
4. **Parlaklık** sürgüsünü hareket ettir. Seçili sürgüyü sağ ve sol ok tuşlarıyla birer puan değiştirebilirsin. Donanım destekliyorsa panel kısa bir beklemenin ardından monitörün bildirdiği değeri gösterir.

## Başlangıç ve kısayollar

Panelde **Ayarlar** düğmesine bas veya sistem tepsisindeki ay simgesine sağ tıklayıp **Ayarlar** seç. İki seçenek birbirinden bağımsızdır. İlk kurulumda ikisi de kapalıdır. Durum düğmesine tıkladığında değişiklik hemen kaydedilir.

- **Windows ile başlat** açıkken Windows’ta oturum açtığında gece ışığı tercihlerin yüklenir ve parlak i2 yalnızca sistem tepsisinde çalışır. Paneli açmak için ay simgesine tıkla.
- **Masaüstü kısayolu** masaüstüne bir kısayol ekler. Çift tıklayınca panel açılır. Uygulama tepside çalışıyorsa mevcut pencereyi gösterir.
- Yalnızca elle açmak için ilk seçeneği kapalı tutup ikinciyi aç. Otomatik başlangıcı kapatmak açık uygulamayı sonlandırmaz.

Önce ZIP’i kalıcı bir klasöre çıkar. Kısayollar çalıştırdığın dosyaya bağlanır. Uygulamayı taşırsan yeni konumdan açıp Ayarlar bölümünde **Güncelle** düğmesine tıkla. Windows’ta başlangıç devre dışı bırakılmışsa Görev Yöneticisi’ndeki Başlangıç uygulamalarını da kontrol et.

## Tek tıkla mod değiştir

Ekranları ayrı ayrı ayarla. **+ Mod kaydet** düğmesine bas, örneğin “Akşam çalışması” yaz ve Enter’a bas. Tek sütunlu görünümde düğme **+ Kaydet** olarak görünür.

- **Uygula** — Üst sırada modun adına tıkla. Bağlı ekranların parlaklığı, gece ışığı durumu ve şiddeti birlikte değişir. Diğer sayfalardaki ekranlar da dahildir.
- **Düzenle** — Üç nokta menüsünden **Modları düzenle** seçeneğini aç. Modu yeniden adlandırabilir veya güncelleyebilirsin. Silmek için **Tepsiye gizle** yanındaki **Modu sil** düğmesine bas, listeden modu seç ve silmeyi onayla.
- **Tüm modlar** — Üç nokta menüsü tüm kayıtları listeler. Panel gizliyken ay simgesine sağ tıkla ve **Modlar** menüsünü kullan.
- **Monitör eşleştirme** — Kişisel modlar Windows ekran kimliklerine göre uygulanır. Kayıtta bulunmayan ekran aynı kalır. Kabloyu başka bir porta takmak kimliği değiştirebilir. Böyle bir durumda modu güncelle.

## Mod zamanlaması

1. Üstten bir mod seç. Ekran kartındaki **Başlangıç** veya **Bitiş** düğmesine tıkla.
2. Her iki saati de 24 saat biçiminde ayarla ve **Kaydet** düğmesine bas. Saatlerin altındaki anahtarla zamanlamayı aç veya kapat. Her iki kart da seçili modun ortak zamanlamasını gösterir.
3. Gece yarısını geçen aralıklar kullanabilirsin. Örneğin Gece 22:15–07:00 arasında, Ders 07:00–12:30 arasında çalışabilir. Etkin aralıklar çakışamaz. Anahtarı kapattığında saatler saklanır.

Uygulama açıkken zamanlayıcı, tepside de çalışır. Açılışta ve uyku dönüşünde o saate uygun modu uygular. Zaman aralığı bittiğinde sıradaki mod başlar. Sırada bir mod yoksa uygulama bu oturumda otomatik geçişten önceki ayarlara döner. Elle yaptığın değişiklikler bir sonraki planlı başlangıca kadar korunur.

Yeni modların zamanlaması kapalıdır. 1.4 sürümünden gelen etkin modların bitiş saati bir sonraki etkin modun başlangıcıdır. Tek bir zamanlama varsa önerilen süre sekiz saattir. Saatleri istediğin gibi değiştirebilirsin.

## Parlaklık nasıl çalışıyor?

| Paneldeki gösterge | Etkisi |
| --- | --- |
| Monitör parlaklığı · DDC/CI | Uyumlu harici monitörün kendi parlaklık ayarını değiştirir. |
| Dahili ekran · Windows | Uyumlu dizüstü panellerinde WMI üzerinden parlaklığı ayarlar. |
| Yazılımla karartma | Donanım kontrolü yoksa görüntüyü saydam bir katmanla koyulaştırır. %100 katmanı kaldırır. |

Donanım parlaklığı çıkışta korunur. Yazılımla karartma geçicidir. Panel bu moda geçerse monitör menüsünde DDC/CI seçeneğini kontrol et. Bazı kablolar, dönüştürücüler ve bağlantı istasyonları kontrol komutlarını iletmez. Birden fazla ekranı bağımsız yönetmek için Windows’ta **Genişlet** modunu kullan.

## Gece ışığı

- **Hafif**, **Okuma** ve **Gece** sırasıyla %25, %50 ve %85 sıcaklık uygular. Günlük kullanımda şiddeti ayrıca ayarlayabilirsin.
- **Işıkları kapat** tüm gece ışıklarını kapatır. Donanım parlaklığını değiştirmez.
- **X** paneli bildirim alanına gizler. Ay simgesine sol tıklayarak açabilir, sağ tıklayıp **Çıkış** ile kapatabilirsin.

Renk filtresi önce ekranın gamma eğrisini kullanır. Sürücü izin vermezse renk katmanına geçer. HDR, tam ekran oyunlar, renk profilleri ve Windows Gece Işığı sonucu etkileyebilir. Ortam ışığı sensörü kullanılmaz.

### Tam ekran oyunlar

1.2.1 sürümü, çözünürlük veya yenileme hızı değiştiğinde aynı monitördeki filtreyi ve yazılımla karartmayı korur. Ekran ayarı veya etkin pencere değiştiğinde gamma eğrisini kontrol eder. Filtre yerindeyse yeniden yazmaz. Oyun ya da sürücü renkleri sıfırladığında gece ışığını tekrar uygular. Tam ekran geçişinde kısa bir parlama devam ederse oyunda kenarlıksız pencere modunu deneyebilirsin.

## Güncellemeler
Ay simgesine sağ tıkla ve Güncellemeler menüsünü aç. Şimdi kontrol et seçeneği yeni kararlı sürümü bulur, onayından sonra indirir, kurar ve uygulamayı yeniden başlatır. Otomatik kontrol, açılıştan yaklaşık 12 saniye sonra ve ardından 12 saatte bir çalışır. Bu kontrolü kapatabilirsin. Otomatik kur ve yeniden başlat seçeneği ilk kurulumda kapalıdır. Açarsan yeni sürüm, otomatik kontrolde ayrıca sormadan kurulur.

Uygulama yalnızca rehondy/parlak-i2 deposundaki güncel kararlı Windows paketini kabul eder. GitHub'ın yayımladığı SHA-256 özeti, dosyalar ve uygulama sürümü kontrol edilir. Bu kontrol Windows yayıncı imzası değildir. GitHub'a yapılan isteklerde IP adresi ve uygulama sürümü GitHub'a iletilir. Ekran tercihleri gönderilmez.

ZIP'in tamamını yazma iznin olan ayrı bir klasöre çıkar. Uygulamayı yönetici olarak çalıştırman gerekmez. Güncelleme klasöründe önceki uygulama previous.exe adıyla saklanır. Yeni sürüm açılmazsa uygulamayı kapat, önceki dosyayı ana klasöre parlak i2.exe adıyla geri kopyala. Ayarların kullanıcı profilinde kalır.

### Açılmıyorsa
Windows 10 veya 11 x64 ve .NET Framework 4.8 gereklidir. Uygulama zaten açıksa ay simgesine bak. Bir güvenlik uyarısı görürsen korumayı kapatma. Hata metnini ve Windows sürümünü geliştiriciyle paylaş. Ticari olmayan kullanım lisansı LICENSE.md dosyasındadır.

## Veriler ve derleme

Başlangıç ve masaüstü kısayolları yalnızca mevcut Windows kullanıcı hesabına eklenir. Gece ışığı tercihleri ve modlar **%LOCALAPPDATA%\ParlakI2** klasöründeki **ekranlar.json** ve **modlar.json** içinde saklanır. Modların önceki kaydı **modlar.json.bak** içinde tutulabilir. Paylaşırken yalnızca sürüm ZIP’ini gönder.

Kaynak koddan derlemek için Windows PowerShell’de depo klasöründe aşağıdaki komutu çalıştır.

~~~powershell
.\build.ps1 -Test
~~~

Çıktı **dist\parlak i2.exe** dosyasıdır. Testler mod zamanlamasını, saat çakışmalarını, parlaklık ölçeğini, renk dönüşümünü, panelin açılışını, modların saklanmasını ve uygulanmasını denetler. Fiziksel parlaklık ayarlarını değiştirmez. Donanım doğrulaması için her monitörde birer kademe değişiklik yapıp diğer ekranın değerini ve monitör menüsünü kontrol et.

## Lisans

parlak i2 uygulamasının bu depodan sunulan resmî sürümleri ve projeye ait içerikler [Ticari Olmayan Kullanım Lisansı](LICENSE.md) kapsamındadır. Kişisel ve ticari olmayan kullanım ücretsizdir. Ticari kullanım, satış ve yeniden dağıtım için önceden yazılı izin gerekir. Resmî indirme bağlantılarını paylaşabilirsiniz.

Üçüncü taraf bileşenlerinin kendi lisansları ve daha önce verilmiş izinler saklıdır.