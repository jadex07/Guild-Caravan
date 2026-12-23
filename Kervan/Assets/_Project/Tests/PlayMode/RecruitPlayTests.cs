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
    public sealed class RecruitPlayTests : NewRunFixture
    {
        [UnityTest]
        public IEnumerator HiredSoldiers_MarchAndFight_AgainstMoreEnemies()
        {
            State.CurrentCity = "Yesilvadi";
            State.Gold = 1000;
            yield return Load(SceneNames.City);
            Nav.OpenRecruits();
            yield return Snap("25_recruits");
            Nav.Hire(0);
            Nav.Hire(1);
            Nav.Hire(0);
            Nav.Hire(1);
            Nav.Hire(0);
            Nav.Hire(0); // full by now
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Snap("25b_recruits_full");
            Assert.AreEqual(5, State.Hired.Length);

            yield return Load(SceneNames.WorldMap);
            var train = Object.FindAnyObjectByType<CaravanTrain>();
            Assert.AreEqual(6 + Verdict.StartCargo, train.Order.Split('>').Length, "the soldiers march with the caravan");
            yield return Snap("26_march_with_soldiers");

            yield return Load(SceneNames.Battle);
            var view = Object.FindAnyObjectByType<BattleView>();
            Assert.AreEqual(12, view.Battle.Fighters.Length, "six against six");
            Assert.AreEqual(12, view.fighters.Length);
            foreach (Animator a in view.fighters)
            {
                Vector3 at = Camera.main.WorldToViewportPoint(a.transform.position + Vector3.up);
                Assert.That(at.x, Is.InRange(0.03f, 0.97f), a.name + " is on screen");
            }
            yield return Snap("27_battle_six_a_side");
            Time.timeScale = 6f;
            view.BeginBattle();
            yield return WaitIdle(view);
            yield return Snap("28_battle_six_turn");
            Assert.IsTrue(view.Battle.IsPlayerTurn);
        }

        [UnityTest]
        public IEnumerator Inn_HireThenDismiss()
        {
            yield return Load(SceneNames.Inn);
            yield return null;
            Assert.AreEqual(0, State.Hired.Length, "nobody to begin with");
            GameObject.Find("RecruitButton").GetComponent<Button>().onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Snap("25c_recruits_inn");
            Nav.Hire(0);
            Nav.Hire(1);
            Assert.AreEqual(2, State.Hired.Length, "the starting gold is enough for both");
            Assert.AreEqual(0, State.Gold);
            UnitData second = State.Hired[1];
            yield return Snap("25d_recruits_inn_hired");

            GameObject.Find("Dismiss0").GetComponent<Button>().onClick.Invoke();
            CollectionAssert.AreEqual(new[] { second }, State.Hired);
            Assert.AreEqual(0, State.Gold, "no refund");
            yield return null;
            Assert.IsNull(GameObject.Find("Dismiss1"), "one row left");
        }

        [UnityTest]
        public IEnumerator TheLeaderAlone_StandsAgainstTheWholeWave()
        {
            yield return Load(SceneNames.Battle);
            var view = Object.FindAnyObjectByType<BattleView>();
            yield return null;
            Assert.AreEqual(4, view.fighters.Length);
            Assert.AreEqual(1, view.Battle.PartyCount);
            Assert.AreEqual(4, Object.FindObjectsByType<CapsuleCollider>(FindObjectsSortMode.None).Length, "the scene's archer and mage are gone");
            yield return Snap("27a_battle_alone");
        }

        [UnityTest]
        public IEnumerator Arrival_PaysWages_AndTheUnpaidLeaveTheMarch()
        {
            GiveSoldiers(State);
            State.Gold = State.Hired[0].wage + 1;
            State.Cargo = Verdict.StartCargo;
            yield return Load(SceneNames.WorldMap);
            var train = Object.FindAnyObjectByType<CaravanTrain>();
            Assert.AreEqual(3 + Verdict.StartCargo, train.Order.Split('>').Length);
            string archer = State.Hired[0].displayName, mage = State.Hired[1].displayName;
            var input = Object.FindAnyObjectByType<WorldMapInput>();
            input.caravan.speed = 200f;
            Assert.IsTrue(input.TravelTo(WorldMapInput.FindCity("Demirgecit")));
            float end = Time.realtimeSinceStartup + 20f;
            while (State.CurrentCity != "Demirgecit" && Time.realtimeSinceStartup < end)
            {
                if (input.WaysideShown) input.Answer(false);
                else if (input.AmbushShown)
                {
                    input.Flee();
                    State.Gold = State.Hired[0].wage + 1; // whatever the goblins left
                }
                yield return null;
            }
            Assert.AreEqual("Demirgecit", State.CurrentCity);
            Assert.AreEqual(1, State.Gold, "the archer is paid");
            Assert.AreEqual(1, State.Hired.Length);
            StringAssert.Contains(archer, train.Order);
            StringAssert.DoesNotContain(mage, train.Order);
            yield return Snap("26b_wages");
        }

        private static string StatusText => GameObject.Find("BattleHUD/Status").GetComponentInChildren<Text>().text;

        [UnityTest]
        public IEnumerator TurnMarker_StandsWithWhoeverActs()
        {
            GiveSoldiers(State);
            yield return Load(SceneNames.Battle);
            var view = Object.FindAnyObjectByType<BattleView>();
            Assert.AreEqual(-1, view.Marked, "nobody acts during the formation phase");

            view.BeginBattle();
            yield return new WaitForSeconds(0.3f);
            Assert.GreaterOrEqual(view.Marked, 0);
            Assert.AreEqual(Side.Enemy, view.Battle.Fighters[view.Marked].Side, "the goblins are faster");
            yield return Snap("29_marker_enemy");
            Time.timeScale = 4f;
            yield return WaitIdle(view);
            yield return null;
            int first = view.Battle.CurrentIndex;
            Assert.AreEqual(first, view.Marked);
            yield return Snap("30_marker_party");

            Assert.IsTrue(view.Act(Move.Attack, view.Battle.TargetOf(first)));
            yield return WaitIdle(view);
            yield return null;
            Assert.AreNotEqual(first, view.Marked, "the next fighter's turn");
            Assert.IsTrue(view.Undo());
            yield return null;
            yield return null;
            Assert.AreEqual(first, view.Marked, "back to the rewound fighter");
            StringAssert.StartsWith("Sıra: " + view.Battle.Current.Name, StatusText);
        }
    }
}
