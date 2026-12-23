# ⚔️ Guild Caravan

**Unity 6 LTS · URP · C#** — Veri Yapıları ve Algoritmalar (Data Structures & Algorithms) odaklı 3D izometrik fantastik kervan, ticaret ve macera oyunu.

---

## 🎯 High Concept

**Guild Caravan**, şehirler arasında yük ve yolcu taşıyan bir lonca kervanını yönettiğin **3D izometrik, fareyle oynanan (point & click)** bir strateji-macera oyunudur. Oyuncu handa görevleri seçip kervanını hazırlar, dünya haritasında gideceği şehre tıklar ve yolculuk boyunca karşısına çıkan olaylarda karar verir: pusudan kaç ya da savaş, mağaraya gir ya da yoluna devam et. Savaşlar **sıra tabanlıdır**; kervanın dizilişi savaşın gidişatını belirler ve **Zaman Rünü** son hamleleri geri almayı sağlar.

---

## 🔄 Core Loops (Temel Oyun Döngüsü)

* **Mikro Döngü (Yolculuk & Olaylar):** Haritada hedef şehri seç → En güvenli/kısa rota önerilir (`BFS / Dijkstra`) → Kervan ikonu rotada ilerler → Sırası gelen olay açılır (`EventScheduler`, `MinHeap`) → Seçim yap:
  * **Pusu:** *Kaç* → ganimetin bir kısmını kaybedersin; kayıp oranı pusunun ve kervanın gücüyle orantılıdır (`kayıp = pusuGücü / (pusuGücü + kervanGücü) × %50`). *Savaş* → sıra tabanlı savaş başlar.
  * **Mağara:** *Gir* → oda oda ilerleyen kısa bir bölüm; her odada savaş ya da seçim, her odadan sonra "devam / çık" kararı, sonunda ekstra ganimet. *Girme* → yola devam.
  * **Diğer olaylar:** köprü bekçisi (öde / dolaş), yaralı yolcu (kervana al / bırak), gezgin tüccar (takas), fırtına (*Devam et* → yavaşlarsın, vagon kaybedebilirsin / *Dolaş* → rota yeniden hesaplanır, gerekirse olduğun yerden geri dönersin). Pusu ve fırtına her yolculukta şansa bağlıdır; yaralı yolcu ve tüccar her yolculuktan sonra başka bir yola geçer.
* **Sıra Tabanlı Savaş:** Birimler hız sırasına göre hamle yapar (`TurnQueue`) → Kervan dizilişi önemlidir: öndeki birimler ilk darbeyi alır; savaştan önce diziyi bölebilir veya ters çevirebilirsin (`CaravanChain`) → Hatalı hamleyi **Zaman Rünü** ile geri al (`RingBufferDeque`).
* **Makro Döngü (Han & Lonca):** Hedef hana ulaş → Sırada bekleyen yolcu/görevleri ve öncelikli VIP elçilerini kervana kat (`InnQueue`, `MinHeap`) → Lonca Pazarında ganimeti sat, partiyi ve yükü otomatik sırala (`Auto-Arrange`, `Auto-Load`) → Kervanı güçlendirip daha riskli ve yüksek ödüllü bir sonraki rotaya çık.

---

## 🎮 MVP (Kontroller ve Temel Mekanik)

### Kontroller (PC — Fare öncelikli, klavye kısayollu)
* **`Sol Tık`**: Haritada şehir seçme, olay seçeneklerini seçme, savaşta hamle ve hedef seçme, han/lonca etkileşimi
* **Sol üst Görev Tablosu**: Hangi yükün/yolcunun hangi şehre ve ne zamana kadar gideceğini gösterir; handa bir göreve tıklayınca o görev seçilir, **Görevi Al** onu kervana verir
* **`Q`**: Diziliş ekranında kervanı seçili birimden **bölme (`SplitAfter`)** ve parçaları tekrar **birleştirme (`Concat`)**
* **`R`**: Kervan dizilişini **ters çevirme (`Reverse`)**
* **`Z`** *(savaşta)*: **Zaman Rünü** — son hamleyi geri alma; savaş başına sınırlı hak (`RingBufferDeque`)
* **`Ctrl + Z` / `Ctrl + Y`**: Diziliş editöründe değişiklik geri alma ve yineleme (`ArrayStack + Command`)
* **`Tab` / `Esc`**: Lonca Pazarı sıralama tablosu ve menü geri geçmişi (`UIScreenStack`)

### Temel Mekanikler (Oynanabilir Vertical Slice)
* Birim eklenebilen, araya birim alınabilen, bölünüp birleşebilen ve ters dönebilen **Kervan Zinciri (`DoublyLinkedList`)**
* Şehir ve yollardan oluşan **dünya haritası** ve canlı rota önerisi (`BFS + Dijkstra`); fırtına gibi olaylar yol ağırlıklarını değiştirir
* Han yolcu/görev kuyruğu, efekt havuzu (`ObjectPool`) ve zamanlı/VIP olay planlayıcı (`MinHeap`)
* Kaç / savaş seçimli **yol olayları** ve oda tabanlı **mağaralar**
* Hız sırasına göre işleyen **sıra tabanlı savaş** ve son 10 hamleyi tutan, sıfır-GC **Zaman Rünü**
* Handan ve şehirlerden **asker alma / kovma**: oyun yalnızca Lider Şövalye ile başlar, parti 6 kişiye kadar büyür; 3 kişiyi geçince düşmanlar da çoğalır
* **Yolculuk ücreti:** her yolculuğun sonunda askerlere ücret ödenir, altın yetmezse en son alınan asker kervandan ayrılır
* Çoklu sıralama algoritmalı **Lonca Pazarı** ve geri alınabilir kervan diziliş editörü

---

## 🏆 Win / Lose Conditions (Kazanma & Kaybetme Koşulları)

* **Kazanma Koşulu (Win):** Lider şövalye ve **en az 1 hayatta kalan yük/görev birimi (veya VIP Kraliyet Elçisi)** ile hedef şehre ulaşıp teslimatı bitirmek.
* **Kaybetme Koşulu (Lose):**
  * **Lider Şövalye'nin canının sıfırlanması**, veya
  * **Tüm yük/görev birimlerinin pusularda yok olması** (teslim edilecek kervanın kalmaması), veya
  * Zamanlı kritik olaylarda (örn. **Kanlı Ay / VIP teslim süresi**) sürenin dolması.

---

## 🎨 Visual and Auditory Style (Görsel ve İşitsel Stil)

* **Görsel Stil:** Unity 6 **URP** üzerinde **3D izometrik, stilize düşük-orta poligon** karanlık fantastik (*dark fantasy*) görsel dil. Sıcak fener ışıklı köy ve hanlar, eski parşömen havasında dünya haritası ve üzerinde ilerleyen kervan ikonu, soğuk taş mağaralar, Zaman Rünü kullanılırken mavi-mor ekran kenarı (vinyet) efekti ve her birimin rolünü (lider, savaşçı, yük vagonu, VIP) tek bakışta okutan net siluet ve renk kodlaması.
* **İşitsel Stil:** Yolculuk gerilimini hissettiren ritmik orta çağ/perküsyon tabanlı arka plan müziği; metal zırh ve ahşap vagon tekerleği sesleri, zincir kopma/birleşme mekanik tıkları, Zaman Rünü kullanımında **tersine akan (*reverse swoosh*)** ses efekti ve Kanlı Ay/VIP olaylarında belirgin borazan/çan uyarıları.

### Arayüz görselleri ve yazı tipleri
- Paneller, düğmeler, simgeler ve zafer/yenilgi resimleri **yapay zekâ (Google Flow)** ile üretildi, sonra kesilip düzenlendi (`Assets/_Project/Art/UI/Sprites`).
- Yazı tipleri: **EB Garamond** (başlık) ve **Inter** (metin), SIL Open Font License 1.1; lisans dosyaları `Assets/_Project/Art/UI/Fonts` içinde.
- Renkler, yazı tipleri ve görseller tek bir ScriptableObject'te durur: `Resources/UITheme.asset`.

---

## 🚫 Out of Box (Kapsam Dışı Olanlar)

* **Gerçek Zamanlı Karakter Kontrolü:** WASD ile karakter yürütme ve gerçek zamanlı aksiyon savaşı yoktur; oyun fare ile ve sıra tabanlı oynanır.
* **Çok Oyunculu / Online Sistemler:** Co-op, PvP veya çevrimiçi sunucu tabanlı liderlik tablosu *(liderlik tablosu yalnızca yerel/offline çalışır)*.
* **Prosedürel Sonsuz Harita / Açık Dünya:** Dünya haritası ve mağaralar elle tasarlanmış, sınırlı sayıda şehir ve odadan oluşur.
* **Seslendirme & Uzun Ara Sahneler:** Voice acting, sinematik cutscene'ler ve dallanan diyalog/hikâye ağaçları kapsam dışıdır.
* **Derin RPG Sistemleri:** Kapsamlı eşya üretimi (*crafting*), devasa yetenek ağaçları (*skill tree*) ve kozmetik/skin mağazası yoktur.
* **Çoklu Platform:** Mobil/konsol portları kapsam dışıdır; hedef platform yalnızca **PC (Klavye & Fare)** sürümüdür.

---

## 🧩 Veri Yapıları & Mekanik Eşleştirmesi (Slide 6)

| Oyuncunun Gördüğü | Geliştiricinin Yazdığı | Sınıf |
|---|---|---|
| Bölünebilen, araya birim eklenebilen, savaş öncesi ters çevrilebilen kahraman & yük kervanı | Doubly Linked List (`SplitAfter`, `Concat`, `Reverse`) | `CaravanChain` |
| Handa bekleyen görev/yolcu sırası, savaşta hamle sırası, düşman dalgaları | Queue (Circular Buffer) | `InnQueue`, `TurnQueue` |
| Diziliş editöründe Ctrl+Z / Ctrl+Y, menü Geri tuşu, efekt havuzu | Stack + Command Pattern (`ArrayStack<T>`) | `FormationEditHistory`, `UIScreenStack`, `ObjectPool` |
| **Zaman Rünü:** Savaşta son 10 hamleyi kaydedip geri alma (zero-GC) | Fixed-Capacity Ring Buffer (Deque) | `TimeRune` |
| Lonca pazarı tablosu, çanta ekleme, parti `Auto-Arrange`, ganimet `Auto-Load`, liderlik tablosu, Top 5 rota | Insertion, Merge, Hybrid Quick, Linked-List Merge, Greedy, Heap Partial Sort | `GuildMarketBoard` |
| VIP Kraliyet Elçilerinin sıranın önüne geçmesi, yolculukta zamanı gelen olaylar, kanlı ay / lanet olayları | Priority Queue (`MinHeap<TItem, TPriority>`) | `EventScheduler` |
| Haritada fırtınalı/tehlikeli yolların etrafından en hızlı ve güvenli rota | BFS + Dijkstra | `RoutePlanner` |

---

## 🔒 Teknik Kurallar (Slide 7)

* **Kendi Koleksiyonlarını Yaz:** Gameplay kodunda `Stack`, `Queue`, `LinkedList`, `PriorityQueue`, `List.Sort`, `Array.Sort` ve `OrderBy` yasaktır (`BannedApiTests` ile doğrulanır).
* **Pure C# Çekirdek:** `Game.Collections` ve `Game.Simulation` assembly'leri `noEngineReferences: true` ile Unity bağımlılığı olmadan çalışır.
* **İnce MonoBehaviour Katmanı:** `Game.Runtime` yalnızca girdi, görsel ve yaşam döngüsü köprüsüdür.
* **Zero-GC Hedefi:** `Update` içinde `new`, LINQ, boxing ve string birleştirme yok.
* **Veri Asset'te Yaşar:** Birim, ganimet, şehir, yol, olay ve düşman dalgası tanımları `ScriptableObject` olarak tutulur.
* **Testsiz Merge Yok:** Her koleksiyon PR'ı EditMode/PlayMode birim testleri ve Big-O notu ile gelir; `main` branch'ine doğrudan push yapılmaz.

---

## 📦 Proje Yapısı (Slide 10)

```text
Assets/_Project/
├─ Art/
├─ Audio/
├─ Data/              # ScriptableObjects (HeroUnit, Loot, City, Road, Encounter, EnemyWave)
├─ Prefabs/           # Leader, Units/ (Unit_Base & Prefab Variants)
├─ Scenes/            # Boot, Inn, WorldMap, Battle
├─ Scripts/
│  ├─ Collections/    # Game.Collections (Pure C#, noEngineReferences: true)
│  ├─ Simulation/     # Game.Simulation  (Pure C#, noEngineReferences: true)
│  ├─ Runtime/        # Game.Runtime     (MonoBehaviours, Input, View)
│  └─ Editor/         # Game.Editor
└─ Tests/
   ├─ EditMode/       # Pure C# koleksiyon & BannedApiTests
   └─ PlayMode/       # Sahne ve Zaman Rünü tutarlılık testleri
```

---

## 🗺️ 6 Sprint Yol Haritası (Slide 21)

1. **Sprint 1 — Skeleton:** `ArrayStack`, `RingQueue` (+ testler) → Dünya haritasında şehre tıklanınca kervan ikonu rotada ilerler.
2. **Sprint 2 — Caravan Chain:** `DoublyLinkedList` → Parti birimleri ekleme, araya alma, bölme (`SplitAfter`), birleştirme (`Concat`), ters çevirme (`Reverse`); diziliş ekranı.
3. **Sprint 3 — Inn & Encounters:** `RingQueue`, `ObjectPool` → Han görev sırası ve sol üst görev tablosu, yol olayları (pusu: kaç/savaş, mağara) ve temel sıra tabanlı savaş (`TurnQueue`).
4. **Sprint 4 — Formation Editor:** `IEditorCommand`, `UIScreenStack` → Geri alınabilir kervan diziliş editörü (`Ctrl+Z / Ctrl+Y`) ve menü geçmişi.
5. **Sprint 5 — Guild Market:** 4+ sıralama algoritması → Lonca pazarı tablosu, parti `Auto-Arrange`, ganimet `Auto-Load`, liderlik tablosu.
6. **Sprint 6 — Vertical Slice:** `RingBufferDeque`, `MinHeap`, `BFS + Dijkstra` → Savaşta **Zaman Rünü**, VIP/olay zamanlayıcı, fırtınaya duyarlı rota planlayıcı ve oynanabilir demo.
