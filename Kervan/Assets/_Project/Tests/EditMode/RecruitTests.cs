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
        private UnitData archer;

        private static T Asset<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>("Assets/_Project/Data/" + path + ".asset");
        private static EncounterData Ambush => Asset<EncounterData>("Encounters/TestAmbush");

        [SetUp]
        public void Make()
        {
            state = new GameObject("State").AddComponent<GameState>();
            archer = Asset<UnitData>("Units/Archer");
        }

        [TearDown]
        public void Drop() => Object.DestroyImmediate(state.gameObject);

        [Test]
        public void Hire_TakesThePriceAndJoinsAtTheBackOfTheFormation()
        {
            state.Gold = 100;
            state.Formation = new[] { 2, 0, 1 };

            Assert.IsTrue(state.Hire(archer, 70));
            Assert.AreEqual(30, state.Gold);
            CollectionAssert.AreEqual(new[] { archer }, state.Hired);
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
            }
        }

        [Test]
        public void EnemiesAndReward_GrowWithEverySoldier()
        {
            EncounterData ambush = Ambush;
            int power = 0;
            for (int n = 0; n <= GameState.MaxHired; n++)
            {
                var hired = new UnitData[n];
                for (int i = 0; i < n; i++)
                    hired[i] = archer;
                int theirs = EncounterData.Power(ambush.EnemiesAgainst(n));
                Assert.Greater(theirs, power, n + " soldiers");
                power = theirs;

                Battle b = ambush.ToBattle(hired);
                Assert.AreEqual(ambush.party.Length + n, b.PartyCount);
                Assert.AreEqual(ambush.party.Length + n + ambush.Enemies.Length + n, b.Fighters.Length);
                Assert.AreEqual(ambush.reward + 10 * n, b.Reward);
            }
        }

        [Test]
        public void SoldiersOfTheSameKind_GetLetters()
        {
            Battle b = Ambush.ToBattle(new[] { archer });
            Assert.AreEqual("Lider Şövalye", b.Fighters[0].Name);
            Assert.AreEqual("Okçu A", b.Fighters[1].Name);
            Assert.AreEqual("Okçu B", b.Fighters[3].Name);
        }

        /// <summary>The fights stay winnable with simple play (spell, else hit, else guard), whichever soldiers are hired.</summary>
        [TestCase("Encounters/TestAmbush")]
        [TestCase("Encounters/CaveRoom1")]
        [TestCase("Encounters/CaveRoom2")]
        public void BiggerFights_AreStillWinnable(string encounter)
        {
            var data = Asset<EncounterData>(encounter);
            var recruits = Resources.Load<RecruitData>("Recruits");
            Assert.IsNotNull(recruits);
            foreach (RecruitData.Offer o in recruits.offers)
                for (int n = 0; n <= GameState.MaxHired; n++)
                {
                    var hired = new UnitData[n];
                    for (int i = 0; i < n; i++)
                        hired[i] = o.unit;
                    Battle b = data.ToBattle(hired);
                    b.RunEnemies();
                    for (int turn = 0; turn < 200 && b.Outcome == Outcome.None; turn++)
                    {
                        int target = b.TargetOf(b.CurrentIndex);
                        if (b.CanUse(Move.Spell)) b.Play(Move.Spell);
                        else if (target >= 0) b.Play(Move.Attack, target);
                        else if (b.CanUse(Move.Defend)) b.Play(Move.Defend);
                        else b.Play(Move.Swap, Neighbour(b));
                    }
                    TestContext.WriteLine(n + " x " + o.unit.displayName + ": " + b.Outcome + ", leader " + b.Fighters[0].Hp + "/" + b.Fighters[0].MaxHp);
                    Assert.AreEqual(Outcome.Won, b.Outcome, n + " x " + o.unit.displayName);
                }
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
