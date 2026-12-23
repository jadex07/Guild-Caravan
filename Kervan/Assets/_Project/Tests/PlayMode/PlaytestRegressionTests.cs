using System.Collections;
using System.Collections.Generic;
using Game.Runtime;
using Game.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using static Game.Tests.PlayMode.SceneFlowPlayTests;

namespace Game.Tests.PlayMode
{
    /// <summary>Bugs found in the December playtest review.</summary>
    public sealed class PlaytestRegressionTests : NewRunFixture
    {
        [UnityTest]
        public IEnumerator SlowFrame_ArrivalDoesNotSkipTheAmbush()
        {
            yield return Load(SceneNames.WorldMap);
            var input = Object.FindAnyObjectByType<WorldMapInput>();
            input.caravan.speed = 100000f; // the whole road in one frame
            Assert.IsTrue(input.TravelTo(WorldMapInput.FindCity("Kumkale")));
            yield return null;
            yield return null;
            Assert.IsTrue(input.WaysideShown, "the bridge keeper still asks");
            input.Answer(false);
            yield return null;
            yield return null;
            Assert.IsTrue(input.AmbushShown, "the goblins still strike");
            Assert.AreEqual("Yolda", State.CurrentCity);
            input.Flee();
            yield return null;
            yield return null;
            Assert.AreEqual("Kumkale", State.CurrentCity, "the trip ends once every question is answered");
        }

        // ---- Battle ----

        [UnityTest]
        public IEnumerator CaveRoomOneLost_ResultButtonEndsTheRun()
        {
            yield return Load(SceneNames.WorldMap);
            State.Cave = Object.FindAnyObjectByType<WorldMapInput>().cave;
            State.CaveRoom = 0;
            yield return Load(SceneNames.Battle);
            Time.timeScale = 4f;
            var view = Object.FindAnyObjectByType<BattleView>();
            Assert.IsTrue(view.MoreRooms, "lost before the last room");
            foreach (Fighter f in view.Battle.Fighters)
                if (f.Leader)
                    f.Hp = 1; // the first blow takes him down
            yield return AutoPlay(view);
            Assert.AreEqual(Outcome.Lost, view.Battle.Outcome);

            GameObject.Find("Result").GetComponentInChildren<Button>().onClick.Invoke();
            yield return null;
            Assert.AreEqual("Kervan Düştü", State.Ended, "Bitir must lead out of a lost cave room");
        }

        [UnityTest]
        public IEnumerator WonBattle_CannotBeRewound()
        {
            yield return Load(SceneNames.Battle);
            Time.timeScale = 4f;
            var view = Object.FindAnyObjectByType<BattleView>();
            foreach (Fighter f in view.Battle.Fighters)
                if (f.Side == Side.Enemy)
                    f.Hp = 1;
            yield return AutoPlay(view);
            Assert.AreEqual(Outcome.Won, view.Battle.Outcome);
            int runes = view.Battle.Runes;
            Assert.IsTrue(view.Battle.CanUndo, "charges and moves are left, so only the win can stop it");

            Assert.IsFalse(view.Undo(), "the win stands");
            Assert.AreEqual(runes, view.Battle.Runes);
            Assert.AreEqual(Outcome.Won, view.Battle.Outcome);
        }

        // ---- Menu ----

        private static List<RaycastResult> HitsAt(Vector2 point)
        {
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
            return hits;
        }

        /// <summary>The button a click at <paramref name="point"/> would press, or null.</summary>
        private static Button ButtonAt(Vector2 point)
        {
            List<RaycastResult> hits = HitsAt(point);
            return hits.Count > 0 ? hits[0].gameObject.GetComponentInParent<Button>() : null;
        }

        [UnityTest]
        public IEnumerator OpenMenu_KeepsClicksFromTheGameBehindIt()
        {
            yield return null;
            var nav = (RectTransform)GameObject.Find("NavButton").transform;
            Vector2 onButton = nav.TransformPoint(nav.rect.center);
            var onScene = new Vector2(Screen.width * 0.1f, Screen.height * 0.4f);
            Assert.AreSame(nav.gameObject, ButtonAt(onButton).gameObject, "clickable while no menu is open");
            Assert.AreEqual(0, HitsAt(onScene).Count, "clicks reach the scene while no menu is open");

            Nav.OpenMenu();
            yield return null;
            yield return null;
            Assert.IsNull(ButtonAt(onButton), "the button behind the menu");
            Assert.Greater(HitsAt(onScene).Count, 0, "the scene behind the menu");

            Nav.Back();
            yield return null;
            yield return null;
            Assert.AreSame(nav.gameObject, ButtonAt(onButton).gameObject, "clickable again once the menu is closed");
        }

        /// <summary>Clicks the UI at the middle of the named object, through whatever lies on top there.</summary>
        private static void ClickOn(string name)
        {
            var rt = (RectTransform)GameObject.Find(name).transform;
            Vector2 at = rt.TransformPoint(rt.rect.center);
            Button hit = ButtonAt(at);
            Assert.IsNotNull(hit, name + " can be clicked");
            Assert.AreEqual(name, hit.name);
            ExecuteEvents.Execute(hit.gameObject, new PointerEventData(EventSystem.current) { position = at }, ExecuteEvents.pointerClickHandler);
        }

        [UnityTest]
        public IEnumerator InnBoard_TheClickedQuestIsMarkedAndTaken()
        {
            yield return Load(SceneNames.Inn);
            yield return null;
            Quest first = State.Inn[0], second = State.Inn[1], third = State.Inn[2];
            Assert.AreEqual("Quest0", GameObject.Find("Marker").transform.parent.name, "the front one is picked to begin with");

            ClickOn("Quest1");
            Assert.AreEqual("Quest1", GameObject.Find("Marker").transform.parent.name);
            ClickOn("Quest2");
            Assert.AreEqual("Quest2", GameObject.Find("Marker").transform.parent.name, "the mark follows the click");
            Assert.IsNull(State.Inn.Active, "picking does not take it yet");
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Snap("1c_quest_picked");

            ClickOn("TakeQuest");
            Assert.AreSame(third, State.Inn.Active);
            Assert.AreEqual(2, State.Inn.Count);
            Assert.AreSame(first, State.Inn[0], "the others keep their place");
            Assert.AreSame(second, State.Inn[1]);
            yield return null;
            Assert.IsNull(GameObject.Find("Marker"), "nothing to pick while a quest is carried");
            Nav.PickQuest(0);
            Assert.AreSame(third, State.Inn.Active);
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Snap("1d_quest_taken");
        }

        /// <summary>Presses and releases a key, as the player would.</summary>
        private static IEnumerator Tap(Key key)
        {
            Keyboard keyboard = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        [UnityTest]
        public IEnumerator OpenMenu_KeepsKeysFromTheBattle()
        {
            // The test runner's Game view has no focus, and keys are dropped without it.
            InputSettings settings = InputSystem.settings;
            InputSettings.BackgroundBehavior background = settings.backgroundBehavior;
            InputSettings.EditorInputBehaviorInPlayMode editor = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            try
            {
                yield return Load(SceneNames.Battle);
                Time.timeScale = 4f;
                var view = Object.FindAnyObjectByType<BattleView>();
                view.BeginBattle();
                yield return WaitIdle(view);
                Assert.IsTrue(view.Act(Move.Attack, view.Battle.TargetOf(view.Battle.CurrentIndex)));
                yield return WaitIdle(view);

                Nav.OpenMenu();
                yield return Tap(Key.Z);
                Assert.AreEqual(Battle.StartRunes, view.Battle.Runes, "Z behind the menu must not use the Time Rune");

                Nav.Back();
                yield return Tap(Key.Z);
                Assert.AreEqual(Battle.StartRunes - 1, view.Battle.Runes, "Z works again once the menu is closed");
            }
            finally
            {
                settings.backgroundBehavior = background;
                settings.editorInputBehaviorInPlayMode = editor;
            }
        }

        [UnityTest]
        public IEnumerator OpenScreens_CloseWhenTheSceneChanges()
        {
            Nav.OpenMarket();
            yield return Press();
            yield return WaitForScene(SceneNames.WorldMap);
            Assert.AreEqual(0, Nav.Screens.Count, "the market does not follow the caravan onto the map");
        }

        [UnityTest]
        public IEnumerator EndScreen_NoMenuOpensBehindIt()
        {
            State.Cargo = 0;
            Assert.IsTrue(State.CheckLost());
            Nav.OpenMenu();
            Nav.OpenMarket();
            yield return null;
            Assert.AreEqual(0, Nav.Screens.Count);
        }

        // ---- Storm reroutes ----

        /// <summary>Drives one whole trip, refusing everything on the way, and counts what the caravan met by <see cref="RoadEvent"/>.</summary>
        private static IEnumerator Drive(string from, string to, int[] met)
        {
            State.CurrentCity = from;
            yield return Load(SceneNames.WorldMap);
            var input = Object.FindAnyObjectByType<WorldMapInput>();
            input.caravan.speed = 60f; // slow enough that no frame jumps over a stretch of road
            Assert.IsTrue(input.TravelTo(WorldMapInput.FindCity(to)));
            bool storm = false;
            float end = Time.realtimeSinceStartup + 40f;
            while (State.CurrentCity != to && Time.realtimeSinceStartup < end)
            {
                storm |= State.StormRoad >= 0;
                if (input.WaysideShown)
                {
                    met[(int)input.Asked]++;
                    input.Answer(false);
                }
                else if (input.CaveShown)
                {
                    met[(int)RoadEvent.Cave]++;
                    input.SkipCave();
                }
                else if (input.StormShown)
                    input.GoRound();
                else if (input.AmbushShown)
                    input.Flee();
                yield return null;
            }
            Assert.AreEqual(to, State.CurrentCity);
            Assert.IsTrue(storm, "the trip was meant to be rerouted by a storm");
        }

        [UnityTest]
        public IEnumerator StormTurnsTheCaravanBack_TravellerIsMetOnce()
        {
            var met = new int[6];
            yield return Drive(SceneNames.HomeCity, "Tuzla", met); // Han → (towards Demirgecit, back) → Han → Yesilvadi → Tuzla
            Assert.AreEqual(1, met[(int)RoadEvent.Wounded]);
        }

        [UnityTest]
        public IEnumerator StormOntoTheCaveRoad_CaveIsMet()
        {
            var met = new int[6];
            yield return Drive("Tuzla", "Kumkale", met); // Tuzla → Yesilvadi → Han → Kumkale
            Assert.AreEqual(1, met[(int)RoadEvent.Cave]);
        }

        [UnityTest]
        public IEnumerator StormOffTheCaveRoad_CaveIsNotMetElsewhere()
        {
            var met = new int[6];
            yield return Drive("Demirgecit", "Yesilvadi", met); // Demirgecit → Han → Kumkale → Yesilvadi
            Assert.AreEqual(0, met[(int)RoadEvent.Cave]);
        }
    }
}
