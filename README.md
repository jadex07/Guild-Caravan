# 🚂 Demirden Raylar (Iron Caravan)

**Unity 6 LTS · URP · C#** — Veri Yapıları ve Algoritmalar (Data Structures & Algorithms) odaklı 3D izometrik demiryolu, ticaret ve macera oyunu.

## 📦 Proje Yapısı (Slide 10)
```text
Assets/_Project/
├─ Art/
├─ Audio/
├─ Data/              # ScriptableObjects
├─ Prefabs/           # Locomotive, Wagons
├─ Scenes/            # Boot, World, Station
├─ Scripts/
│  ├─ Collections/    # Game.Collections (Pure C#, noEngineReferences: true)
│  ├─ Simulation/     # Game.Simulation  (Pure C#, noEngineReferences: true)
│  ├─ Runtime/        # Game.Runtime     (MonoBehaviours, Input, View)
│  └─ Editor/         # Game.Editor
└─ Tests/
   ├─ EditMode/
   └─ PlayMode/
```
