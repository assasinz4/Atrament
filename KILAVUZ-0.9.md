# Atrament 0.9.8 Preview · Windows

Önceki sürüm açıkken aynı dosyayı iki uygulamada açmayın. 0.9.6 ve 0.9.7 dosyaları doğrudan açılır. Daha eski çalışma alanları şema 13'e geçirilirken yanlarına tarihli bir yedek kaydedilir. Sonradan yaptığınız değişiklikler yedekte bulunmaz.

## 0.9.8 · Yazı alanı ve kayıt güvenliği

- **Çalışma alanı oluştur** penceresinde dosya yolu ve isteğe bağlı şifreleme birlikte bulunur. **Konum seç…** ile klasör ve dosya adı seçilebilir. **İçe aktar** menüsünden belge veya klasör seçilir.
- **Parola değiştir / şifresiz kopya** ayrı bir dosya oluşturur. Yeni parolayı kullanmak için yeni kopyayı açın. Kutunun işaretini kaldırırsanız kopya şifresiz olur. Özgün dosyanın parolası değişmez.
- **Şimdi yedekle** komutu son beş kopyayı çalışma alanının yanındaki `.backups` altında saklar. **Yedek geçmişi** son başarılı kayıt zamanını ve kopyalanabilir dosya yollarını gösterir. Yedeklemeyi kullanıcı başlatır. Önceki sürümlerin kopyaları korunur.
- Dar pencerede sayfa bilgileri sağ üstteki düğmeyle yazının üzerinde geçici olarak açılır. Belgeye tıklamak paneli kapatır. Sığmayan biçim araçlarını **…** menüsünde bulabilirsiniz. **Ayarlar → Seçimde biçimlendirme çubuğu** fareyle metin seçtiğinizde küçük bir araç çubuğunu gösterir.
- Sekmeyi sağ tıklayarak sabitleyin. Aynı gruptaki sekmeleri sürükleyerek sıralayın. **Ctrl+Shift+T** son kapatılan sekmeyi açar. **Ctrl+Shift+P** son kullanılan sayfaları ve komutları listeler. Sonuçları daraltmak için başlık, klasör veya kısayol yazın. Tek tıklama ya da Enter seçimi çalıştırır.
- Mini pencerede çakışma olursa açık tutulan taslağı kayıtlı metinle karşılaştırabilir, düzenlemeye dönebilir veya ayrı bir sayfa olarak saklayabilirsiniz. Taslak kopyası belge bloklarını içerir.
- Tabloya odaklanınca satır ve sütun araçları görünür. Silinen hücreye doğrudan başvuran formüller `#REF!` gösterir. Hücreyi seçerek açıklamayı, **Ctrl+Z** ile önceki tabloyu görebilirsiniz.
- Gömülü Kanban ve grafikler tam pencerede aynı özellik ve filtrelerle açılır. Boş paragrafta **/** ile eklediğiniz görünüm o paragrafın yerini alır. Atlas matrisinde sütun araması ve ileri/geri düğmeleriyle 40’tan sonraki varlıklara erişebilirsiniz.

Tek ayırıcı içeren eski değerler ondalık olarak okunur. Örneğin `1.234` değeri 1,234 anlamına gelir. Bin iki yüz otuz dört için `1234` veya `1.234,00` yazın. `1.234.567` de desteklenir.

## Arayüz galerisi

İlk açılışta veya başlangıç ekranında **Arayüz ve görünüm** galerisini açabilirsin. Bir çalışma alanındayken aynı galeri **Ayarlar** menüsündedir. Galeri, işletim sistemine ve Linux masaüstüne uygun önerileri önce gösterir. **Tüm arayüzleri gör** seçeneğiyle altı tasarımdan birini seçip önizleyebilirsin.

Her tasarımın **Açık**, **Koyu** ve **Sistem** ayarı ayrı kaydedilir. **Uygula** dediğinde açık belgeler, etkin sekme ve yazma konumu korunur. macOS üzerinde uygulama komutları Command tuşunu kullanır. Windows ve Linux üzerinde bu komutlar Ctrl tuşunu kullanır.

## Çalışma alanı şifreleme

Açılış ekranından veya çalışma alanı menüsünden **Çalışma alanı oluştur** penceresinde **Şifreli çalışma alanı oluştur** kutusunu işaretleyerek yeni bir dosya açabilirsin. Mevcut bir çalışma alanında **Şifreli kopya oluştur** komutu yeni dosyayı oluşturup açar. Özgün dosya olduğu yerde kalır ve kendi şifreleme durumunu korur.

Şifreli çalışma alanı açılırken parola gerekir. Çalışma alanı menüsündeki **Çalışma alanını kilitle** komutu dosyayı kapatır ve açılış ekranına döner. Parolayı unutursan Atrament dosyayı açamaz.

Sayfalar, ekler ve geçmiş çalışma alanı dosyasında şifrelenir. Atrament'in çalışma alanı yedekleri de aynı parolayla korunur. PDF ve Word gibi dışa aktarımlar ile ses aracının geçici dosyaları şifresiz kaydedilir.

## İç bağlantılar

Biçimli metinde `[[` yazın. Alternatif olarak metin seçip zincir düğmesine veya Ctrl+L'ye basın. Ok tuşlarıyla hedef seçip Enter'a basın. Tab seçili sayfanın başlıklarını listeler. Esc seçimi iptal eder. Bağlantının üzerine geldiğinizde önizleme açılır. Ctrl tuşunu basılı tutarak tıklarsanız hedefe gidersiniz.

- `[[Ada]]` sayfaya bağlanır. Sayfa yoksa kapanış köşeli ayraçları yeni bir sayfa oluşturur.
- `[[Kuzey/Ada#Kale#Kapı|Geçit]]` bağlantısında görünen metin “Geçit” olur. Sayfayı veya başlığı yeniden adlandırdığınızda bağlantının hedefi korunur.
- `[[#` açık sayfanın başlıklarını, `[[##` etkin dünyadaki bütün başlıkları listeler.
- `[[Ada#^` o sayfanın bloklarını, `[[^^` dünya genelindeki blokları arar.
- `[Geçit](Kuzey/Ada.md#Kapı)` gibi göreli Markdown bağlantıları tek bir mevcut hedefle eşleştiğinde bağlanır. Yapıştırma sırasında birden fazla hedefe uyan veya hedefi bulunamayan bağlantılar metin olarak kalır.

## Bağlantı haritası

Gelen ve giden bağlantılar solda, sayfa ağacının altında yer alır. Sağdaki sayfa bilgileri kapalıyken de bu listeyi kullanabilirsiniz.

Sol menüde **Bağlantı haritası** seçeneğine tıklayın veya Ctrl+G tuşlarına basın. Harita, belgelerle birlikte üst sekme çubuğunda açılır. Sol tarafta haritanın filtrelenmiş bağlantıları görünür. Listeden bir bağlantı seçerek hedefine gidebilirsiniz. Ctrl+Tab sekmeler arasında dolaşır. Ctrl+W etkin sekmeyi kapatır.

Haritayı ayrı bir pencerede kullanmak için sekmesine sağ tıklayıp **Ayrı pencereye taşı** seçeneğini seçin veya haritanın sağ üstündeki ok düğmesine basın. Aynı düğme haritayı tekrar sekmelere taşır. Arama ve görünüm ayarları taşıma sırasında korunur.

Düz çizgiler açıkça eklediğiniz bağlantıları gösterir. Yönsüz ilişkilerde ok bulunmaz. Kesik çizgiler başlık, ek ve etiketlerin bağlı olduğu yerleri gösterir. Başlıklar açıkken paragraftaki bağlantı en yakın üst başlıktan çıkar. **Görünüm** menüsünden başlıkları kapatarak sayfalar arasındaki bağlantıları görebilirsiniz.

Bir noktaya tıklayarak sayfayı veya başlığı açın. Sağ tıklayarak mini editörü açabilir veya o sayfanın çevresine odaklanabilirsiniz. Noktayı sürükleyerek taşıyın, boşluğu sürükleyerek gezin ve tekerlekle yakınlaştırın. Home görünümü sığdırır. Düzen değişiklikleri yalnızca açık harita için geçerlidir.

**Yerel** görünümde derinlik 1 doğrudan komşuları, 2 onların komşularını da içerir. Arama kutusunda `path:Kuzey`, `tag:Tarih` veya `has:link` gibi filtreleri kullanabilirsiniz. **Görünüm** menüsünde sayfa referanslarını, etiketleri, bağlantısız sayfaları, ekleri, okları ve isimleri açıp kapatabilirsiniz. Etikete tıklamak ilgili sayfaları süzer. Ayrıca çizgi kalınlığını, bir arama grubunun rengini, düğümlerin birbirini ne kadar ittiğini ve bağlantıların çekim kuvvetini ayarlayabilirsiniz.

## Yazma

| İşlem | Kullanım |
|---|---|
| Sayfa sonunda yaz | Son satırın altındaki boşluğa tıklayın. İmleç boş son paragrafa geçer. Böyle bir paragraf yoksa bir tane açılır. “Yazmaya başlayın…” yalnızca başlığı ve tek paragrafı boş olan belgelerde görünür. |
| Belge içinde ara | Ctrl+F, sonraki sonuç için Enter, önceki için Shift+Enter, kapatmak için Esc |
| Paragraf seç | Yerel metin blokları arasında fareyle sürükleyin. Ctrl+A belge gövdesini seçer. |
| Ayrı blokları taşı | ¶ → Blokları seç. İstediğiniz blokları işaretleyin ve işlem seçin. Aynı yerden çoğaltabilir, silebilir veya metin olarak kopyalayabilirsiniz. |
| Başlık düzeyini değiştir | ¶ → H1–H6 veya Ctrl+Alt+1–6. Anahatta sürüklerken alt başlıklar da taşınır. |
| Paragraf düzeni | ¶ → Paragraf ve dipnot. Hizalama, girinti, satır yüksekliği ve alttaki boşluğu ayarlayın. |
| Biçim boyacısı | Kaynak metinde ¶ → Biçimi kopyala. Hedef metni seçip ¶ → Biçimi uygula. Seçim yoksa biçim tüm paragrafa uygulanır. |
| Canlı blok | Kaynak bloğun üç noktasından Hedef olarak kopyala'yı seçin. Hedef sayfada canlı başvuru ekleyin. Başvurunun menüsündeki Kaynağı burada düzenle'yi kullanın. |
| Görsel | Resim ekinin üç noktasından Görsel yerleşimi'ni açın. Genişlik, hizalama ve resim yazısı seçin. |

Fareyle seçim yan yana gelen paragraflar, görevler, başlıklar ve alıntılar üzerinde çalışır. Çoklu paragraf kopyalama düz metin taşır. Dosya veya tablo içeren seçimleri kaldırmak için Blokları seç komutunu kullanın. Canlı kaynak düzenleme metin bloklarıyla sınırlıdır. Eski, kilitli ve silinmiş kaynaklar üzerine yazılmaz.

## Sayfalı görünüm ve kaynaklar

Ctrl+P ile A4, Letter veya A5 önizlemesini açın. Üstbilgi ile altbilgiyi yazıp Güncelle'ye basın. Kaydet, ayarları o sayfada saklar. Gövde düzenlemesi ana editörde yapılır. Önizleme temel metin ve görsel yerleşimini gösterir. Tablo, özel yazı biçimleri ve çok uzun dipnotlarda basılı sonuç değişebilir. Dinamik sorgular önizlemede yer almaz.

Paragraf menüsünden blok başına bir dipnot ve bir kaynak künyesi yazabilirsiniz. Dipnotlar baştan itibaren numaralanır. Araçlar → Kaynakça oluştur ile künyeleri, özelliklerin kaynak alanlarını ve seçtiğiniz araştırma sayfalarını birleştirin. Numaralı veya alfabetik çıktı belgenin sonuna düzenlenebilir bloklar olarak eklenir. Bu liste anlık bir kopyadır. APA ve MLA biçem motoru içermez.

DOCX çıktısı başlık düzeylerini, paragraf aralıklarını, üstbilgiyi, altbilgiyi, kâğıt boyutunu ve dipnotları taşır. Tüm ek ve çizimleri saklamak için asıl .atrament dosyasını koruyun.

## Bulma ve hatırlama

Ctrl+K ile açılan aramada sözcükleri ve işleçleri birleştirebilirsiniz.

- `type:Karakter tag:aile -canon:taslak` üç koşulu birden uygular.
- `path:"Birinci Kitap" text:"Mavi Ev"` sayfa ağacındaki yolu ve metni süzer.
- `title:Gece`, `file:Gece`, `property:mühür`, `has:task`, `has:sheet`, `has:link` ve `has:canvas` desteklenir.
- Aramayı kaydetmek için Araçlar → Aramayı kaydet. Ctrl+D etkin bloğu işaretler. Ctrl+Shift+D yer imlerini ve hatırlatıcıları açar.
- Hatırlatıcı için blok menüsünden ileri bir tarih ve yerel saat seçin. Bildirimler uygulama çalışırken açık dünyada görünür. Zamanı geçmiş hatırlatıcılar dünya yeniden açıldığında da listelenir.
- Ayarlar → Klavye kısayolları altında listelenen komutları yeniden atayabilirsiniz. Örneğin Ctrl+Shift+F yazın. Metin düzenleme için ayrılmış standart kısayollar korunur.

## Panolar ve grafikler

Araçlar → Kanban, sayfaları seçtiğiniz metin özelliğine göre gruplar. Özellik adını yazın veya seçin. Sütunları virgülle ayırıp Göster'e basın. Kartı taşıdığınızda ilgili sayfadaki özellik değişir. Atanmamış sütununa dönmek bu tekil değeri kaldırır. Çakışan, kaynaklı, tarihe veya bakış açısına bağlı değerler karttan değiştirilmez.

Araçlar → Grafikler seçilen özelliğe göre sayfa sayısını çizer. Bir hesap tablosunun üç noktasından Grafik oluştur ile etiket ve değer sütunlarını seçebilirsiniz. Çubuk ve çizgi grafikler sayısal değerleri, pasta grafik pozitif toplamı olan negatif olmayan değerleri kullanır. Pano ve grafik görünümleri geçicidir. Kartlarla değiştirdiğiniz veriler kalıcıdır.

## Tuval ve çizim

Araçlar → Tuval ve çizim etkin bloğa bağlı tuvali açar. Görsel dosyanın menüsünden de açabilirsiniz. Özgün görsel korunur. Not veya sayfa seçip + Kart ile yerleştirin. Not bırak kipinde boş alana tıklayabilirsiniz. Hedef olarak kopyaladığınız bloğu + Hedef ile kart yapın. Taşı ile kartları sürükleyin. Bağla ile sırayla iki kart seçin. Çizgiler yalnızca görseldir. Kalem renk ve kalınlığını seçebilir, Sil ile çizgi veya kart kaldırabilir, ↘ ile yüzeyi büyütebilirsiniz. Kaydet ile çizimi çalışma alanına ekleyin.

## Web Clipper

Tarayıcıda metin kopyalayın, Atrament’te bir paragrafa sağ tıklayıp **Web Clipper**’ı açın. Başlığı, adresi ve önizlemeyi kontrol edin. Yeni bir araştırma sayfası oluşturabilir veya açık sayfaya ekleyebilirsiniz. Önizleme metnini değiştirirseniz kayıt düz metne dönüşür.

Chrome veya Edge için isteğe bağlı eklenti WebClipper klasöründedir. Tarayıcının uzantılar sayfasında geliştirici moduyla paketlenmemiş uzantı yüklemeyi seçip manifest.json dosyasını içeren klasörü gösterin. Tarayıcıda Kırp ve kopyala düğmesine basın. Seçim yoksa makale veya ana içerik alınır. Sonra Atrament’te sağ tık menüsünden **Web Clipper**’ı açın. Eklenti açık sekmeyi yalnızca çağrıldığında okur ve sistem panosuna yazar. Kaynak adresinin özel bilgi içermediğini kontrol edin. Harici resimler otomatik indirilmez.

## Ses ve Markdown

Araçlar → Ses kaydı ile pencereyi açın. Kaydet düğmesi mikrofonu başlatır. Durdurduktan sonra dinleyebilir ve Sayfaya ekle ile WAV dosyası olarak saklayabilirsiniz. Windows ses aygıtı ve mikrofon erişimi gerekir. Tek kayıt yaklaşık sekiz dakika ile sınırlıdır. Pencereyi eklemeden kapatırsanız geçici kayıt silinir.

### Markdown ile yazma

Yazmaya normal bir paragrafta başlayın. Satır başında `# ` ile `###### ` arasındaki işaretlerden birini, `> `, `- `, `1. ` veya `- [ ] ` yazın. Son boşlukla biçim devreye girer. Listeyi bitirmek için boş maddede Enter'a basın. Kalın için `**sözcük**`, italik için `*sözcük*`, üstü çizili metin için `~~sözcük~~` yazın. Biçimlendirme düğmelerini de aynı paragrafta kullanabilirsiniz.

**Ctrl+Shift+M** veya araç çubuğundaki Markdown düğmesi açık sayfanın metin bloklarını kaynak biçiminde gösterir. Aynı komutla biçimlendirilmiş görünüme dönün. Kaynakta yaptığınız değişiklikler olağan kayıt ve geri alma sisteminden geçer. Tablolar, dosyalar ve canlı başvurular kendi denetimlerini korur.

**Düzenlenebilir kopya al** veya **Belgeleri içe aktar** ile .md ve .markdown dosyalarını açın. Ataç simgesi özgün dosyayı ek olarak tutar. Basit boru çizgili tablolar hücrelere ayrılır. Boyut sınırını aşan veya formül benzeri içerik taşıyan tablolar metin olarak korunur. Kod çitleri içinde Enter yeni kod satırı açar. Ctrl+Enter ile normal paragrafa geçin.

Eski Markdown blokları açılışta düzenlenebilir biçimde gösterilir. Belgeyi değiştirip kaydettiğinizde bu dönüşüm kalıcı olur. İlk blok eski hedef kimliğini taşır. Markdown dışa aktarımı desteklenen biçimleri yeniden üretir. Boş satır sayısı, liste işareti, kaçış karakterleri ve eşdeğer vurgu gösterimleri değişebilir. Tam CommonMark, LaTeX veya Mermaid uyumluluğu yoktur. Betikler çalıştırılmaz.
