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

## Sprintler
- [x] **Sprint 1** – ArrayStack, RingQueue, testler, harita prototipi
- [x] **Sprint 2** – Boot + kalıcı GameState, Han ↔ Harita ↔ Şehir geçişleri, HUD, harita görselleri, karakter birleştirme
- [ ] **Sprint 3** – `CityData` (seed) + `CityBuilder`: her şehir farklı ama her girişte aynı
- [ ] **Sprint 4** – `CaravanChain` (çift yönlü bağlı liste) + dizilim ekranı, birim istatistikleri
- [ ] **Sprint 5** – Yol olayları: pusu (kaç/savaş), mağara (Modular Dungeon)
- [x] **Sprint 6** – Sıra tabanlı savaş: RingQueue sıra, ArrayStack ile Zaman Rünü (geri al)
  - Battle sahnesi, haritada geçici "Test Savaşı" butonu (Sprint 5 pusuları gelince kalkacak)
  - Kurallar deterministik: hıza göre sıra, düşman en zayıfa vurur; Muhafız Savun, Büyücü alan büyüsü
  - Zaman Rünü savaş başına 3 hak, yenilgiyi de geri sarabilir
- [ ] **Sprint 7** – Görev tablosu, altın, ticaret, birim kiralama
- [ ] **Sprint 8** – Kaydet/yükle (JSON), ana menü, build

## Bilinen küçük işler
- [x] Haydut baltasi: sap ucundan tutuluyor (180,0,-90), artik gorunuyor
- Haritada kervan arabası tepeden küçük görünüyor; gerekirse ikon/işaret eklenecek.
- Kullanılmayan `Assets/Scenes/SampleScene.unity`, `Ground.mat`, `Dirt.mat` silinebilir (onay gerekli).
