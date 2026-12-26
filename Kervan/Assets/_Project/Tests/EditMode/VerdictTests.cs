using Game.Simulation;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class VerdictTests
    {
        [Test]
        public void GoesOn_WithLeaderWagonsAndTimeLeft()
        {
            Assert.IsNull(Verdict.LoseReason(true, 1, 119f, 120));
            Assert.IsNull(Verdict.LoseReason(true, 3, 999f, 0), "no deadline");
        }

        [Test]
        public void Lost_WhenLeaderFalls() => StringAssert.Contains("Lider", Verdict.LoseReason(false, 3, 0f, 0));

        [Test]
        public void Lost_WhenEveryWagonIsGone() => StringAssert.Contains("vagon", Verdict.LoseReason(true, 0, 0f, 0));

        [Test]
        public void Lost_WhenBloodMoonRises() => StringAssert.Contains("Kanlı Ay", Verdict.LoseReason(true, 2, 121f, 120));

        [Test]
        public void Won_OnlyWithTheWholeOrderOnBoard()
        {
            string[] order = { "Tuz", "Demir" };
            var bag = new GuildMarketBoard(12);
            Assert.IsFalse(Verdict.Won(bag, order, 3));
            bag.Add(new Loot("Tuz", 10, 2));
            bag.Add(new Loot("Tuz", 10, 2));
            Assert.IsFalse(Verdict.Won(bag, order, 3), "two of one do not make up for the other");
            bag.Add(new Loot("Demir", 10, 2));
            Assert.IsTrue(Verdict.Won(bag, order, 1));
            Assert.IsFalse(Verdict.Won(bag, order, 0), "no wagon to bring it");
            Assert.IsFalse(Verdict.Won(bag, new string[0], 3), "nothing ordered");
        }

        [Test]
        public void StormDetour_MissesTheBloodMoon_ButDrivingThroughOrTheSideRoadsMakeIt()
        {
            // Han → Tuzla, a storm on Demirgecit–Tuzla a quarter of the way: turning back there and going round is
            // 19 + 19 + 35 + 56, past 120; driving through counts the struck road twice (33 + 2 × 42) and just makes it;
            // driving Han → Yesilvadi → Tuzla by hand (35 + 56) has no storm.
            Assert.IsNotNull(Verdict.LoseReason(true, 3, 19f + 19f + 35f + 56f, 120));
            Assert.IsNull(Verdict.LoseReason(true, 3, 33f + 2f * 42f, 120));
            Assert.IsNull(Verdict.LoseReason(true, 3, 35f + 56f, 120));
        }
    }
}
