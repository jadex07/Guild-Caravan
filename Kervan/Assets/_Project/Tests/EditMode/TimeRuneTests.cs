using Game.Simulation;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class TimeRuneTests
    {
        [Test]
        public void KeepsOnlyTheLastTenMoves()
        {
            var rune = new TimeRune(1, 99);
            for (int i = 0; i < 15; i++)
                rune.Record().Hp[0] = i;
            Assert.AreEqual(TimeRune.History, rune.Recorded);
            for (int i = 14; i >= 5; i--)
            {
                Assert.IsTrue(rune.TryRewind(out BattleSnapshot s));
                Assert.AreEqual(i, s.Hp[0]);
            }
            Assert.IsFalse(rune.TryRewind(out _), "older moves fell off the buffer");
        }

        [Test]
        public void RecyclesSnapshots()
        {
            var rune = new TimeRune(1, 99);
            BattleSnapshot first = rune.Record();
            for (int i = 1; i < TimeRune.History; i++)
                rune.Record();
            Assert.AreSame(first, rune.Record(), "the 11th move reuses the oldest slot instead of allocating");

            Assert.IsTrue(rune.TryRewind(out BattleSnapshot rewound));
            Assert.AreSame(rewound, rune.Record(), "a rewound slot is reused by the next move");
        }

        [Test]
        public void ChargesLimitRewinds()
        {
            var rune = new TimeRune(1, 2);
            rune.Record();
            rune.Record();
            rune.Record();
            Assert.IsTrue(rune.TryRewind(out _));
            Assert.IsTrue(rune.TryRewind(out _));
            Assert.IsFalse(rune.CanRewind);
            Assert.AreEqual(0, rune.Charges);
        }
    }

    public sealed class TurnQueueTests
    {
        [Test]
        public void BuildRound_FastestFirst_TiesKeepRosterOrder_SkipsDead()
        {
            var fighters = new[]
            {
                new Fighter("a", Side.Party, 1, 1, 3),
                new Fighter("b", Side.Party, 1, 1, 7),
                new Fighter("c", Side.Enemy, 0, 1, 9),
                new Fighter("d", Side.Enemy, 1, 1, 3),
                new Fighter("e", Side.Enemy, 1, 1, 7),
            };
            var q = new TurnQueue(fighters.Length);
            q.BuildRound(fighters);
            CollectionAssert.AreEqual(new[] { 1, 4, 0, 3 }, new[] { q[0], q[1], q[2], q[3] });
            Assert.AreEqual(4, q.Count);
            Assert.AreEqual(1, q.Current);
            q.Advance();
            Assert.AreEqual(4, q.Current);
        }
    }
}
