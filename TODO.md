# Guild Caravan – Yapılacaklar

## Eldeki assetler (hepsi Quaternius, CC0)
| Paket | Klasör | Kullanım |
|---|---|---|
| Medieval Village MegaKit | `ThirdParty/Quaternius/Village` | Ev parçaları, kervan arabası (`Prop_Wagon`) |
| Stylized Nature | `.../Nature` | Ağaç, kaya, taş yol, çiçek |
| Fantasy Props | `.../Props` | Han eşyaları, silahlar, kalkan, altın, iksir |
| Universal Base Characters | `.../Characters` | Kafa, saç, sakal (Superhero gövdesi) |
| Modular Outfits – Fantasy | `.../Outfits` | Köylü ve korucu kıyafetleri |
| Universal Animation Library | `.../Animations` | 43 animasyon (bekleme, kılıç, büyü, hasar, ölüm…) |
| Bestiary – Dungeon Monsters | `.../Monsters` | Imp, Puglin (goblin) |
| Modular Dungeon (2019) | `.../Dungeon` | Mağara/zindan savaş alanı |

## Birimler (`Prefabs/Units`, menü: Kervan/Karakterleri Olustur)
- Kervan: Guard (kılıç+kalkan), Archer, Mage, Merchant
- Düşman: Bandit, Goblin, Imp, BossImp (2x boy, mavi)
- Ortak Animator: `Art/Generated/Unit.controller` → Idle, Attack, Cast, Hit, Die

## Bilinçli tasarım kararları
- Ses yok. Su/tekne yok: Tuzliman → **Tuzla**. Kurt yok: orman pususu → goblin pususu.
- UI: UGUI + yerleşik font, kod ile kuruluyor (`SceneNav`).

## Sprintler (hocanın yol haritası – README "6 Sprint Yol Haritası" / Slide 21)
Kurallar: README "Teknik Kurallar" (kendi koleksiyonlarımız, `List.Sort`/`OrderBy` yasak, Pure C# çekirdek,
Update'te çöp yok, veri ScriptableObject'te, testsiz merge yok, her koleksiyonda Big-O notu).

- [x] **Sprint 1 – Skeleton:** `ArrayStack`, `RingQueue` + testler, haritada şehre tıklayınca kervan gider
  - [x] Ek: Boot + kalıcı GameState, Han ↔ Harita ↔ Şehir geçişleri, HUD, karakter birleştirme
- [x] **Sprint 2 – Caravan Chain:** `DoublyLinkedList` (`SplitAfter`, `Concat`, `Reverse`) → `CaravanChain`, diziliş ekranı
  - [x] `DoublyLinkedList<T>` + testler + Big-O notu
  - [x] Savaşta diziliş: her taraf bir `CaravanChain`; yakın dövüş sadece ön saftan ön safa, menzilli karşısındakine (yoksa en sondakine); **Yer Değiştir** hamlesi (yanındaki dostla); ölen sıradan çıkar, sıra öne kayar; Zaman Rünü dizilişi de geri sarar
  - [x] Savaş öncesi diziliş aşaması: dosta tıkla seç, Q böl-birleştir (`SplitAfter` + `Concat`), R ters çevir (`Reverse`), iki dosta tıkla yer değiştir, Savaşa Başla
  - [x] Diziliş `GameState`'te tutuluyor, sonraki savaş o dizilişle açılıyor (Sprint 4)
- [x] **Sprint 3 – Inn & Encounters:** `InnQueue` (RingQueue), `ObjectPool`, sol üst görev tablosu, yol olayları (pusu: kaç/savaş)
  - [x] Temel sıra tabanlı savaş: `TurnQueue` (RingQueue + insertion sort), `Game.Simulation`, `UnitData`/`EncounterData` asset'leri
  - [x] `InnQueue`: handa sıradaki görevi al (`Dequeue`), hedef şehre varınca altın; her teslimde hana yeni görev gelir
  - [x] Sol üst görev tablosu (handa sıra + "Görevi Al", her yerde taşınan görev)
  - [x] Yol pususu: her yolculuğun yarısında; Kaç → `kayıp = altın × pusu / (pusu + kervan) × %50`, Savaş → savaş, kazanınca yolculuk sürer
  - [x] `ObjectPool<T>` (ArrayStack üstünde) → savaştaki uçan hasar yazıları yeniden kullanılıyor
  - [x] Geçici "Test Savaşı" butonu kalktı
  - [x] Mağara (`CaveData`): Han–Yeşilvadi yolunun 3/4'ünde Goblin İni; Gir → oda oda savaş (3 goblin, sonra 2 goblin + imp), her odadan sonra Devam / Çık, sonunda hazine (Kristal Taç, Eski Harita); Girme → yola devam. Yolculuk ve bekleyen yol olayları mağaradan dönünce sürer: oda oda bölüm, her odadan sonra devam / çık
- [x] **Sprint 4 – Formation Editor:** `IEditorCommand`, `FormationEditHistory` (ArrayStack + Command), `UIScreenStack`, Ctrl+Z / Ctrl+Y
  - [x] `ReverseCommand`, `SwapCommand`, `RotateCommand` (geri alma: eski sondakinin arkasından yeniden böl)
  - [x] `FormationEditHistory`: geri al / yinele yığınları, yeni hamle yinelemeyi temizler; diziliş ekranında Ctrl+Z / Ctrl+Y ve butonlar
  - [x] `UIScreenStack`: Menü (Esc) → Kontroller; Esc / Geri bir önceki ekrana döner
- [x] **Sprint 5 – Guild Market:** 4+ sıralama (insertion, merge, hybrid quick, linked-list merge, greedy, heap partial sort) → `GuildMarketBoard`, Auto-Arrange, Auto-Load, liderlik tablosu
  - [x] `Sorts` (Game.Collections): `InsertSorted`, `MergeSort` (kararlı), `HybridQuickSort` (median-of-three + insertion < 8), `TopK` (heap partial sort) + testler + Big-O
  - [x] `LootData` asset'leri; pusu zaferi 4 ganimet düşürür; `Bag` çanta: ekleme insertion, sütun sıralama merge
  - [x] Greedy Auto-Load (altın/ağırlık oranı, kapasite 12); sığmayan bırakılır, sonuç ekranında yazar
  - [x] Lonca Pazarı (şehirde Tab): sütun başlığına tıkla sırala (tekrar tıkla ters), Sat
  - [x] Auto-Arrange (en çok canlı öne) — diziliş ekranında "Otomatik Diz", Ctrl+Z ile geri alınır
  - [x] Liderlik tablosu (Menü): en kazançlı 5 yolculuk, `TopK` ile
  - [x] Linked-list merge sort: `DoublyLinkedList.MergeSort` düğümleri yerinde yeniden bağlar (kararlı, O(n log n)); Auto-Arrange kervan zincirini doğrudan sıralar, eşit canlılar oyuncunun sırasını korur
- [x] **Sprint 6 – Vertical Slice:**
  - [x] `RingBufferDeque` + `TimeRune` (son 10 hamle, zero-GC, 3 hak, yenilgiyi de geri sarar)
  - [x] `MinHeap<TItem, TPriority>` (eşit öncelikte ilk gelen önce) + testler + Big-O
  - [x] `EventScheduler` (MinHeap, mesafeye göre): fırtına (çok yollu rotada) ve pusu
  - [x] VIP Kraliyet Elçisi: `InnQueue` içinde MinHeap ile sıranın önüne geçer (görev tablosunda [VIP])
  - [x] `RoadMap`: 6 yol (`RoadData` asset), BFS en az yol, Dijkstra (MinHeap) en kısa yol; haritada toprak yollar ve sarı rota çizgisi
  - [x] Fırtına önümüzdeki yolu vurur, Dijkstra dolaşma yolunu hesaplar; savaştan sonra rota kaldığı yerden sürer
  - [x] Oynanabilir demo: han → görev → rota → fırtına/pusu → savaş/kaç → teslim → pazar → liderlik
  - [x] Kazanma/kaybetme (`Verdict`): Lider Şövalye düşerse, 3 vagon da pusularda giderse ya da VIP elçinin Kanlı Ay süresi (120 birim) dolarsa kaybedilir; elçiyi Tuzla'ya en az 1 vagonla götürmek kazandırır. Sonuç ekranı + Yeniden Başla (liderlik tablosu kalır)
  - [x] Şehirden asker alma (`RecruitData`, "Asker Al"): en fazla 3 asker; her askerle düşmanlar bir kişi, ödül 10 altın artar. Savaşta sıra işareti (halka + ok)
- [x] **Arayüz yenileme:** tek tema (`UITheme`), ortak parçalar (`UIKit`), parşömen/ahşap görünüm, simgeler; şehir adları ekranda Türkçe (Yeşilvadi, Demirgeçit)
- [x] **Görev seçme:** handa göreve tıkla, altın çerçeve seçileni gösterir; `InnQueue.Take(i)` kuyruğu bir tur döndürür, kalanların sırası bozulmaz
- [x] **Asker düzeni:** parti yalnız liderle başlar, en fazla 5 asker; hanın da askerleri var; "Kov" (iade yok); ücret `UnitData.wage`, varışta `GameState.PayWages`; ödenemeyen asker `CaravanTrain` listesinden çıkar (`Remove`)
- [x] **Fırtına sorusu:** "Devam et" (yol yarı hız, Kanlı Ay'dan iki kat düşer, %50 bir vagon) ya da "Dolaş" (`RoutePlanner.FromTheRoad`: iki uçtan Dijkstra, kısaysa olduğu yerden geri döner)
- [x] **Rastgele yol olayları:** ihtimaller `Resources/RoadOdds.asset` (`RoadOddsData`); pusu %70, fırtına %50; yaralı yolcu ve tüccar her yolculuktan sonra başka yola geçer, figürleri de taşınır. Testler `FixedOdds()` ile sabitler
- [x] Asker ekranında menzilli askerlerin hangi şehirde satıldığı yazar
- [x] **Her yerde görev:** her şehrin kendi `InnQueue` sırası (`GameState.Line`), taşınan görev `GameState.Active`; teslimde yeni görev, görevin alındığı yere gelir
- [x] **Her yerde pazar:** `Resources/Trade.asset` (`TradeData`): şehirlerin malları, görevleri, vagon fiyatı, Büyük Sipariş. Mal yapıldığı yerde %60 fiyatına; aynı şehirde alış = satış
- [x] **Vagonlar:** vagon başına 4 yük, 3 ile başlar, en fazla 6 (80 altın); görev alınca vagonlar artık bedava tamamlanmaz
- [x] **Yük seçme:** ganimet ya da kaybedilen vagon yüzünden yük sığmazsa haritada "Vagonlara Sığmıyor" ekranı; "Otomatik Yükle" = greedy Auto-Load
- [x] **Yeni bitiş – Büyük Sipariş:** `Verdict.Won`: dört şehrin malı aynı anda Han'da; elçi teslimi artık oyunu bitirmez; Kanlı Ay süresi 120 → 160 birim (fırtına + yaralı yolcu tek başına kaybettirmesin)
- [ ] **Ek (README dışı, sonra):** `CityData` (seed) + `CityBuilder`, kaydet/yükle, ana menü, build

## Bilinen küçük işler
- [x] Haydut baltasi: sap ucundan tutuluyor (180,0,-90), artik gorunuyor
- Haritada kervan arabası tepeden küçük görünüyor; gerekirse ikon/işaret eklenecek.
- Kullanılmayan `Assets/Scenes/SampleScene.unity`, `Ground.mat`, `Dirt.mat` silinebilir (onay gerekli).
