using System.Collections;
using Game.Runtime;
using Game.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using static Game.Tests.PlayMode.SceneFlowPlayTests;

namespace Game.Tests.PlayMode
{
    /// <summary>Quests and the market in every town, picking the load, and winning by the Great Order.</summary>
    public sealed class TradePlayTests : NewRunFixture
    {
        private static void Click(string name)
        {
            GameObject go = GameObject.Find(name);
            Assert.IsNotNull(go, name + " is on screen");
            Assert.IsTrue(go.GetComponent<Button>().interactable, name + " can be pressed");
            go.GetComponent<Button>().onClick.Invoke();
        }

        [UnityTest]
        public IEnumerator EveryTown_HasQuestsAndAMarket()
        {
            foreach (TradeData.Town town in State.Trade.towns)
            {
                State.CurrentCity = town.city;
                State.Gold = 1000;
                yield return Load(town.city == SceneNames.HomeCity ? SceneNames.Inn : SceneNames.City);
                yield return null;
                yield return Snap("36_" + town.city);
                Assert.AreEqual(town.waiting, State.Line(town.city).Count, town.city);
                Quest first = State.Line(town.city)[0];
                Click("TakeQuest");
                Assert.AreSame(first, State.Active, town.city);
                State.Arrive(first.Destination); // hand it over, so the next town can give one
                State.CurrentCity = town.city;

                Click("MarketButton");
                Assert.AreEqual("MarketScreen", Nav.Screens.Top.name);
                int items = State.Bag.Count;
                Click("Buy0");
                Click("Buy1");
                Assert.AreEqual(items + 2, State.Bag.Count, town.city);
                if (State.Cargo < Verdict.MaxCargo)
                    Click("BuyWagon");
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Snap("37_market_" + town.city);
                while (State.Bag.Count > 0) // room for the next town's goods
                    Click("Sat");
                Assert.AreEqual(0, State.Bag.Weight);
            }
            Assert.AreEqual(Verdict.MaxCargo, State.Cargo);
        }

        [UnityTest]
        public IEnumerator Market_ManyPieces_GoOnTheNextPage()
        {
            State.CurrentCity = "Tuzla";
            State.Cargo = Verdict.MaxCargo;
            for (int i = 0; i < 9; i++)
                State.Bag.Add(new Loot("Mal " + i, 10 + i, 2));
            yield return Load(SceneNames.City);
            yield return null;
            Nav.OpenMarket();
            Click("Next");
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Snap("38_market_page2");
            Assert.Greater(State.Bag[0].Price, State.Bag[8].Price, "dearest first");
            Click("Sat"); // the ninth, cheapest one
            Assert.AreEqual(8, State.Bag.Count);
            Assert.IsFalse(State.Bag.Has("Mal 0"));
            yield return null;
            Assert.IsNull(GameObject.Find("Next"), "one page left");
        }

        [UnityTest]
        public IEnumerator LoadScreen_OverAQuestion_TheQuestionStillWaits_AndANewRunForgetsIt()
        {
            State.Bag.Add(new Loot("Taş", 5, 4));
            State.Bag.Add(new Loot("Kum", 5, 8));
            State.CurrentCity = "Demirgecit";
            yield return Load(SceneNames.WorldMap);
            var input = Object.FindAnyObjectByType<WorldMapInput>();
            input.caravan.speed = 200f;
            Assert.IsTrue(input.TravelTo(WorldMapInput.FindCity(SceneNames.HomeCity)));
            yield return Home(input, () => input.AmbushShown);
            State.Cargo--; // 12 on 8 while the goblins wait
            yield return null;
            yield return null;
            Assert.AreEqual("LoadScreen", Nav.Screens.Top.name);
            Nav.AutoLoad();
            Nav.KeepLoad();
            yield return null;
            yield return null;
            Assert.IsTrue(input.AmbushShown);
            Assert.IsTrue(input.caravan.Paused, "the goblins still want an answer");

            State.Cargo--;
            State.Bag.Add(new Loot("Taş", 5, 8));
            yield return null;
            Assert.IsNotNull(State.LeftBehind);
            yield return NewRun();
            Assert.IsNull(State.LeftBehind);
            Assert.IsFalse(State.PickingLoad);
            Assert.AreEqual(12, State.Bag.Capacity);
        }

        [UnityTest]
        public IEnumerator GreatOrder_DrivingThroughTheInn_Wins()
        {
            State.Odds.ambushChance = State.Odds.stormChance = 0f;
            foreach (LootData good in State.Trade.order)
                State.Bag.Add(good.ToLoot());
            State.Cargo = 5;
            State.CurrentCity = "Kumkale";
            yield return Load(SceneNames.WorldMap);
            var input = Object.FindAnyObjectByType<WorldMapInput>();
            input.caravan.speed = 200f;
            Assert.IsTrue(input.TravelTo(WorldMapInput.FindCity("Demirgecit")));
            StringAssert.Contains(SceneNames.HomeCity, input.RouteAhead);
            yield return Home(input, () => State.Ended != null);
            Assert.AreEqual("Zafer!", State.Ended);
        }

        /// <summary>Drives from Demirgecit to the inn, sending the traveller away.</summary>
        private static IEnumerator Home(WorldMapInput input, System.Func<bool> done)
        {
            float end = Time.realtimeSinceStartup + 15f;
            while (!done() && Time.realtimeSinceStartup < end)
            {
                if (input.WaysideShown)
                    input.Answer(false);
                yield return null;
            }
            Assert.IsTrue(done());
        }

        [UnityTest]
        public IEnumerator GreatOrder_AWagonShortIsNotEnough_ThenItWins()
        {
            foreach (LootData good in State.Trade.order)
                State.Bag.Add(good.ToLoot());
            State.Cargo = 5;
            State.CurrentCity = "Demirgecit";
            yield return Load(SceneNames.WorldMap);
            yield return null;
            Assert.AreEqual(0, Nav.Screens.Count, "five wagons carry it all");
            yield return Snap("39_order_on_board");
            var input = Object.FindAnyObjectByType<WorldMapInput>();
            input.caravan.speed = 200f;
            Assert.IsTrue(input.TravelTo(WorldMapInput.FindCity(SceneNames.HomeCity)));
            yield return Home(input, () => input.AmbushShown);
            input.Flee();
            yield return null;
            yield return null;
            Assert.AreEqual("LoadScreen", Nav.Screens.Top.name, "the lost wagon's load has to go somewhere");
            Assert.IsFalse(GameObject.Find("LoadDone").GetComponent<Button>().interactable, "still too heavy");
            int salt = 0;
            while (State.Bag[salt].Name != "Tuz Çuvalı") salt++;
            Nav.LeaveBehind(salt);
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Snap("40_load_picked");
            Assert.IsFalse(State.Bag.Overloaded);
            Assert.IsTrue(Nav.Back(), "Esc is not a yes");
            Assert.AreEqual("LoadScreen", Nav.Screens.Top.name);
            Assert.AreEqual(1, State.LeftBehind.Count, "the salt can still be taken back");
            Vector3 at = input.caravan.transform.position;
            Assert.IsTrue(input.caravan.Paused);
            Nav.TakeBack(0);
            Assert.IsTrue(State.Bag.Overloaded, "minds can be changed");
            salt = 0;
            while (State.Bag[salt].Name != "Tuz Çuvalı") salt++;
            Nav.LeaveBehind(salt);
            yield return null;
            Assert.AreEqual(at, input.caravan.transform.position, "the caravan waits while the player picks");
            Click("LoadDone");
            yield return Home(input, () => State.CurrentCity == SceneNames.HomeCity);
            Assert.IsNull(State.Ended, "the salt is missing");
            Assert.AreEqual(3, State.Bag.Count);

            // Once more, whole and with a quiet road.
            State.Odds.ambushChance = 0f;
            State.Cargo = 5;
            State.Bag.Add(State.Trade.order[0].ToLoot());
            State.CurrentCity = "Demirgecit";
            yield return Load(SceneNames.WorldMap);
            input = Object.FindAnyObjectByType<WorldMapInput>();
            input.caravan.speed = 200f;
            Assert.IsTrue(input.TravelTo(WorldMapInput.FindCity(SceneNames.HomeCity)));
            yield return Home(input, () => State.Ended != null);
            Assert.AreEqual("Zafer!", State.Ended);
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Snap("17_victory");
        }
    }
}
