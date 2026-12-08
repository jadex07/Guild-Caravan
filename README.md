# ⚔️ Guild Caravan

**Unity 6 LTS · URP · C#** — Veri Yapıları ve Algoritmalar (Data Structures & Algorithms) odaklı 3D izometrik fantastik zindan & kahraman kervanı oyunu.

---

## 🎯 High Concept

**Guild Caravan**, tehlikeli fantastik zindan hatlarında birbirine zincirlenmiş kahraman ve yük birimlerinden oluşan bir kervanı yönettiğin **3D izometrik** bir taktiksel aksiyon-strateji oyunudur. Oyuncu; pusulara karşı kervanı böler, ters çevirir, hanlardan yeni birimler alır, **10 saniyelik Zaman Rünü** ile hataları geri sarar ve özel veri yapılarıyla hesaplanan en güvenli rotadan ganimetleri hedefe ulaştırır.

---

## 🔄 Core Loops (Temel Oyun Döngüsü)

* **Mikro Döngü (Zindan & Pusu):** Güvenli rotayı seç (`BFS / Dijkstra`) → Kervanı zindan koridorlarında yönlendir → Tuzak ve pusu anında formasyonu uyarla (ortadan böl, ters çevir, köprü/barikat kur) → Hata durumunda **Zaman Rünü (10 sn geri sarma)** kullan → Düşman dalgasını atlat ve ganimet topla.
* **Makro Döngü (Han & Lonca):** Hedef hana ulaş → Sırada bekleyen yolcu/görevleri ve öncelikli VIP elçilerini kervana kat (`InnQueue`, `MinHeap`) → Lonca Pazarında ganimet ve partiyi otomatik sırala (`Auto-Arrange`, `Auto-Load`) → Kervanı güçlendirip daha riskli ve yüksek ödüllü bir sonraki zindan hattına çık.

---

## 🎮 MVP (Kontroller ve Temel Mekanik)

### Kontroller (PC — Klavye & Fare)
* **`W / A / S / D`** *(veya Yön Tuşları)*: Lider şövalyeyi ve peşindeki kervan zincirini yönlendirme
* **`Sol Tık` / `E`**: Köprü/barikat yerleştirme, han ve lonca etkileşimi
* **`Q`**: Kervanı seçili birimden **bölme (`SplitAfter`)** ve ayrılan parçayı tekrar **birleştirme (`Concat`)**
* **`R`**: Arkadan gelen pusularda kervan dizilimini anında **ters çevirme (`Reverse`)**
* **`Space`** *(basılı tut)*: **Zaman Rünü** — son 10 saniyeyi akıcı şekilde geri sarma (`RingBufferDeque`)
* **`Ctrl + Z` / `Ctrl + Y`**: Zindan köprü/barikat editöründe hamle geri alma ve yineleme (`ArrayStack + Command`)
* **`Tab` / `Esc`**: Lonca Pazarı sıralama tablosu ve menü geri geçmişi (`UIScreenStack`)

### Temel Mekanikler (Oynanabilir Vertical Slice)
* Dinamik olarak büyüyen, araya birim alan, ortadan kopup birleşebilen ve ters dönebilen **Kervan Zinciri (`DoublyLinkedList`)**
* Han yolcu/görev kuyruğu, mermi/efekt havuzu (`ObjectPool`) ve zamanlı/VIP olay planlayıcı (`MinHeap`)
* Zehirli/tuzaklı koridorlardan kaçınan canlı güvenli rota rehberi (`BFS + Dijkstra`)
* 50 Hz × 10 sn kayıtlı, sıfır-GC **Zaman Rünü** geri sarma sistemi
* Çoklu sıralama algoritmalı **Lonca Pazarı** ve köprü/barikat planlama editörü

---

## 🏆 Win / Lose Conditions (Kazanma & Kaybetme Koşulları)

* **Kazanma Koşulu (Win):** Lider şövalye ve **en az 1 hayatta kalan yük/görev birimi (veya VIP Kraliyet Elçisi)** ile belirlenen zindan rotasını tamamlayıp hedef Lonca/Han noktasına ulaşmak ve teslimatı bitirmek.
* **Kaybetme Koşulu (Lose):**
  * **Lider Şövalye'nin canının sıfırlanması**, veya
  * **Tüm yük/görev birimlerinin pusularda yok olması** (teslim edilecek kervanın kalmaması), veya
  * Zamanlı kritik olaylarda (örn. **Kanlı Ay / VIP teslim süresi**) sürenin dolması ve geri sarma hakkının tükenmesi.

---

## 🎨 Visual and Auditory Style (Görsel ve İşitsel Stil)

* **Görsel Stil:** Unity 6 **URP** üzerinde **3D izometrik, stilize düşük-orta poligon** karanlık fantastik (*dark fantasy*) görsel dil. Sıcak meşale ışıkları ile soğuk taş zindan kontrastı, zehirli koridorlarda belirgin yeşil parıltı, Zaman Rünü aktifken mavi-mor ekran kenarı (vinyet) efekti ve her birimin rolünü (lider, savaşçı, yük vagonu, VIP) tek bakışta okutan net siluet ve renk kodlaması.
* **İşitsel Stil:** Zindan gerilimini hissettiren ritmik orta çağ/perküsyon tabanlı arka plan müziği; metal zırh ve ahşap vagon tekerleği sesleri, zincir kopma/birleşme mekanik tıkları, Zaman Rünü kullanımında **tersine akan (*reverse swoosh*)** ses efekti ve Kanlı Ay/VIP olaylarında belirgin borazan/çan uyarıları.

---

## 🚫 Out of Box (Kapsam Dışı Olanlar)

* **Çok Oyunculu / Online Sistemler:** Co-op, PvP veya çevrimiçi sunucu tabanlı liderlik tablosu *(liderlik tablosu yalnızca yerel/offline çalışır)*.
* **Prosedürel Sonsuz Harita / Açık Dünya:** Rastgele sonsuz zindan üretimi yerine elle tasarlanmış düğüm/oda tabanlı sınırlı zindan haritaları kullanılır.
* **Seslendirme & Uzun Ara Sahneler:** Voice acting, sinematik cutscene'ler ve dallanan diyalog/hikâye ağaçları kapsam dışıdır.
* **Derin RPG Sistemleri:** Kapsamlı eşya üretimi (*crafting*), devasa yetenek ağaçları (*skill tree*) ve kozmetik/skin mağazası yoktur.
* **Çoklu Platform:** Mobil/konsol portları kapsam dışıdır; hedef platform yalnızca **PC (Klavye & Fare)** sürümüdür.

---

## 🧩 Veri Yapıları & Mekanik Eşleştirmesi (Slide 6)

| Oyuncunun Gördüğü | Geliştiricinin Yazdığı | Sınıf |
|---|---|---|
| Ortadan kopabilen, araya birim eklenebilen, arkadan pusuda ters dönebilen kahraman & yük kervanı | Doubly Linked List (`SplitAfter`, `Concat`, `Reverse`) | `CaravanChain` |
| Handa bekleyen görev/yolcu sırası, ulak mesajları, zindan canavar dalgaları | Queue (Circular Buffer) | `InnQueue` |
| Zindan köprü/barikat editöründe Ctrl+Z / Ctrl+Y, menü Geri tuşu, mermi/efekt havuzu | Stack + Command Pattern (`ArrayStack<T>`) | `DungeonEditHistory`, `UIScreenStack`, `ObjectPool` |
| **Zaman Rünü:** Son 10 saniyeyi geri sarma (50 Hz × 10 s = 500 struct kayıt, zero-GC) | Fixed-Capacity Ring Buffer (Deque) | `TimeRune` |
| Lonca pazarı tablosu, çanta ekleme, parti `Auto-Arrange`, ganimet `Auto-Load`, liderlik tablosu, Top 5 rota | Insertion, Merge, Hybrid Quick, Linked-List Merge, Greedy, Heap Partial Sort | `GuildMarketBoard` |
| VIP Kraliyet Elçilerinin sıranın önüne geçmesi, zamanlı kanlı ay / lanet olayları | Priority Queue (`MinHeap<TItem, TPriority>`) | `EventScheduler` |
| Zehirli/tuzaklı koridorların etrafından en hızlı ve güvenli zindan rotası | BFS + Dijkstra | `DungeonRoutePlanner` |

---

## 🔒 Teknik Kurallar (Slide 7)

* **Kendi Koleksiyonlarını Yaz:** Gameplay kodunda `Stack`, `Queue`, `LinkedList`, `PriorityQueue`, `List.Sort`, `Array.Sort` ve `OrderBy` yasaktır (`BannedApiTests` ile doğrulanır).
* **Pure C# Çekirdek:** `Game.Collections` ve `Game.Simulation` assembly'leri `noEngineReferences: true` ile Unity bağımlılığı olmadan çalışır.
* **İnce MonoBehaviour Katmanı:** `Game.Runtime` yalnızca girdi, görsel ve yaşam döngüsü köprüsüdür.
* **Zero-GC Hedefi:** `Update` içinde `new`, LINQ, boxing ve string birleştirme yok.
* **Veri Asset'te Yaşar:** Birim, ganimet, oda ve düşman dalgası tanımları `ScriptableObject` olarak tutulur.
* **Testsiz Merge Yok:** Her koleksiyon PR'ı EditMode/PlayMode birim testleri ve Big-O notu ile gelir; `main` branch'ine doğrudan push yapılmaz.

---

## 📦 Proje Yapısı (Slide 10)

```text
Assets/_Project/
├─ Art/
├─ Audio/
├─ Data/              # ScriptableObjects (HeroUnit, Loot, DungeonNode, EnemyWave)
├─ Prefabs/           # Leader, Units/ (Unit_Base & Prefab Variants)
├─ Scenes/            # Boot, Dungeon, Inn
├─ Scripts/
│  ├─ Collections/    # Game.Collections (Pure C#, noEngineReferences: true)
│  ├─ Simulation/     # Game.Simulation  (Pure C#, noEngineReferences: true)
│  ├─ Runtime/        # Game.Runtime     (MonoBehaviours, Input, View)
│  └─ Editor/         # Game.Editor
└─ Tests/
   ├─ EditMode/       # Pure C# koleksiyon & BannedApiTests
   └─ PlayMode/       # Sahne, fizik ve Zaman Rünü tutarlılık testleri
```

---

## 🗺️ 6 Sprint Yol Haritası (Slide 21)

1. **Sprint 1 — Skeleton:** `ArrayStack`, `RingQueue` (+ testler) → Lider şövalye zindan hattında hareket eder.
2. **Sprint 2 — Caravan Chain:** `DoublyLinkedList` → Parti birimleri ekleme, araya alma, kopma (`SplitAfter`), birleştirme (`Concat`), ters çevirme (`Reverse`).
3. **Sprint 3 — Inn & Waves:** `RingQueue`, `ObjectPool` → Han sırası, ulak mesaj akışı, düşman dalgaları ve mermi havuzu.
4. **Sprint 4 — Dungeon Editor:** `IEditorCommand`, `UIScreenStack` → Köprü/barikat yerleştirme bulmacası (`Ctrl+Z / Ctrl+Y`) ve menü geçmişi.
5. **Sprint 5 — Guild Market:** 4+ sıralama algoritması → Lonca pazarı tablosu, parti `Auto-Arrange`, ganimet `Auto-Load`, liderlik tablosu.
6. **Sprint 6 — Vertical Slice:** `RingBufferDeque`, `MinHeap`, `BFS + Dijkstra` → Pusu düşmanları, 10 sn **Zaman Rünü**, VIP/olay zamanlayıcı, rota planlayıcı ve oynanabilir demo.
