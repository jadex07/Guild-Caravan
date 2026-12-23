using Game.Runtime;
using Game.Simulation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>Hiring soldiers in the cities, and the enemies that grow with the party. Uses the game's own assets.</summary>
    public sealed class RecruitTests
    {
        private GameState state;
        private UnitData archer, guard, mercenary;

        private static T Asset<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>("Assets/_Project/Data/" + path + ".asset");
        private static EncounterData Ambush => Asset<EncounterData>("Encounters/TestAmbush");

        [SetUp]
        public void Make()
        {
            state = new GameObject("State").AddComponent<GameState>();
            archer = Asset<UnitData>("Units/Archer");
            guard = Asset<UnitData>("Units/HiredGuard");
            mercenary = Asset<UnitData>("Units/Mercenary");
        }

        [TearDown]
        public void Drop() => Object.DestroyImmediate(state.gameObject);

        [Test]
        public void Hire_TakesThePriceAndJoinsAtTheBackOfTheFormation()
        {
            state.Gold = 100;
            state.Hired = new[] { guard, mercenary };
            state.Formation = new[] { 2, 0, 1 };

            Assert.IsTrue(state.Hire(archer, 70));
            Assert.AreEqual(30, state.Gold);
            CollectionAssert.AreEqual(new[] { guard, mercenary, archer }, state.Hired);
            CollectionAssert.AreEqual(new[] { 2, 0, 1, 3 }, state.Formation);
        }

        [Test]
        public void Hire_WithoutEnoughGold_ChangesNothing()
        {
            state.Gold = 69;
            Assert.IsFalse(state.Hire(archer, 70));
            Assert.AreEqual(69, state.Gold);
            Assert.AreEqual(0, state.Hired.Length);
        }

        [Test]
        public void Hire_StopsWhenThePartyIsFull()
        {
            state.Gold = 1000;
            for (int i = 0; i < GameState.MaxHired; i++)
                Assert.IsTrue(state.Hire(archer, 70));
            int gold = state.Gold;
            Assert.IsFalse(state.Hire(archer, 70));
            Assert.AreEqual(gold, state.Gold);
        }

        [Test]
        public void ARunStartsWithTheLeaderAlone()
        {
            Assert.AreEqual(0, state.Hired.Length);
            foreach (string e in new[] { "TestAmbush", "CaveRoom1", "CaveRoom2" })
            {
                UnitData[] party = Asset<EncounterData>("Encounters/" + e).party;
                Assert.AreEqual(1, party.Length, e);
                Assert.IsTrue(party[0].leader, e);
            }
        }

        [Test]
        public void TheStartingGold_HiresTwoSoldiersAtTheInn()
        {
            int sum = 0;
            foreach (RecruitData.Offer o in Resources.Load<RecruitData>("Recruits").In(SceneNames.HomeCity))
                sum += o.price;
            Assert.LessOrEqual(sum, state.Gold);
        }

        [Test]
        public void Dismiss_ClosesTheGapInTheRosterAndTheFormation()
        {
            state.Gold = 10;
            state.Hired = new[] { guard, archer, mercenary };
            state.Formation = new[] { 3, 2, 0, 1 }; // mercenary, archer, leader, guard

            Assert.IsTrue(state.Dismiss(1));
            CollectionAssert.AreEqual(new[] { guard, mercenary }, state.Hired);
            CollectionAssert.AreEqual(new[] { 2, 0, 1 }, state.Formation, "mercenary, leader, guard");
            Assert.AreEqual(10, state.Gold, "no refund");
            Assert.IsFalse(state.Dismiss(2));
            Assert.IsFalse(state.Dismiss(-1));
        }

        [Test]
        public void Arrival_PaysEverySoldierHisWage()
        {
            state.Gold = 100;
            state.Hired = new[] { guard, archer };
            Assert.Greater(guard.wage, 0);
            Assert.AreEqual(guard.wage + archer.wage, state.Wages);

            state.Arrive("Kumkale");
            Assert.AreEqual(100 - guard.wage - archer.wage, state.Gold);
            Assert.AreEqual(guard.wage + archer.wage, state.WagesPaid);
            Assert.AreEqual(0, state.Deserted.Length);
        }

        [Test]
        public void Arrival_TheQuestRewardPaysTheWages()
        {
            state.Gold = 0;
            state.Hired = new[] { archer };
            state.Inn.Arrive(new Quest("Test", "Kumkale", 40));
            Assert.IsTrue(state.TakeQuest());

            Assert.AreEqual(40, state.Arrive("Kumkale"));
            Assert.AreEqual(40 - archer.wage, state.Gold);
            Assert.AreEqual(1, state.Hired.Length);
            var top = new RunRecord[1];
            state.Runs.Top(top);
            Assert.AreEqual(40 - archer.wage, top[0].Gold, "the leaderboard counts the wages");
        }

        [Test]
        public void Arrival_WithoutEnoughGold_TheLastHiredLeaves()
        {
            state.Gold = guard.wage + 1;
            state.Hired = new[] { guard, mercenary, archer };
            state.Formation = new[] { 0, 1, 2, 3 };

            state.Arrive("Kumkale");
            CollectionAssert.AreEqual(new[] { guard }, state.Hired);
            CollectionAssert.AreEqual(new[] { archer, mercenary }, state.Deserted);
            CollectionAssert.AreEqual(new[] { 0, 1 }, state.Formation);
            Assert.AreEqual(1, state.Gold);

            state.Arrive("Tuzla");
            Assert.AreEqual(0, state.Hired.Length);
            Assert.AreEqual(1, state.Gold, "gold never goes below zero");
            Assert.AreEqual(0, state.WagesPaid);
        }

        [TestCase("Han")]
        [TestCase("Kumkale")]
        [TestCase("Demirgecit")]
        [TestCase("Yesilvadi")]
        [TestCase("Tuzla")]
        public void EveryCity_HasSoldiersForHire(string city)
        {
            var recruits = Resources.Load<RecruitData>("Recruits");
            Assert.IsNotNull(recruits, "Resources/Recruits.asset");
            RecruitData.Offer[] offers = recruits.In(city);
            Assert.AreEqual(2, offers.Length);
            foreach (RecruitData.Offer o in offers)
            {
                Assert.IsNotNull(o.unit.prefab);
                Assert.IsFalse(o.unit.leader, "a second leader would lose the run when it falls");
                Assert.Greater(o.price, 0);
                Assert.Greater(o.unit.wage, 0);
            }
        }

        [Test]
        public void EnemiesAndReward_GrowOncePartyOutnumbersTheWave()
        {
            EncounterData ambush = Ambush;
            for (int n = 0; n <= GameState.MaxHired; n++)
            {
                var hired = new UnitData[n];
                for (int i = 0; i < n; i++)
                    hired[i] = archer;
                int theirs = Mathf.Max(3, 1 + n);
                Assert.AreEqual(theirs, ambush.EnemiesAgainst(n).Length, n + " soldiers");

                Battle b = ambush.ToBattle(hired);
                Assert.AreEqual(1 + n, b.PartyCount);
                Assert.AreEqual(1 + n + theirs, b.Fighters.Length);
                Assert.AreEqual(ambush.reward + 10 * (theirs - 3), b.Reward);
            }
        }

        [Test]
        public void SoldiersOfTheSameKind_GetLetters()
        {
            Battle b = Ambush.ToBattle(new[] { archer, guard, archer });
            Assert.AreEqual("Lider Şövalye", b.Fighters[0].Name);
            Assert.AreEqual("Okçu A", b.Fighters[1].Name);
            Assert.AreEqual("Okçu B", b.Fighters[3].Name);
        }

        /// <summary>
        /// Whichever soldiers are hired, even a single one, simple play (spell, else hit, else guard) wins once the
        /// formation is right: some parties must keep the leader at the back, out of the melee.
        /// </summary>
        [TestCase("Encounters/TestAmbush")]
        [TestCase("Encounters/CaveRoom1")]
        [TestCase("Encounters/CaveRoom2")]
        public void BiggerFights_AreStillWinnable(string encounter)
        {
            var data = Asset<EncounterData>(encounter);
            var recruits = Resources.Load<RecruitData>("Recruits");
            Assert.IsNotNull(recruits);
            foreach (RecruitData.Offer o in recruits.offers)
                for (int n = 1; n <= GameState.MaxHired; n++)
                {
                    var hired = new UnitData[n];
                    for (int i = 0; i < n; i++)
                        hired[i] = o.unit;
                    Outcome front = Simple(data, hired).Outcome, back = Simple(data, hired, leaderLast: true).Outcome;
                    TestContext.WriteLine(n + " x " + o.unit.displayName + ": leader in front " + front + ", at the back " + back);
                    Assert.IsTrue(front == Outcome.Won || back == Outcome.Won, n + " x " + o.unit.displayName);
                }
        }

        [Test]
        public void TheInnsTwoSoldiers_WinTheFirstAmbush()
        {
            Battle b = Simple(Ambush, new[] { guard, mercenary });
            TestContext.WriteLine("leader " + b.Fighters[0].Hp + "/" + b.Fighters[0].MaxHp);
            Assert.AreEqual(Outcome.Won, b.Outcome);
        }

        /// <summary>Why soldiers are worth their gold.</summary>
        [Test]
        public void TheLeaderAlone_LosesTheAmbush() => Assert.AreEqual(Outcome.Lost, Simple(Ambush, new UnitData[0]).Outcome);

        private static Battle Simple(EncounterData data, UnitData[] hired, bool leaderLast = false)
        {
            Battle b = data.ToBattle(hired);
            if (leaderLast)
                Assert.IsTrue(b.RotatePartyAfter(0));
            b.RunEnemies();
            for (int turn = 0; turn < 200 && b.Outcome == Outcome.None; turn++)
            {
                int target = b.TargetOf(b.CurrentIndex);
                if (b.CanUse(Move.Spell)) b.Play(Move.Spell);
                else if (target >= 0) b.Play(Move.Attack, target);
                else if (b.CanUse(Move.Defend)) b.Play(Move.Defend);
                else b.Play(Move.Swap, Neighbour(b));
            }
            return b;
        }

        private static int Neighbour(Battle b)
        {
            for (int i = 0; i < b.Fighters.Length; i++)
                if (b.CanUse(Move.Swap, i))
                    return i;
            return -1;
        }
    }
}
