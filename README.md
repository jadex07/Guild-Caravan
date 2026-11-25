# ⚔️ Guild Caravan

**Unity 6 LTS · URP · C#** — Veri Yapıları ve Algoritmalar (Data Structures & Algorithms) odaklı 3D izometrik fantastik zindan & kahraman kervanı oyunu.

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
