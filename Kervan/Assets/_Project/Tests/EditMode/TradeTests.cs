using Game.Runtime;
using Game.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>Quests, goods and wagons in every town, and the Great Order. Uses the game's own Trade asset.</summary>
    public sealed class TradeTests
    {
        private static readonly string[] Cities = { "Han", "Kumkale", "Yesilvadi", "Demirgecit", "Tuzla" };
        private GameState state;
        private TradeData trade;

        [SetUp]
        public void Make()
        {
            state = new GameObject("State").AddComponent<GameState>();
            trade = state.Trade;
        }

        [TearDown]
        public void Drop() => Object.DestroyImmediate(state.gameObject);

        [Test]
        public void EveryTown_SellsGoods_AndHasQuestsToOtherTowns()
        {
            Assert.AreEqual(Cities.Length, trade.towns.Length);
            foreach (string city in Cities)
            {
                TradeData.Town town = trade.towns[trade.IndexOf(city)];
                Assert.That(town.goods.Length, Is.InRange(1, 3), city + ": the market shows three");
                CollectionAssert.AllItemsAreNotNull(town.goods, city);
                Assert.Greater(town.waiting, 0, city);
                Assert.GreaterOrEqual(town.quests.Length, town.waiting, city);
                foreach (TradeData.Client c in town.quests)
                {
                    CollectionAssert.Contains(Cities, c.destination, c.title);
                    Assert.AreNotEqual(city, c.destination, c.title + " is already there");
                    Assert.Greater(c.reward, 0, c.title);
                }
            }
        }

        [Test]
        public void GreatOrder_OneGoodFromEachCity_NeedsMoreWagonsThanTheStart()
        {
            int weight = 0;
            var makers = new string[trade.order.Length];
            for (int i = 0; i < makers.Length; i++)
            {
                makers[i] = trade.MakerOf(trade.order[i]);
                weight += trade.order[i].weight;
            }
            CollectionAssert.AreEquivalent(new[] { "Kumkale", "Yesilvadi", "Demirgecit", "Tuzla" }, makers);
            Assert.Greater(weight, (Verdict.StartCargo + 1) * Verdict.WagonLoad, "four wagons are not enough");
            Assert.LessOrEqual(weight, (Verdict.MaxCargo - 1) * Verdict.WagonLoad, "one wagon may be lost on the way");
        }

        [Test]
        public void Buy_CheapWhereItIsMade_SellsForMoreElsewhere()
        {
            state.CurrentCity = "Kumkale";
            state.Gold = 100;
            LootData cloth = trade.GoodsOf("Kumkale")[0];
            int price = state.PriceHere(cloth.ToLoot());
            Assert.Less(price, cloth.price);

            Assert.IsTrue(state.Buy(cloth));
            Assert.AreEqual(100 - price, state.Gold);
            Assert.AreEqual(1, state.Bag.Count);
            state.SellAt(0);
            Assert.AreEqual(100, state.Gold, "sold back in the same town: a mistake costs nothing");

            Assert.IsTrue(state.Buy(cloth));
            state.CurrentCity = "Tuzla";
            Assert.AreEqual(cloth.price, state.SellAt(0));
            Assert.AreEqual(100 - price + cloth.price, state.Gold);
        }

        [Test]
        public void Buy_NeedsGoldAndRoom()
        {
            state.CurrentCity = "Kumkale";
            LootData cloth = trade.GoodsOf("Kumkale")[0]; // 4 weight
            state.Gold = state.PriceHere(cloth.ToLoot()) - 1;
            Assert.IsFalse(state.Buy(cloth), "no gold");
            state.Gold = 1000;
            Assert.IsTrue(state.Buy(cloth));
            Assert.IsTrue(state.Buy(cloth));
            Assert.IsTrue(state.Buy(cloth), "exactly full");
            int gold = state.Gold;
            Assert.IsFalse(state.Buy(cloth), "no room");
            Assert.AreEqual(gold, state.Gold);
            Assert.AreEqual(3, state.Bag.Count);
        }

        [Test]
        public void Wagons_CarryFourEach_UpToSix()
        {
            Assert.AreEqual(12, state.Bag.Capacity);
            state.Gold = trade.wagonPrice - 1;
            Assert.IsFalse(state.BuyWagon());
            state.Gold = trade.wagonPrice * 10;
            Assert.IsTrue(state.BuyWagon());
            Assert.AreEqual(16, state.Bag.Capacity);
            Assert.AreEqual(trade.wagonPrice * 9, state.Gold);
            Assert.IsTrue(state.BuyWagon());
            Assert.IsTrue(state.BuyWagon());
            Assert.IsFalse(state.BuyWagon(), "six at most");
            Assert.AreEqual(Verdict.MaxCargo, state.Cargo);
            Assert.AreEqual(trade.wagonPrice * 7, state.Gold);
        }

        [Test]
        public void LostWagon_TakesItsRoomAlong()
        {
            state.Bag.Add(new Loot("Taş", 1, 12));
            Assert.IsFalse(state.PickingLoad);
            state.Cargo--;
            Assert.AreEqual(8, state.Bag.Capacity);
            Assert.IsTrue(state.PickingLoad);
        }

        [Test]
        public void Quest_FromACity_IsHandedOver_AndThatCityGetsTheNextOne()
        {
            state.CurrentCity = "Kumkale";
            InnQueue line = state.Line("Kumkale");
            Assert.AreNotSame(state.Inn, line);
            line.Arrive(new Quest("Test", "Tuzla", 70));
            Assert.IsTrue(state.TakeQuest());
            Assert.AreEqual("Test", state.Active.Title);
            Assert.AreEqual(0, line.Count);

            state.CurrentCity = "Yesilvadi";
            state.Line("Yesilvadi").Arrive(new Quest("Diğer", "Han", 40));
            Assert.IsFalse(state.TakeQuest(), "one quest at a time");
            Assert.AreEqual(1, state.Line("Yesilvadi").Count);

            Assert.AreEqual(0, state.Arrive("Yesilvadi"), "not its destination");
            Assert.AreEqual(70, state.Arrive("Tuzla"));
            Assert.IsNull(state.Active);
            Assert.AreEqual(1, line.Count, "the next client waits where the quest came from");
            Assert.AreEqual(trade.towns[trade.IndexOf("Kumkale")].quests[0].title, line[0].Title);
            Assert.AreEqual(0, state.Inn.Count);
            Assert.AreEqual(0, state.Arrive("Tuzla"), "paid once");
        }

        [Test]
        public void TakingAQuest_DoesNotBringWagonsBack()
        {
            state.Cargo = 1;
            state.Inn.Arrive(new Quest("Test", "Tuzla", 70));
            Assert.IsTrue(state.TakeQuest());
            Assert.AreEqual(1, state.Cargo);
        }

        [Test]
        public void Leaderboard_LeavesTheMarketOut()
        {
            state.Gold = 500;
            state.Inn.Arrive(new Quest("Test", "Tuzla", 70));
            Assert.IsTrue(state.TakeQuest());
            state.Buy(trade.GoodsOf("Han")[0]);
            state.BuyWagon();
            state.Arrive("Tuzla");
            var top = new RunRecord[1];
            Assert.AreEqual(1, state.Runs.Top(top));
            Assert.AreEqual(70, top[0].Gold);
        }

        [Test]
        public void EnvoyDeadline_LeavesRoomForAStormAndTheTraveller_ButNotForAnyWay()
        {
            TradeData.Client envoy = System.Array.Find(trade.towns[trade.IndexOf("Han")].quests, c => c.vip);
            const float traveller = 10f;
            // Han → Tuzla with a storm on Demirgecit–Tuzla: driving through counts the struck road twice; going round turns back.
            Assert.IsNull(Verdict.LoseReason(true, 3, 33f + 2f * 42f + traveller, envoy.deadline));
            Assert.IsNull(Verdict.LoseReason(true, 3, 19f + 19f + 35f + 56f + traveller, envoy.deadline));
            // Han → Kumkale round the bridge keeper → Yesilvadi → Tuzla.
            Assert.IsNotNull(Verdict.LoseReason(true, 3, 37f + 20f + 48f + 56f, envoy.deadline));
        }

        [Test]
        public void OnTheRoad_NobodyWaitsAndNothingIsSold()
        {
            Assert.AreEqual(0, state.Line("Yolda").Count);
            Assert.AreEqual(0, trade.GoodsOf("Yolda").Length);
            state.CurrentCity = "Yolda";
            Assert.IsFalse(state.TakeQuest());
        }
    }
}
