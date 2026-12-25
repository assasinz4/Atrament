# Atrament · Project Serein

*One workspace. Every form of knowledge.*

**Local-first. AI-free. Yours.** Windows önizlemesi 0.9.8 Preview. Önce eski Atrament penceresini kapatın. [Atrament.exe](out/Atrament-0.9.8/Atrament.exe) dosyasını çalıştırın; otomasyon ve kardeş uygulama entegrasyonu için [serein.exe](out/Atrament-0.9.8/serein.exe) CLI aracı aynı klasördedir. Bilgisayarda .NET 10 çalışma zamanı gerekir. Uygulama dosyalarını ve Dictionaries klasörünü birlikte tutun. Kaynaktan derleme için [DEVELOPMENT.md](DEVELOPMENT.md) belgesine bakın.

**0.1–0.9.5 kullanıcıları** için ilk açılışta aynı klasöre eski sürümün tarihli bir kopyası kaydedilir. Yedekleme başarılı olursa şema sürüm 13'e yükselir. 0.9.6 ve 0.9.7 dosyaları doğrudan açılır.

Atrament yapay zekâ içermez. Arama, hesaplama ve bağlantı takibi bilgisayarınızda açık kurallarla çalışır. Uygulama verilerinizi sunucuya göndermez. Haricî model, sohbet arşivleme modülü veya sağlayıcı ayarı yoktur.

## 0.9.8 · Yazı alanı ve kayıt güvenliği

- **Çalışma alanı oluştur** penceresinde dosya yolu ve isteğe bağlı şifreleme birlikte bulunur. **Konum seç…** ile klasör ve dosya adı seçilebilir. **İçe aktar** menüsünden belge veya klasör seçilir.
- **Parola değiştir / şifresiz kopya** ayrı bir dosya oluşturur. Yeni parolayı kullanmak için yeni kopyayı açın. Kutunun işaretini kaldırırsanız kopya şifresiz olur. Özgün dosyanın parolası değişmez.
- **Şimdi yedekle** komutu son beş kopyayı çalışma alanının yanındaki `.backups` altında saklar. **Yedek geçmişi** son başarılı kayıt zamanını ve kopyalanabilir dosya yollarını gösterir. Yedeklemeyi kullanıcı başlatır. Önceki sürümlerin kopyaları korunur.
- Dar pencerede sayfa bilgileri sağ üstteki düğmeyle yazının üzerinde geçici olarak açılır. Belgeye tıklamak paneli kapatır. Sığmayan biçim araçlarını **…** menüsünde bulabilirsiniz. **Ayarlar → Seçimde biçimlendirme çubuğu** fareyle metin seçtiğinizde küçük bir araç çubuğunu gösterir.
- Sekmeyi sağ tıklayarak sabitleyin. Aynı gruptaki sekmeleri sürükleyerek sıralayın. **Ctrl+Shift+T** son kapatılan sekmeyi açar. **Ctrl+Shift+P** son kullanılan sayfaları ve komutları listeler. Sonuçları daraltmak için başlık, klasör veya kısayol yazın. Tek tıklama ya da Enter seçimi çalıştırır.
- Mini pencerede çakışma olursa açık tutulan taslağı kayıtlı metinle karşılaştırabilir, düzenlemeye dönebilir veya ayrı bir sayfa olarak saklayabilirsiniz. Taslak kopyası belge bloklarını içerir.
- Tabloya odaklanınca satır ve sütun araçları görünür. Silinen hücreye doğrudan başvuran formüller `#REF!` gösterir. Hücreyi seçerek açıklamayı, **Ctrl+Z** ile önceki tabloyu görebilirsiniz.
- Gömülü Kanban ve grafikler tam pencerede aynı özellik ve filtrelerle açılır. Boş paragrafta **/** ile eklediğiniz görünüm o paragrafın yerini alır. Atlas matrisinde sütun araması ve ileri/geri düğmeleriyle 40’tan sonraki varlıklara erişebilirsiniz.

## 0.9.7 · Arayüz Cilası, Komut Paleti & Güçlü Araçlar

- **Komut Paleti (`Ctrl+Shift+P`) & `/` Slash Menüsü:** Tüm komutlara ve sayfalara tek kutudan erişin; boş paragrafta `/` yazarak başlık, görev, kod bloğu, tablo, tuval veya canlı Kanban/Grafik ekleyin.
- **3 Sekmeli Sağ Denetçi & Varlık Şema Seçicileri:** Özellikler, Bağlantılar ve Anahat sekmeleri; `Doğrulama kuralı` sayfalarında `enum:Seçenek1|Seçenek2` tanımlanan alanlar için hazır açılır menüler.
- **Gelişmiş Hesap Tablosu & Formüller:** Siyah odak hücresi ve gri sağ boşluk düzeltildi; satır/sütun ekleme ve silme (formül kaydırmalı), ok tuşlarıyla gezinme, `IF`, `ROUND`, `FLOOR`, `CEIL`, `CLAMP` fonksiyonları.
- **Dünya Atlası Görünüm Matrisi & Hızlı Önizleme:** Sahne × Karakter/Sır matrisi (erken spoiler uyarılı), Master-Detail sağ önizleme bölmesi, kesilmeyen filtre çubuğu ve tek sorguda hızlı istatistik/galeri.
- **Gömülü Canlı Kanban / Grafik, Kelime Bazlı Diff & Veri Güvenliği:** Sayfa içine canlı Kanban ve Grafik blokları gömme; renkli kelime bazlı sürüm karşılaştırma; kalıcı silme / Çöp kutusunu boşaltma; Parola değiştirme / şifresiz kopya; `.backups/` klasöründe son 5 kopyalı yedek rotasyonu; zengin biçimli A4 önizleme; Harita nokta geri alma/şekil silme ve Tuval `Yinele` + `Ctrl+Tekerlek` yakınlaştırma.

## 0.9.6 · Project Serein Hub

- **Eşzamanlı salt-okunur erişim (`WAL` + `OpenReadOnly`):** Atrament açıkken gelecekteki Serein Harita, Serein Dil uygulamaları veya `serein.exe` CLI aynı `.atrament` çalışma alanını canlı ve güvenli şekilde okuyabilir.
- **Uygulama eklenti deposu (`app_data`) ve özel blok koruması:** Kardeş uygulamalar şemayı kırmadan sayfalara kendi yapısal JSON verilerini (`app_data`) ve özel `serein.*` bloklarını bağlayabilir; çift sayfa birleştirme (`redirects`), yedekleme ve JSON aktarımı bu verileri korur.
- **Headless CLI (`serein.exe`) ve `SereinPatch/1`:** `info`, `search --all-worlds`, `validate`, `export-md --bundle`, `export-json`, `import-json`, `app-data`, `apply-patch --dry-run` ve `compact` komutları; ayrıca `atrament://page/<uuid>` derin bağlantı desteği.
- **FTS5 tam-metin arama, PDF metin indeksleme ve tüm dünyalarda arama:** Eklenen/açılan PDF dosyalarının metinleri otomatik indekslenir ve `Ctrl+K` veya **Tüm dünyalarda ara** ile aranabilir.
- **Obsidian/Markdown çift yönlü köprü & Kaynak Paketi:** YAML frontmatter ayrıştırma, 5.000 dosyaya kadar iptal edilebilir klasör içe aktarma, çapraz `[[wikilink]]` çözümleme, klasör yapılı Markdown dışa aktarma, tek dosya **Kaynak Paketi (`.md`)** çıktısı ve **JSON'dan çalışma alanı içe aktarma**.
- **Ölçek ve bakım:** Artımlı blok kaydetme, **128 MiB** ek sınırı, **500 × 26** hesap tablosu kapasitesi ve kullanılmayan ekleri temizleyen **Çalışma alanını sıkıştır (`VACUUM`)** aracı.

## 0.9.5 · Uyarlanabilir arayüz

**Ayarlar → Arayüz ve görünüm** galerisinde Windows Fluent, macOS, GNOME, KDE Plasma, Cinnamon ve Atrament Classic arasından seçim yapabilirsin. Her tasarımın açık, koyu ve sistem seçenekleri vardır. Galeri ilk açılışta ve başlangıç ekranında da kullanılabilir.

## 0.9.3 · Çalışma alanı şifreleme

Açılış ekranından şifreli bir çalışma alanı oluşturabilir veya açık çalışma alanının şifreli kopyasını alabilirsin. Parolayı açılışta girersin. Şifreli çalışma alanının yedekleri aynı parolayı kullanır.

## 0.9.2 · İç bağlantılar ve bağlantı haritası

Metinde `[[` yazın veya Ctrl+L ile bağlantı seçicisini açın. `[[Sayfa#Başlık|Etiket]]` ile belirli bir bölüme bağlanın. Gelen ve giden bağlantılar solda listelenir. Ctrl+G ile haritayı üst çubukta bir sekme olarak açın. Harita sekmesini sağ tıklayarak ayrı pencereye taşıyabilirsiniz. Bir sayfaya sağ tıklayıp **Yerel bağlantı haritası** ile komşularını inceleyin. [Kullanım kılavuzu](KILAVUZ-0.9.md) diğer kısayolları açıklar.

## 0.9.1 · Tek belge akışı

Metni doğrudan yazın. Satır başında `## ` yazarsanız ikinci düzey başlık, `- ` yazarsanız liste oluşur. `**kalın**` ve `*italik*` ifadeleri tamamlandığında biçimlenir. Markdown düğmesi veya Ctrl+Shift+M ile kaynağa geçip geri dönebilirsiniz. Düzenlenebilir olarak alınan Markdown belgeleri, tıpkı araç çubuğuyla yazılan metinler gibi başlık, paragraf, görev, alıntı ve tablo bloklarına dönüşür.

## 0.9 · Yazma ve düzenleme

**Araçlar** menüsünden tuvale, Kanban'a, grafiklere, kayda ve sayfalı önizlemeye ulaşabilirsiniz. **Web Clipper** editörün sağ tık menüsündedir. Ctrl+F açık sayfada arama yapar. Paragraf, başlık, dipnot, çoklu blok seçimi ve biçim boyacısı için **¶** düğmesini kullanın. [Kullanım kılavuzu ve sınırlar](KILAVUZ-0.9.md).

## 0.8 · Başlangıç, içe aktarma ve düzen

**Başlangıç ekranı** son dosyaları ve tema seçimini gösterir. Bir çalışma alanı açın, oluşturun veya var olan bir alanın kopyasını alın. Çarpı yalnızca son kullanılanlar listesinden kaldırır. Açılışta son alanı geri yüklemek için Başlangıç ekranıyla aç seçimini kaldırın. Çalışma alanı menüsünden başlangıca dönebilirsiniz.

**Belgeleri içe aktar** ile dosyaları, **Klasörü içe aktar** ile bir dizini seçin veya dosyaları ve dizinleri pencereye bırakın. Dönüştürme ve özgün dosyaları ek olarak saklama seçenekleri aynı pencerededir. Başlangıç ekranında yeni çalışma alanının dosya adı otomatik doldurulur. İsterseniz **Klasör seç** ile kayıt konumunu değiştirin. **Kaydet ve içe aktar** düğmesi yeni alanı oluşturup açar. Aynı adlı bir dosya varsa farklı bir ad yazın. Hiçbir dosya dönüştürülemezse raporu inceleyebilir ve aynı pencereden ek olarak saklamayı seçebilirsiniz. Her dosya ayrı bir sayfa olur. Klasör yapısı korunur. DOCX, XLSX, Markdown, TXT, CSV, RTF, ODT, ODS ve HTML desteğinin sınırları için [biçim tablosuna](SUPPORTED_FORMATS.md) bakın. İçe aktarma raporunu kontrol edin. Asıl dosyayı ayrıca saklamak için ek seçeneğini kullanın.

**Sayfa ağacı** başlığındaki oktan veya bir sayfanın sağ tık menüsünden klasör oluşturun. Satırın ortasına bırakmak sayfayı içeri taşır. Üst ve alt çizgiler aynı düzeyde sıralama yapar. Bir üst düzeye taşı komutu sağ tık menüsündedir. Son taşımayı Ctrl+Z ile geri alın. Klasörler de içerik tutabilir.

**Sayfa başvuruları** özellik türünde birden fazla sayfa seçebilirsiniz. Seçim grafiğe ilişki eklemez. Yıl ve bakış açısı süzgeçleri tarihli değerleri etkiler. Sol listedeki arama için başlık okundan, Atlas sorgusunda ise süzgeçlerin altından Sonuçları sayfaya ekle komutunu seçin. Canlı tablo, sorgu tanımını saklar.

**Şablon olarak kaydet** sayfa menüsünde yer alır. Yeni kopya oluştururken korunacak değerleri işaretleyin. Bağlantı ve başvurular için ayrıca onay verin. İşareti kaldırılan özellik tanımları boş olarak kalır.

**Ayarlar → Güncellemeler** bölümünde Stable veya Preview kanalını seçin. Otomatik denetim isteğe bağlıdır. Hazır bir yayın sunucusu veya güven anahtarı bulunmadığından önce güvenilir bir yerel yayın dizini veya HTTPS adresi ve yayıncının açık anahtarı gerekir. [Güncelleme protokolü](UPDATES.md).

## 0.7 · Belgeler arasında çalışma

- **Sayfaya aktar** komutunu seçili metinde sağ tıklayarak veya bloğun üç nokta menüsünden açın. Hedef seçin ya da yeni sayfanın adını yazın. Blok sayısını, kopyalama veya taşıma işlemini ve kaynakta kalacak içeriği seçin. Metindeki canlı başvuru ayrı bir blok olarak gösterilir.
- **Hedef olarak kopyala** ile bir blok veya hücre seçin. Ardından başka bir bloğun menüsünden bağlantı ya da canlı başvuru ekleyin. Seçili sözcüklere de hedef bağlantısı verebilirsiniz. Bu hedef, çalışma alanı veya dünya değişene kadar geçerlidir. Bağlantıyı Ctrl+tıklama ile açın. Sağdaki gelen bağlantılarda metin bağlamı görünür.
- **Sayfa adına ya da sekmeye sağ tıklayın.** Mini düzenleyici, kesintisiz görünüm ve yan yana düzenleme buradan açılır. İlk seçilen sayfa en başta gelir. Sağ tıkla bağlantının hedefini de mini düzenleyicide açabilirsiniz. Sekmeler arasında Ctrl+Tab ve Ctrl+Shift+Tab ile geçin.
- **Alt+← ve Alt+→** ile gezin. Geçmiş için sekme çubuğundaki oka sağ tıklayın veya basılı tutun. Normal kapatmada sekmeler ve son konum bu bilgisayara kaydedilir. Sayfa listesi başlığındaki oktan sıralamayı seçin. Sağ tıkla kardeş sayfaları taşıyın.
- **Belge anahattı** bölümünde başlığa tıklayın veya başlığı sürükleyip bölümü taşıyın. Dönüştür menüsü paragraf, başlık, alıntı ve görev arasında geçiş yapar. Sayfa seçeneklerinden kilidi etkinleştirin. Kilit yanlışlıkla düzenlemeye karşıdır.
- **Ctrl+H** önizlemesinde istediğiniz eşleşmelerin işaretini kaldırın. Kilitli sayfalarda değişiklik yapılmaz. Hücre menüsünde bir aralık kopyalayabilir, başlangıç hücresine Ctrl+V ile yapıştırabilirsiniz.
- **Düzenlenebilir kopya al** ile DOCX, XLSX, Markdown veya TXT içeriğini sayfaya alın. Özgün dosyayı saklamak için ataç düğmesini kullanın. Belgeyi dışa aktar komutunda yeni bir dosya adı ve uzantısı seçin. XLSX çıktısı yalnızca tabloları içerir. [Biçim desteği](SUPPORTED_FORMATS.md) dönüşüm sınırlarını açıklar.
- **PDF ve notlar** için dosyayı ataçla ekleyin. İsterseniz metinden bir bölüm seçin, işaret türünü belirleyin, yorumunuzu yazın ve belgedeki alanı fareyle çizin. Sayfa veya işaretin bağlantı düğmesi hedefi seçer. PDF dosyası değişmez.

## 0.6 · Yazma ve bağlantılar

Sağdaki Sayfa bilgileri paneli ilk açılışta görünür. Sağ üstteki düğmeyle kapatabilirsiniz. Panel ve sol kenar çubuğu tercihleri bu cihazda saklanır.

Metin, başlık, görev veya alıntı içinde metni seçip sağ tıklayın. Mevcut sayfaya bağlayın veya yeni bir sayfa oluşturun. Varlık türü ata, seçili metin için uygun bir sayfa yoksa boş bir sayfa oluşturur. Tek ve uyumlu bir eşleşme varsa onu kullanır. Birden fazla seçenek varsa hedefi siz seçersiniz. Yalnızca seçtiğiniz ifade bağlanır. Altı çizili bağlantıyı Ctrl+tıklama veya sağ tık menüsünden açabilirsiniz. Özellik ata, seçili metni açık sayfanın özellik değeri olarak kullanır.

Ayarlar → Yazım denetimi menüsünden Türkçe, İngilizce veya Kapalı seçin. Noktalı çizgiyle işaretli sözcüğe sağ tıklayarak düzeltmeyi seçebilir, sözcüğü geçici olarak yoksayabilir veya dile özel sözlüğe ekleyebilirsiniz. Kişisel sözlükler aynı cihazda, uygulama verileri içindeki words-tr.txt ve words-en.txt dosyalarında tutulur.

Tablo altındaki boşluğa tıklamak sıradaki paragrafa geçer. Paragraf yoksa oluşturur. Son satırda Enter veya aşağı ok, son hücrede Tab ve herhangi bir hücrede Ctrl+Enter aynı işi yapar.

## Çalışma alanı ve düzenleme

- **Ctrl+H** ile sayfaları seçin. Gerekirse Tüm dünyalar ve Tümünü seç kutularını işaretleyin. Bul ve değiştir, ortak özellik, kategori, kanon, tür, EPUB ve metin arşivi aynı pencerededir. Önizlemeden sonra Uygula düğmesine basın. Son işlemi geri almak için sol üstteki çalışma alanı menüsünü açın. Sonradan değişen bir kayıt varsa geri alma işlemi durur.
- **Dünyalar** menüsünde yeni bir ad yazmak bağımsız bir dünya oluşturur. Var olan bir dünyaya geçmek için ad kutusunu boş bırakın. Ana dünyadaki içerik eski sürümden gelir. Sekme ve pencere düzenleri menüsünde geçerli düzeni adlandırıp kaydedebilir veya kayıtlı düzenlerden birini seçebilirsiniz.
- **Sayfanın üç nokta menüsü** üzerinden Sayfa düzeni ve yazı sistemi bölümünü açın. Bir temel sayfa, yüklü font, yön, özel alfabe, boyut ve genişlik seçebilirsiniz. Değişiklik kaydını açmak sonraki kayıtların önceki sürümlerini saklar. Yorumlar ve karşılaştırma bölümünde sayfa, blok veya alıntıya yorum ekleyebilir ve eski metni geri yükleyebilirsiniz.
- **F11** odak moduna geçer. Esc ile çıkın. Eklenen bir dosyanın üç nokta menüsünden kaynak dosya takibini açmak için aynı içerikteki yerel dosyayı seçin. Dosya sayfa açılırken, uygulamaya dönünce veya elle kontrol edilir. Kaynak değiştiğinde saklanan kopya değişmez.
- **İlişki ağacı** ve grafik yalnızca elle oluşturduğunuz bağlantıları kullanır. Bağlantı formundaki Bağımlılıklar ve görünürlük bölümünde yön, kullanım ve açıklayıcı alanlar bulunur. Örneğin bir nesnenin farklı dönemlerdeki sahiplerini belirtmek için her sahip için ayrı tarihli bir bağlantı ekleyin. Adı ve yönü siz belirlersiniz.
- **Atlas** içindeki görünüm listesinden Dinamik sorgu, Hikâye akışı veya Bağlantısız sayfalar seçeneklerini açabilirsiniz. Bakış açısı filtresi etiketsiz bilgileri ve seçtiğiniz bakış açısını gösterir. Bir metin özelliğini belirli yıllarda kullanılacak ad olarak işaretleyebilirsiniz. Tekrarlanan olaylar için Rol ve tarih ekranında yıl aralığı ve toplam tekrar sayısı girin.
- **Hesaplanan özellik** için bir işlem ve sayısal alan adı seçin. Bağlantı adı boşsa geçerli sayfa üzerinde çalışır. Ad belirtirseniz yalnız o adla tanımladığınız giden bağlantıların hedefleri hesaba katılır. Kalıtım ve sorgular Atlas'ta görünür. Başlangıç sayfasındaki bağlantılar otomatik devralınmaz.
- **Özel dışa aktarımlar** wiki yayın süzgecinden geçmez. EPUB ve ZIP tam yedek değildir. Tüm dünyaları, dosyaları, notları ve kayıt geçmişini saklamak için yerel çalışma alanı yedeği alın.

[Kapsam değişiklikleri](SPECIFICATION-III.md)

## Dünya atlası

Ayarlar → Profil ve modüller → Dünya kurma → Kaydet. Başka bir profilde yalnızca Dünya atlası kutusunu da açabilirsiniz. Özellikler ve ilişkiler için Varlıklar, Sayfa bağlantıları ve Tarih ve kanon seçeneklerini açık tutun. Üst çubuktaki Dünya atlası düğmesi veya Ctrl+J ile açın. Ctrl+Q hızlı notu gelen kutusuna kaydeder.

**Örnek bir tarih kurun.** Yeni bir sayfa açıp adını Kuzey Takvimi yapın. Atlas → Rol ve tarih içinde Takvim seçin. Ay uzunluklarını `20,25,15`, çağ adını ve başlangıç yılını girin. Bir karakter sayfasına doğum yılı ve takvim verin. Bir olay sayfasını karakterin tarihine bağlayıp yıl farkına 20 yazın. Karakterin tarihi değiştiğinde olayın tarihi de değişir. Bağlı tarih, bağımsız yıl alanının yerini alır.

- Dünya durumu ve Zaman çizelgesi görünümlerinde yıl girip Uygula düğmesine basın. Tarihsel filtre ortak yıl eksenini kullanır. Boş bırakınca bütün yıllar görünür. Özellik ve bağlantı formundaki Bağımlılıklar bölümünden geçerliliği olaylara bağlayabilirsiniz. Bir değerin yaş olarak hesaplanması için kaynak karakteri ve Yaş seçeneğini işaretleyin.
- Harita için sayfaya ataçla resim ekleyin. Atlas → Harita içinde geometri türünü, adı, katmanı, varsa hedef sayfayı ve geçerlilik yıllarını seçin. Resme tıklayarak nokta ekleyin. Kaydet düğmesi şekli resimden ayrı saklar. Bağlı bir görsele tıklamak hedef haritayı açar. Geçmiş değişiklikler için ayrı tarih aralıklarıyla yeni şekiller kaydedin.
- İlişki şemasında bağlantı adına göre filtreleyin. Aile ve hanedanlar için ebeveyn, evlilik ve ardıllık bağlantılarını kendiniz tanımlayın. İlişkilerin adını, yönünü ve kullanımını siz girersiniz. Metin veya ad benzerliği bağlantı oluşturmaz.
- Eserler ve olay örgüsü görünümü sayfaları anlatı sırasına göre dizer. Kitap, bölüm ve sahneleri alt sayfalarla düzenleyin. Görünümler ve kaynaklar için bağlantı kullanımını seçin. Araştırma kaynağı ve sözlük maddesi rollerine telaffuz, dil, yazar, sayfa numarası gibi özellikler ekleyin.
- Kural oluşturmak için Doğrulama kuralı rolündeki bir sayfanın Kategoriler alanına hedef türü yazın. Her özellik adı o tür için zorunludur. Değer olarak `!` girilirse tam bir kayıt beklenir. Tamamlandı kutusu kuralı devre dışı bırakır. Tutarlılık raporunda gösterilen kodları hedef sayfanın İstisna kodları alanına ekleyebilirsiniz.
- Senaryolar görünümünden dal oluşturun, üstten seçin ve Rol ve tarih ile farklı bir tarih deneyin. Dünya durumunu karşılaştırın. Senaryolar görünümünde yalnız seçtiğiniz sayfalar ana kayda uygulanır. Ana veri değişmişse işlem durur. Atlas içinden normal sayfa düzenleyicisine geçerseniz ana kaydı düzenlersiniz.
- Üç nokta menüsünde şablondan üretim, rastgele gezinme, ad üretme ve statik wiki çıktısı vardır. Ad üreticisi açık sayfanın paragraflarını kullanır. Örneğin ilk satıra `Al|Bel`, ikinciye `ra|en` yazın. Aynı giriş ve başlangıç sayısı aynı sonucu verir.
- Wiki için sayfalara yayın izni verip açıklanacakları bölümü girin. Dışa aktarma penceresinde sayfaları seçin. Bağlantıların kendi açıklanma bölümü de girilmiş olmalıdır. Seçilen sayfaların tüm düz metin paragrafları, başlıkları ve alıntıları görünür. Önizlemeyi kontrol edin. HTML dosyası yerel olarak kaydedilir.

[Kapsam ve kabul ölçütleri](WORLDBUILDING.md) · [Sürüm sınırları](KNOWN_LIMITATIONS.md)

## Sayfa ve çalışma alanı araçları

1. Ayarlar → Profil ve modüller menüsünden dokuz profilden birini seçin. Dünya kurma profili tüm araçları açar. Kutuları ayrı ayrı değiştirebilirsiniz. Araçları kapatmak veriyi silmez.
2. Sağ üstteki panel düğmesiyle Sayfa bilgileri bölümünü açın. Tür ve etiketler alanına özel bir tür yazın veya ok ile örnek seçin. Türü boş bırakarak normal sayfaya dönebilirsiniz.
3. Özellik ekle ile değer ve kaynak girin. Tarih modülünde ilk ve son yıl dahildir. Boş sınır açık uçludur. İki farklı anlatım için aynı adla iki kayıt oluşturun. Yılı uygulayarak belirli bir dönemi inceleyin. Bilgi geçmişi seçilen sürümün tüm yapılandırılmış alanlarını ve giden bağlantılarını geri yükler.
4. Bağlantı ekle ile bir hedef seçin. Ters yöndeki ad hedefin gelen bağlantılarında görünür. Aynı adı iki yönde kullanabilirsiniz. Atıf zinciri doğrudan ve dolaylı sayfaları listeler.
5. Editörün ızgara düğmesiyle tablo ekleyin. A1 ve A2 hücrelerine 120 ve 100, A3'e `=SUM(A1:A2)` yazın. Hücreden çıkınca 220 görünür. B1 için `=A3/2` yazın. Başka bir tablodan değer almak için boş hedef hücreyi seçip tablonun zincir düğmesini kullanın. Bu işlem hedef hücrenin içeriğini değiştirir. Ctrl+Z ile geri alınabilir.
6. Çalışma alanı menüsündeki JSON çıktısı tüm sayfaları, çöp kutusunu, eski yapılandırılmış kayıtları ve ekleri kapsar. Geri yüklemek için yerel .atrament yedeğini kullanın.

## Temel kullanım

İlk açılışta başlangıç ekranı görünür. Varsayılan konum `%LOCALAPPDATA%\Project Serein\Atrament\Atrament.atrament`. Tercihler aynı dizindeki preferences.json dosyasında saklanır. Hesap veya internet bağlantısı gerekmez.

- Üstteki alan adına tıklayıp başka bir dosya oluşturun, açın, yeniden adlandırın veya yedek alın. Yeniden adlandırma ekrandaki adı değiştirir. Yedeği geri almak için kopyasını çalışma alanı olarak açın. Açılan dosyaya doğrudan yazılır.
- Sayfayı soldan açarak sekmelere ekleyin. Yıldızın yanındaki üç noktadan alt sayfa oluşturun veya açık sayfayı başka bir sayfanın altına taşıyın. Üst sayfa çöpe taşındığında alt sayfalar görünür kalır. Üst sayfayı geri yüklediğinizde hiyerarşi yeniden görünür.
- Metin, başlık, görev ve alıntı bloklarında bir kelime seçip araç çubuğundan biçim verin. Seçim yoksa biçim geçerli bloğun tamamına uygulanır. Blok sonundaki üç noktadan bloğu taşıyabilir, çoğaltabilir veya kaldırabilirsiniz.
- Ataç simgesiyle dosya ekleyin. İndirme simgesiyle başka bir klasöre çıkarın. Markdown simgesi, açık sayfada kaynak görünümünü değiştirir. Sayfa menüsünden UTF-8 Markdown dosyası ekleyebilirsiniz.
- Yıldız düğmesi sayfayı favorilere ekler. Çöp kutusundaki sayfalar salt okunur. Düzenlemek için geri yükleyin.
- Arama seçili listedeki başlık ve blok metnini tarar. Ayarlar menüsü Türkçe, İngilizce ve üç tema seçeneği sunar.

| Kısayol | İşlem |
|---|---|
| Ctrl+N | Yeni sayfa |
| Ctrl+W | Açık sekmeyi kapat |
| Ctrl+Z / Ctrl+Y | Geri al / yinele |
| Ctrl+B / Ctrl+I / Ctrl+U | Kalın / italik / altı çizili |
| Ctrl+O | Alan aç |
| Ctrl+K | Aramaya git |
| Ctrl+S | Bekleyen değişiklikleri kaydet |
| Ctrl+Enter | Geçerli bloğun altına metin veya görev ekle |
| Enter | Paragrafı imleç konumunda böl ve yeni paragrafta yaz |
| Shift+Enter | Aynı paragrafta yeni satır |
| Ctrl+tıklama | Seçilen metne bağlanmış sayfayı aç |

Yazmaya ara verdikten yaklaşık 400 ms sonra kayıt yapılır. Durum üst sağda görünür. Ani kapanma sırasında henüz kaydedilmemiş son değişiklikler kaybolabilir. Önemli çalışmalarınız için ayrıca yedek alın.

[Özellikler ve sınırlar](KNOWN_LIMITATIONS.md) · [Yol haritası](ROADMAP.md) · [Mimari](ARCHITECTURE.md) · [Veri modeli](DATA_MODEL.md) · [Biçimler](SUPPORTED_FORMATS.md) · [Değişiklikler](CHANGELOG.md) · [Bağımlılıklar](THIRD_PARTY_NOTICES.md)
