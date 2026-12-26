using System.Collections;
using Game.Runtime;
using Game.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    /// <summary>Walks the game loop: Boot → Inn (take a quest) → map → ambush (flee or fight) → city → back to the map.</summary>
    public sealed class SceneFlowPlayTests
    {
        /// <summary>The road without dice: a storm a quarter of the way, an ambush halfway, no wagon lost, everyone at their own spot.</summary>
        internal static RoadOddsData FixedOdds()
        {
            var odds = ScriptableObject.CreateInstance<RoadOddsData>();
            odds.ambushChance = odds.stormChance = 1f;
            odds.ambushFrom = odds.ambushTo = 0.5f;
            odds.stormFrom = odds.stormTo = 0.25f;
            odds.stormWagonLoss = 0f;
            odds.roaming = new RoadEvent[0];
            return odds;
        }

        [SetUp]
        public void FixTheOdds() => GameState.Instance.Odds = FixedOdds();

        internal static SceneNav Nav => Object.FindAnyObjectByType<SceneNav>();

        /// <summary>An archer and a mage join the leader: a party of three, roster order leader, archer, mage.</summary>
        internal static void GiveSoldiers(GameState state)
        {
            var recruits = Resources.Load<RecruitData>("Recruits");
            RecruitData.Offer[] o = recruits.In("Yesilvadi");
            state.Hired = new[] { o[0].unit, o[1].unit };
        }

        internal static IEnumerator WaitForScene(string name)
        {
            float end = Time.realtimeSinceStartup + 20f;
            while (SceneManager.GetActiveScene().name != name && Time.realtimeSinceStartup < end)
                yield return null;
            Assert.AreEqual(name, SceneManager.GetActiveScene().name);
            yield return null; // let Start() run
        }

        /// <summary>Renders the main camera with the HUD drawn into it, to Logs/Screens/play_*.png.</summary>
        internal static IEnumerator Snap(string name)
        {
            yield return null;
            Camera cam = Camera.main;
            var overlays = new System.Collections.Generic.List<Canvas>();
            foreach (Canvas c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (c.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                overlays.Add(c);
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
                c.planeDistance = cam.nearClipPlane + (c.sortingOrder > 0 ? 0.4f : 0.5f);
            }
            yield return null;

            var rt = new RenderTexture(1600, 900, 24);
            cam.targetTexture = rt;
            // Warm-up render: the first render at this size gets freshly sized URP buffers (SSAO, depth) that can still
            // hold garbage, which now and then blacked out the map shot. The second render is the one saved.
            cam.Render();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            cam.targetTexture = null;
            RenderTexture.active = null;
            string dir = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Application.dataPath), "Logs", "Screens");
            System.IO.Directory.CreateDirectory(dir);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, "play_" + name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex);
            Object.Destroy(rt);
            foreach (Canvas c in overlays)
                c.renderMode = RenderMode.ScreenSpaceOverlay;
        }

        /// <summary>Waits until <paramref name="done"/>, saying no to any wayside event on the way (bridge keeper, wounded traveller, trader), going round storms and driving past the cave.</summary>
        private static IEnumerator Until(System.Func<bool> done, float seconds = 10f)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < end)
            {
                var input = Object.FindAnyObjectByType<WorldMapInput>();
                if (input != null && input.WaysideShown)
                    input.Answer(false);
                else if (input != null && input.CaveShown)
                    input.SkipCave();
                else if (input != null && input.StormShown)
                    input.GoRound();
                yield return null;
            }
        }

        internal static IEnumerator Press()
        {
            yield return null; // HUD Update picks the action for this scene
            Nav.Go();
        }

        [UnityTest]
        public IEnumerator FullLoop_KeepsCaravanWhereItStopped()
        {
            SceneManager.LoadScene(SceneNames.Boot);
            yield return WaitForScene(SceneNames.Inn);
            Assert.IsNotNull(GameState.Instance);
            Assert.AreEqual(SceneNames.HomeCity, GameState.Instance.CurrentCity);
            yield return Snap("1_inn");

            Nav.OpenMenu();
            yield return Snap("1a_menu");
            Nav.OpenControls();
            Assert.AreEqual(2, Nav.Screens.Count);
            yield return Snap("1b_menu_controls");
            Assert.IsTrue(Nav.Back());
            Assert.AreEqual("MenuScreen", Nav.Screens.Top.name, "Back returns to the menu");
            Assert.IsTrue(Nav.Back());
            Assert.IsFalse(Nav.Back());

            InnQueue inn = GameState.Instance.Inn;
            Assert.AreEqual(3, inn.Count);
            Nav.TakeQuest();
            Assert.AreEqual("Kumkale", GameState.Instance.Active.Destination, "first in line is served first");
            Assert.AreEqual(2, inn.Count);
            int gold = GameState.Instance.Gold;

            yield return Press();
            yield return WaitForScene(SceneNames.WorldMap);

            var input = Object.FindAnyObjectByType<WorldMapInput>();
            City kumkale = WorldMapInput.FindCity("Kumkale");
            Assert.IsNotNull(kumkale);
            var train = Object.FindAnyObjectByType<CaravanTrain>();
            Assert.AreEqual(Verdict.StartCargo, train.Wagons, "one goblin-drawn wagon per cargo wagon");
            StringAssert.StartsWith(input.ambush.party[0].displayName + " > ", train.Order, "the party marches in its formation order");
            Assert.IsTrue(input.TravelTo(kumkale));
            Assert.IsFalse(input.TravelTo(WorldMapInput.FindCity("Tuzla")), "clicks are ignored while travelling");
            yield return new WaitForSecondsRealtime(2.5f); // real speed: the camera comes down and follows the march
            yield return Snap("2_march");
            input.caravan.speed = 200f;

            yield return Until(() => input.AmbushShown);
            Assert.IsTrue(input.AmbushShown, "goblins strike halfway");
            Assert.IsTrue(input.caravan.Paused);
            yield return Snap("2a_ambush");
            int loss = Ambush.FleeLoss(EncounterData.Power(input.ambush.Enemies), EncounterData.Power(input.ambush.party), gold);
            Assert.Greater(loss, 0);
            input.Flee();
            Assert.AreEqual(gold - loss, GameState.Instance.Gold);
            Assert.AreEqual(Verdict.StartCargo - 1, GameState.Instance.Cargo, "a wagon is left behind");
            yield return null;
            Assert.AreEqual(Verdict.StartCargo - 1, train.Wagons, "the lost wagon is split off the end of the chain");

            yield return Until(() => GameState.Instance.CurrentCity == "Kumkale");
            Assert.AreEqual("Kumkale", GameState.Instance.CurrentCity);
            Assert.IsNull(GameState.Instance.Active, "the quest is handed over on arrival");
            Assert.AreEqual(gold - loss + 40, GameState.Instance.Gold);
            Assert.AreEqual(3, inn.Count, "a delivery brings the next quest to the inn");
            Assert.IsTrue(inn[0].Vip, "the royal envoy that just came goes ahead of the line");
            yield return Snap("2_map_kumkale");

            yield return Press();
            yield return WaitForScene(SceneNames.City);
            yield return Snap("3_city");

            GameState state = GameState.Instance;
            Assert.AreEqual(1, state.Runs.Count, "the delivery is on the leaderboard");
            var top = new RunRecord[5];
            state.Runs.Top(top);
            Assert.AreEqual(40 - loss, top[0].Gold, "what the trip earned: reward minus the flee loss");
            Nav.OpenMenu();
            Nav.OpenLeaderboard();
            yield return Snap("3c_leaderboard");
            Nav.Back();
            Nav.Back();

            state.Bag.Add(new Loot("Goblin Hançeri", 12, 2));
            state.Bag.Add(new Loot("Gümüş Yüzük", 30, 1));
            state.Bag.Add(new Loot("Demir Külçe", 15, 8));
            Nav.OpenMarket();
            Nav.SortMarket(2);
            Assert.AreEqual("Demir Külçe", state.Bag[0].Name, "heaviest first");
            yield return Snap("3b_market");
            int before = state.Gold;
            Nav.Sell(0);
            Assert.AreEqual(before + 15, state.Gold);
            while (state.Bag.Count > 0)
                Nav.Sell(0);
            Nav.SortMarket(1); // back to price order for the next test
            Nav.Back();
            Assert.AreEqual(0, Nav.Screens.Count);

            yield return Press();
            yield return WaitForScene(SceneNames.WorldMap);

            yield return Snap("4_map_back");
            var caravan = Object.FindAnyObjectByType<CaravanMover>();
            Vector3 c = WorldMapInput.FindCity("Kumkale").transform.position;
            Assert.Less(Vector2.Distance(new Vector2(caravan.transform.position.x, caravan.transform.position.z), new Vector2(c.x, c.z)), 0.01f);
        }

        internal static IEnumerator WaitIdle(BattleView view)
        {
            float end = Time.realtimeSinceStartup + 20f;
            while (view.Busy && Time.realtimeSinceStartup < end)
                yield return null;
            Assert.IsFalse(view.Busy);
        }

        private static int[] Hps(Battle b)
        {
            var hp = new int[b.Fighters.Length];
            for (int i = 0; i < hp.Length; i++)
                hp[i] = b.Fighters[i].Hp;
            return hp;
        }

        [UnityTest]
        public IEnumerator RoadAmbush_FightRuneThenWin_PaysAndFinishesTheTrip()
        {
            SceneManager.LoadScene(SceneNames.Boot);
            yield return WaitForScene(SceneNames.Inn);
            yield return Press();
            yield return WaitForScene(SceneNames.WorldMap);
            int gold = GameState.Instance.Gold;

            var input = Object.FindAnyObjectByType<WorldMapInput>();
            input.caravan.speed = 200f;
            Assert.IsTrue(input.TravelTo(WorldMapInput.FindCity("Tuzla")));
            yield return Until(() => input.AmbushShown);
            Assert.IsTrue(input.AmbushShown);
            Assert.GreaterOrEqual(GameState.Instance.StormRoad, 0, "a storm hit a quarter of the way");
            StringAssert.EndsWith("Tuzla", input.RouteAhead);
            StringAssert.DoesNotContain("Demirgecit", input.RouteAhead, "the storm sent the caravan round by Yesilvadi");
            yield return Snap("4c_storm_ambush");
            GiveSoldiers(GameState.Instance);
            GameState.Instance.Formation = new[] { 2, 1, 0 }; // as if the last fight ended reversed
            input.Fight();
            yield return WaitForScene(SceneNames.Battle);
            Time.timeScale = 4f;
            try
            {
                var view = Object.FindAnyObjectByType<BattleView>();
                yield return null;
                Assert.IsTrue(view.Battle.Arranging, "the fight opens with the formation phase");
                Assert.AreEqual(0, view.Battle.Rank(2), "the saved formation is back: mage leads");
                view.Pick(0);
                yield return null;
                yield return Snap("5a_formation_saved");
                Assert.IsTrue(view.AutoArrange());
                Assert.AreEqual(0, view.Battle.Rank(0), "Auto-Arrange: the guard (most HP) leads");
                Assert.IsTrue(view.UndoEdit());
                Assert.AreEqual(0, view.Battle.Rank(2), "Ctrl+Z");
                Assert.IsTrue(view.RedoEdit());
                Assert.AreEqual(0, view.Battle.Rank(0), "Ctrl+Y");
                Assert.IsFalse(view.RedoEdit());
                yield return new WaitForSeconds(1f);
                yield return Snap("5b_formation_edited");
                view.BeginBattle();
                Assert.IsFalse(view.Battle.Arranging);
                CollectionAssert.AreEqual(new[] { 0, 1, 2 }, GameState.Instance.Formation, "the formation is kept for the next fight");
                yield return WaitIdle(view);
                Assert.IsTrue(view.Battle.IsPlayerTurn);
                yield return Snap("5_battle_start");

                int[] before = Hps(view.Battle);
                Assert.IsTrue(view.Act(Move.Attack, 4));
                yield return new WaitForSeconds(0.5f);
                yield return Snap("6_battle_attack");
                yield return WaitIdle(view);
                Assert.IsTrue(view.Undo());
                Assert.Greater(view.RuneGlow, 0.5f, "the screen edges glow blue-purple");
                yield return Snap("6a_time_rune");
                CollectionAssert.AreEqual(before, Hps(view.Battle));
                Assert.AreEqual(Battle.StartRunes - 1, view.Battle.Runes);

                Assert.IsTrue(view.Act(Move.Swap, 0), "archer steps in front of the guard");
                yield return WaitIdle(view);
                Assert.AreEqual(0, view.Battle.Rank(1));
                yield return new WaitForSeconds(0.5f);
                yield return Snap("6b_battle_swap");
                Assert.IsTrue(view.Undo());
                Assert.AreEqual(0, view.Battle.Rank(0));

                for (int turn = 0; turn < 50 && view.Battle.Outcome == Outcome.None; turn++)
                {
                    Battle b = view.Battle;
                    int target = b.TargetOf(b.CurrentIndex);
                    if (b.CanUse(Move.Spell))
                        Assert.IsTrue(view.Act(Move.Spell));
                    else if (target >= 0)
                        Assert.IsTrue(view.Act(Move.Attack, target));
                    else
                        Assert.IsTrue(view.Act(Move.Defend), "only the guard can end up out of reach here");
                    if (turn == 2)
                    {
                        yield return new WaitForSeconds(1.2f);
                        yield return Snap("7_battle_mid");
                    }
                    yield return WaitIdle(view);
                }
                Assert.AreEqual(Outcome.Won, view.Battle.Outcome);
                yield return null;
                yield return Snap("8_battle_won");
                Assert.LessOrEqual(view.PopupsCreated, 3, "damage numbers are reused, not created per hit");
                GuildMarketBoard bag = GameState.Instance.Bag;
                Assert.AreEqual(4, bag.Count, "four drops");
                Assert.IsTrue(bag.Overloaded, "14 on 12: the player picks on the map");
                view.Finish();
            }
            finally
            {
                Time.timeScale = 1f;
            }
            yield return WaitForScene(SceneNames.WorldMap);
            Assert.AreEqual(gold + 30, GameState.Instance.Gold);
            var mover = Object.FindAnyObjectByType<CaravanMover>();
            mover.speed = 200f;
            yield return null;
            yield return null;
            Assert.AreEqual("LoadScreen", Nav.Screens.Top.name, "too much loot: what stays behind?");
            Assert.IsTrue(mover.Paused, "the caravan waits for the answer");
            Assert.IsTrue(Nav.Back(), "Esc does not get round it");
            Assert.AreEqual("LoadScreen", Nav.Screens.Top.name);
            Nav.AutoLoad();
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Snap("8b_load");
            Assert.AreEqual(3, GameState.Instance.Bag.Count, "Auto-Load leaves the iron ingot");
            Assert.AreEqual(6, GameState.Instance.Bag.Weight);
            Nav.KeepLoad();
            Assert.AreEqual(0, Nav.Screens.Count);
            yield return Until(() => GameState.Instance.CurrentCity == "Tuzla");
            Assert.AreEqual("Tuzla", GameState.Instance.CurrentCity, "the trip goes on after the fight");
            Assert.IsNull(GameState.Instance.TripTo);
            Assert.AreEqual(-1, GameState.Instance.StormRoad, "the storm is over once the trip ends");

            // Losing every wagon ends the run; a new run starts at the inn and keeps the leaderboard.
            GameState state = GameState.Instance;
            int runs = state.Runs.Count;
            state.Cargo = 0;
            Assert.IsTrue(state.CheckLost());
            Assert.AreEqual("Kervan Düştü", state.Ended);
            yield return Snap("9_game_over");
            state.NewRun();
            yield return WaitForScene(SceneNames.Inn);
            Assert.IsNull(state.Ended);
            Assert.AreEqual(100, state.Gold);
            Assert.AreEqual(Verdict.StartCargo, state.Cargo);
            Assert.AreEqual(3, state.Inn.Count);
            Assert.AreEqual(runs, state.Runs.Count);
        }

        /// <summary>Plays the battle to the end with the simple rule: spell when it can, else hit, else guard.</summary>
        internal static IEnumerator AutoPlay(BattleView view)
        {
            view.BeginBattle();
            yield return WaitIdle(view);
            for (int turn = 0; turn < 60 && view.Battle.Outcome == Outcome.None; turn++)
            {
                Battle b = view.Battle;
                int target = b.TargetOf(b.CurrentIndex);
                if (b.CanUse(Move.Spell)) view.Act(Move.Spell);
                else if (target >= 0) view.Act(Move.Attack, target);
                else view.Act(Move.Defend);
                yield return WaitIdle(view);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator StoneCave_TwoRoomsThenTreasure_TripGoesOn()
        {
            // RoadAmbush ends with a new run at the inn.
            SceneManager.LoadScene(SceneNames.Boot);
            yield return WaitForScene(SceneNames.Inn);
            yield return Press();
            yield return WaitForScene(SceneNames.WorldMap);
            GameState state = GameState.Instance;
            Assert.IsFalse(state.CaveCleared);

            var input = Object.FindAnyObjectByType<WorldMapInput>();
            input.caravan.speed = 200f;
            Assert.IsTrue(input.TravelTo(WorldMapInput.FindCity("Yesilvadi")));
            yield return Until(() => input.AmbushShown);
            input.Flee();
            int gold = state.Gold;
            yield return Until(() => input.CaveShown);
            Assert.IsTrue(input.CaveShown, "the cave opens three quarters along the Han–Yesilvadi road");
            yield return Snap("10_cave_entrance");
            GiveSoldiers(state);
            input.EnterCave();
            yield return WaitForScene(SceneNames.Battle);

            Time.timeScale = 4f;
            try
            {
                var view = Object.FindAnyObjectByType<BattleView>();
                yield return null;
                Assert.IsTrue(view.InCave);
                Assert.AreEqual("Goblin C", view.Battle.Fighters[5].Name, "room one: three goblins");
                yield return Snap("11_cave_room1");
                yield return AutoPlay(view);
                Assert.AreEqual(Outcome.Won, view.Battle.Outcome);
                Assert.IsTrue(view.MoreRooms);
                yield return Snap("12_cave_room1_won");
                int[] wounds = Hps(view.Battle);
                view.NextRoom();

                float end = Time.realtimeSinceStartup + 20f;
                BattleView next = null;
                while ((next == null || next == view) && Time.realtimeSinceStartup < end)
                {
                    yield return null;
                    next = Object.FindAnyObjectByType<BattleView>();
                }
                yield return null;
                Assert.AreEqual(1, state.CaveRoom);
                Assert.AreEqual("İmp", next.Battle.Fighters[5].Name, "room two: the goblins' guard");
                for (int i = 0; i < 3; i++)
                    Assert.AreEqual(Mathf.Max(1, wounds[i]), next.Battle.Fighters[i].Hp, "the party carries its wounds into room two");
                yield return Snap("12b_cave_room2");
                yield return AutoPlay(next);
                Assert.AreEqual(Outcome.Won, next.Battle.Outcome);
                Assert.IsFalse(next.MoreRooms);
                yield return Snap("13_cave_treasure");
                bool crown = false;
                for (int i = 0; i < state.Bag.Count; i++)
                    crown |= state.Bag[i].Name == "Kristal Taç";
                Assert.IsTrue(crown, "the treasure is in the bag");
                next.Finish();
            }
            finally
            {
                Time.timeScale = 1f;
            }
            yield return WaitForScene(SceneNames.WorldMap);
            Assert.IsTrue(state.CaveCleared);
            Assert.IsNull(state.Cave);
            Assert.AreEqual(gold + 20 + 40, state.Gold);
            Object.FindAnyObjectByType<CaravanMover>().speed = 200f;
            yield return Until(() => state.CurrentCity == "Yesilvadi");
            Assert.AreEqual("Yesilvadi", state.CurrentCity, "the trip goes on after the cave");
        }

        [UnityTest]
        public IEnumerator PassedOverClient_DoesNotStandInLineTwice()
        {
            SceneManager.LoadScene(SceneNames.Boot);
            yield return WaitForScene(SceneNames.Inn);
            GameState state = GameState.Instance;
            state.NewRun();
            yield return null;
            yield return WaitForScene(SceneNames.Inn);

            // Always the last in the line: the first client is still waiting when his turn comes round again.
            for (int i = 0; i < 6; i++)
            {
                for (int a = 0; a < state.Inn.Count; a++)
                    for (int b = a + 1; b < state.Inn.Count; b++)
                        Assert.AreNotEqual(state.Inn[a].Title, state.Inn[b].Title, "delivery " + i);
                Assert.IsTrue(state.TakeQuest(state.Inn.Count - 1));
                state.Arrive(state.Active.Destination);
                state.CurrentCity = SceneNames.HomeCity;
            }
            Assert.AreEqual(3, state.Inn.Count, "every delivery brings someone");
            state.NewRun();
            yield return null;
            yield return WaitForScene(SceneNames.Inn);
        }

        /// <summary>New run at the inn with the royal envoy carried: one quest delivered brings the VIP to the front.</summary>
        private static IEnumerator VipRun(GameState state, string shot = null)
        {
            state.NewRun();
            yield return null;
            yield return WaitForScene(SceneNames.Inn);
            Assert.IsTrue(state.TakeQuest());
            state.Arrive("Kumkale");
            if (shot != null)
            {
                // Still at the inn: the envoy appears at the back and walks past the merchants to the front.
                yield return new WaitForSecondsRealtime(1.2f);
                yield return Snap(shot + "_cuts_in");
                float settle = Time.realtimeSinceStartup + 15f;
                while (!InnLine.Instance.Settled && Time.realtimeSinceStartup < settle)
                    yield return null;
                StringAssert.StartsWith(state.Inn[0].Title, InnLine.Instance.Order, "the envoy stands at the front of the line");
                Assert.IsTrue(state.Inn[0].Vip);
            }
            state.CurrentCity = SceneNames.HomeCity;
            SceneManager.LoadScene(SceneNames.Inn); // fresh board
            yield return null;
            yield return WaitForScene(SceneNames.Inn);
            if (shot != null)
                yield return Snap(shot);
            Assert.IsTrue(state.TakeQuest());
            Assert.IsTrue(state.Active.Vip, "the envoy jumped the queue");
        }

        private static IEnumerator ToAmbush(string city)
        {
            yield return Press();
            yield return WaitForScene(SceneNames.WorldMap);
            var input = Object.FindAnyObjectByType<WorldMapInput>();
            input.caravan.speed = 200f;
            Assert.IsTrue(input.TravelTo(WorldMapInput.FindCity(city)));
            yield return Until(() => input.AmbushShown);
            Assert.IsTrue(input.AmbushShown);
        }

        [UnityTest]
        public IEnumerator VipEnvoy_Screens_WinFleeAutoArrangeLeaderAndBloodMoon()
        {
            SceneManager.LoadScene(SceneNames.Boot);
            yield return WaitForScene(SceneNames.Inn);
            GameState state = GameState.Instance;

            // Run 1: the envoy, flee the ambush, reach Tuzla → a rich reward, and the run goes on.
            yield return VipRun(state, "14_inn_vip");
            yield return null;
            yield return Snap("14b_inn_vip_taken");
            // Straight to Tuzla can storm and miss the Blood Moon; one road at a time has no storm.
            yield return ToAmbush("Demirgecit");
            yield return Snap("15_vip_ambush");
            var input = Object.FindAnyObjectByType<WorldMapInput>();
            input.Flee();
            Assert.AreEqual(2, state.Cargo);
            yield return new WaitForSeconds(0.3f);
            yield return Snap("16_fled");
            yield return Until(() => state.CurrentCity == "Demirgecit", 15f);
            Assert.IsTrue(input.TravelTo(WorldMapInput.FindCity("Tuzla")));
            yield return Until(() => input.AmbushShown, 15f);
            input.Flee();
            Assert.AreEqual(1, state.Cargo);
            int gold = state.Gold;
            yield return Until(() => state.CurrentCity == "Tuzla", 15f);
            Assert.AreEqual(gold + 120, state.Gold, "the envoy made it before the Blood Moon");
            Assert.IsNull(state.Active);
            Assert.IsNull(state.Ended, "the envoy alone does not win the run");

            // Run 2: fight, Auto-Arrange, the leader falls.
            yield return VipRun(state);
            GiveSoldiers(state);
            state.Formation = new[] { 2, 1, 0 };
            yield return ToAmbush("Tuzla");
            Object.FindAnyObjectByType<WorldMapInput>().Fight();
            yield return WaitForScene(SceneNames.Battle);
            Time.timeScale = 4f;
            try
            {
                var view = Object.FindAnyObjectByType<BattleView>();
                yield return null;
                yield return Snap("18a_before_auto_arrange");
                Assert.IsTrue(view.AutoArrange());
                yield return new WaitForSeconds(1f);
                yield return Snap("18b_auto_arrange");
                int leader = -1;
                for (int i = 0; i < view.Battle.Fighters.Length; i++)
                    if (view.Battle.Fighters[i].Leader)
                        leader = i;
                Assert.AreEqual(0, view.Battle.Rank(leader), "the leader has the most HP, so he leads");
                view.Battle.Fighters[leader].Hp = 1; // the first blow takes him down
                yield return AutoPlay(view);
                Assert.AreEqual(Outcome.Lost, view.Battle.Outcome);
                yield return Snap("19_leader_fell");
                view.Finish();
                yield return null;
                Assert.AreEqual("Kervan Düştü", state.Ended);
                yield return Snap("20_leader_end");
            }
            finally
            {
                Time.timeScale = 1f;
            }

            // Run 3: on the road past the envoy's deadline → Blood Moon.
            yield return VipRun(state);
            yield return Press();
            yield return WaitForScene(SceneNames.WorldMap);
            Assert.IsTrue(Object.FindAnyObjectByType<WorldMapInput>().TravelTo(WorldMapInput.FindCity("Tuzla")));
            yield return null;
            yield return Snap("21a_vip_storm_warning");
            state.QuestTravelled = state.Active.Deadline + 1;
            Assert.IsTrue(state.CheckLost());
            yield return Snap("21_blood_moon");
            state.NewRun();
            yield return null;
            yield return WaitForScene(SceneNames.Inn);
        }

        /// <summary>Sets out from <paramref name="from"/> to <paramref name="to"/> and waits for the given wayside event.</summary>
        private static IEnumerator ToWayside(GameState state, string from, string to, RoadEvent kind)
        {
            state.CurrentCity = from;
            state.Cargo = Verdict.StartCargo;
            SceneManager.LoadScene(SceneNames.WorldMap);
            yield return null;
            yield return WaitForScene(SceneNames.WorldMap);
            var input = Object.FindAnyObjectByType<WorldMapInput>();
            input.caravan.speed = 200f;
            Assert.IsTrue(input.TravelTo(WorldMapInput.FindCity(to)));
            float end = Time.realtimeSinceStartup + 10f;
            while (!input.WaysideShown && Time.realtimeSinceStartup < end)
                yield return null;
            Assert.IsTrue(input.WaysideShown, kind + " waits on the " + from + "–" + to + " road");
            Assert.AreEqual(kind, input.Asked);
            Assert.IsTrue(input.caravan.Paused);
        }

        /// <summary>Flees the ambush that follows and waits for the caravan to reach <paramref name="city"/>.</summary>
        private static IEnumerator FleeAndArrive(GameState state, string city)
        {
            var input = Object.FindAnyObjectByType<WorldMapInput>();
            yield return Until(() => input.AmbushShown);
            input.Flee();
            yield return Until(() => state.CurrentCity == city);
            Assert.AreEqual(city, state.CurrentCity);
        }

        [UnityTest]
        public IEnumerator Wayside_PayTheToll_TakeTheTraveller_Trade()
        {
            SceneManager.LoadScene(SceneNames.Boot);
            yield return WaitForScene(SceneNames.Inn);
            GameState state = GameState.Instance;
            state.NewRun();
            yield return null;
            yield return WaitForScene(SceneNames.Inn);

            // Bridge keeper on the Han–Kumkale road: pay the toll.
            yield return ToWayside(state, SceneNames.HomeCity, "Kumkale", RoadEvent.Bridge);
            yield return Snap("22_bridge_keeper");
            var input = Object.FindAnyObjectByType<WorldMapInput>();
            int gold = state.Gold;
            Assert.IsTrue(input.Answer(true));
            Assert.AreEqual(gold - 15, state.Gold, "the toll is paid");
            Assert.IsFalse(input.caravan.Paused);
            yield return FleeAndArrive(state, "Kumkale");

            // Wounded traveller on the Han–Demirgecit road: take them along; they pay in the next city.
            yield return ToWayside(state, SceneNames.HomeCity, "Demirgecit", RoadEvent.Wounded);
            yield return Snap("23_wounded_traveller");
            input = Object.FindAnyObjectByType<WorldMapInput>();
            Assert.IsTrue(input.Answer(true));
            Assert.AreEqual(25, state.PassengerGold);
            yield return Until(() => input.AmbushShown);
            input.Flee();
            gold = state.Gold;
            yield return Until(() => state.CurrentCity == "Demirgecit");
            Assert.AreEqual(gold + 25, state.Gold, "the traveller pays on arrival");
            Assert.AreEqual(0, state.PassengerGold);

            // Wandering trader on the Yesilvadi–Tuzla road: trade gold for a silver goblet.
            yield return ToWayside(state, "Yesilvadi", "Tuzla", RoadEvent.Trader);
            yield return Snap("24_trader");
            input = Object.FindAnyObjectByType<WorldMapInput>();
            gold = state.Gold;
            int items = state.Bag.Count;
            Assert.IsTrue(input.Answer(true));
            Assert.AreEqual(gold - 20, state.Gold);
            Assert.AreEqual(items + 1, state.Bag.Count, "the goblet is in the bag");
            yield return FleeAndArrive(state, "Tuzla");

            state.NewRun();
            yield return null;
            yield return WaitForScene(SceneNames.Inn);
        }
    }
}
