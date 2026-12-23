using System.Collections;
using Game.Runtime;
using Game.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static Game.Tests.PlayMode.SceneFlowPlayTests;

namespace Game.Tests.PlayMode
{
    /// <summary>The storm's question, and travellers who change places.</summary>
    public sealed class RoadOddsPlayTests : NewRunFixture
    {
        private static WorldMapInput Map => Object.FindAnyObjectByType<WorldMapInput>();

        /// <summary>Sets out Han → Tuzla with a quest on board and drives until the storm asks.</summary>
        private static IEnumerator ToStorm(int wagons = Verdict.StartCargo)
        {
            State.TakeQuest();
            State.Cargo = wagons;
            yield return Load(SceneNames.WorldMap);
            Map.caravan.speed = 60f; // slow enough to measure the road by
            Assert.IsTrue(Map.TravelTo(WorldMapInput.FindCity("Tuzla")));
            yield return Pass(() => Map.StormShown);
            Assert.IsTrue(Map.StormShown);
            Assert.IsTrue(Map.caravan.Paused, "the caravan waits for the answer");
        }

        /// <summary>Drives on, refusing every offer and fleeing ambushes, until <paramref name="done"/>.</summary>
        private static IEnumerator Pass(System.Func<bool> done)
        {
            float end = Time.realtimeSinceStartup + 30f;
            while (!done() && Time.realtimeSinceStartup < end)
            {
                WorldMapInput m = Map;
                if (m.WaysideShown) m.Answer(false);
                else if (m.CaveShown) m.SkipCave();
                else if (m.AmbushShown) m.Flee();
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator Storm_GoRound_TurnsBackOnTheSpot()
        {
            yield return ToStorm();
            yield return Snap("31_storm");
            Vector3 struck = Map.caravan.transform.position, ahead = WorldMapInput.FindCity("Demirgecit").transform.position;
            Map.GoRound();
            Assert.AreEqual("Han → Yesilvadi → Tuzla", Map.RouteAhead);
            yield return null;
            yield return Snap("31b_storm_turned_back");
            float nearest = float.PositiveInfinity;
            yield return Pass(() =>
            {
                nearest = Mathf.Min(nearest, Vector3.Distance(Map.caravan.transform.position, ahead));
                return State.CurrentCity == "Tuzla";
            });
            Assert.AreEqual("Tuzla", State.CurrentCity);
            Assert.Greater(nearest, Vector3.Distance(struck, ahead) - 0.5f, "it never drove on to Demirgecit");
            Assert.AreEqual(129f, State.QuestTravelled, 4f, "19 there and back, then 35 + 56");
        }

        [UnityTest]
        public IEnumerator Storm_DriveThrough_IsSlow_CountsTwice_AndTakesAWagon()
        {
            State.Odds.stormWagonLoss = 1f;
            State.Odds.ambushChance = 0f;
            yield return ToStorm();
            Map.Brave();
            Assert.AreEqual("Demirgecit → Tuzla", Map.RouteAhead);
            yield return Pass(() => Map.RouteAhead == "Tuzla");
            Assert.AreEqual(Verdict.StartCargo, State.Cargo, "the storm is on the next road");
            yield return null;
            Assert.AreEqual(State.Odds.stormSpeed, Map.caravan.pace);
            yield return Pass(() => State.Cargo < Verdict.StartCargo);
            yield return Snap("32_storm_wagon_lost");
            yield return Pass(() => State.CurrentCity == "Tuzla");
            Assert.AreEqual("Tuzla", State.CurrentCity);
            Assert.AreEqual(Verdict.StartCargo - 1, State.Cargo, "one wagon, once");
            Assert.AreEqual(118f, State.QuestTravelled, 4f, "33 + 2 × 42");
            Assert.AreEqual(1f, Map.caravan.pace);
            Assert.AreEqual(-1, State.StormRoad);
        }

        [UnityTest]
        public IEnumerator Storm_DriveThrough_GoesOnAfterAFight()
        {
            State.Odds.stormWagonLoss = 1f;
            State.Odds.ambushFrom = State.Odds.ambushTo = 0.6f; // on the struck road, before the wagon goes
            yield return ToStorm();
            Map.Brave();
            float end = Time.realtimeSinceStartup + 20f;
            while (!Map.AmbushShown && Time.realtimeSinceStartup < end)
            {
                if (Map.WaysideShown) Map.Answer(false);
                yield return null;
            }
            Map.Fight();
            yield return WaitForScene(SceneNames.Battle);
            yield return Load(SceneNames.WorldMap); // as Finish does after a win
            Assert.AreEqual("Tuzla", Map.RouteAhead, "it does not turn round after all");
            Map.caravan.speed = 60f;
            yield return null;
            Assert.AreEqual(State.Odds.stormSpeed, Map.caravan.pace, "still in the storm");
            yield return Pass(() => State.CurrentCity == "Tuzla");
            Assert.AreEqual("Tuzla", State.CurrentCity);
            Assert.AreEqual(Verdict.StartCargo - 1, State.Cargo, "the storm still took its wagon");
        }

        [UnityTest]
        public IEnumerator Storm_TakesTheLastWagon_EndsTheRun()
        {
            State.Odds.stormWagonLoss = 1f;
            State.Odds.ambushChance = 0f;
            yield return ToStorm(1);
            yield return Snap("31c_storm_last_wagon");
            Map.Brave();
            yield return Pass(() => State.Ended != null);
            Assert.AreEqual("Kervan Düştü", State.Ended);
        }

        [UnityTest]
        public IEnumerator Travellers_WaitWhereTheyWereDealt_AndMoveAfterTheTrip()
        {
            RoadOddsData real = Resources.Load<RoadOddsData>("RoadOdds");
            State.Odds.roaming = real.roaming;
            yield return Load(SceneNames.WorldMap);
            Assert.AreNotEqual("Demirgecit", State.Spots[(int)RoadEvent.Wounded].b, "the traveller left the old road");

            // Put them where the test can find them, and load the map again.
            State.Spots[(int)RoadEvent.Trader] = new RoadSpot { a = "Han", b = "Demirgecit", along = 0.4f };
            State.Spots[(int)RoadEvent.Wounded] = new RoadSpot { a = "Kumkale", b = "Yesilvadi", along = 0.5f };
            yield return Load(SceneNames.WorldMap);
            Map.caravan.speed = 60f;
            Assert.IsTrue(Map.TravelTo(WorldMapInput.FindCity("Demirgecit")));
            float end = Time.realtimeSinceStartup + 10f;
            while (!Map.WaysideShown && Time.realtimeSinceStartup < end)
                yield return null;
            Assert.AreEqual(RoadEvent.Trader, Map.Asked);
            int near = 0;
            foreach (Transform f in GameObject.Find("Wayside").transform)
                if (Vector3.Distance(f.position, Map.caravan.transform.position) < 7f)
                    near++;
            Assert.AreEqual(2, near, "the trader and his cart stand here");
            yield return Snap("33_trader_moved");
            yield return Pass(() => State.CurrentCity == "Demirgecit");
            Assert.AreEqual("Demirgecit", State.CurrentCity);
            Assert.AreNotEqual("Demirgecit", State.Spots[(int)RoadEvent.Trader].b, "and are off to another road");
        }
    }
}
