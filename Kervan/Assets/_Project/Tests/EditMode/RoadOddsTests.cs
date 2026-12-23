using Game.Runtime;
using Game.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class RoadOddsTests
    {
        private static readonly RoadData.Road[] Roads =
        {
            new RoadData.Road { a = "Han", b = "Kumkale" }, new RoadData.Road { a = "Han", b = "Demirgecit" },
            new RoadData.Road { a = "Yesilvadi", b = "Tuzla" }
        };

        [Test]
        public void Roam_AlwaysAnotherRoad_InRange_AndClearOfTheOthers()
        {
            var odds = ScriptableObject.CreateInstance<RoadOddsData>();
            var luck = new System.Random(7);
            // The keeper's bridge, written from the other end.
            var taken = new[] { new RoadSpot { a = "Kumkale", b = "Han", along = 0.7f } };
            var last = new RoadSpot { a = "Yesilvadi", b = "Tuzla", along = 0.4f };
            var seen = new int[Roads.Length];
            for (int i = 0; i < 2000; i++)
            {
                RoadSpot s = odds.Roam(luck, Roads, last, taken);
                Assert.IsFalse(s.a == last.a && s.b == last.b, "it moved to another road");
                Assert.That(s.along, Is.InRange(odds.roamFrom, odds.roamTo));
                if (s.b == "Kumkale")
                    Assert.GreaterOrEqual(Mathf.Abs(s.along - 0.3f), RoadOddsData.Elbow - 1e-4f, "not on the bridge");
                for (int r = 0; r < Roads.Length; r++)
                    if (Roads[r].b == s.b)
                        seen[r]++;
                last = s;
            }
            foreach (int n in seen)
                Assert.Greater(n, 300, "every road gets its turn");
        }

        [Test]
        public void Asset_HasOddsThatLeaveRoomForLuck()
        {
            var odds = Resources.Load<RoadOddsData>("RoadOdds");
            Assert.IsNotNull(odds);
            CollectionAssert.AreEqual(new[] { RoadEvent.Wounded, RoadEvent.Trader }, odds.roaming);
            Assert.That(odds.ambushChance, Is.InRange(0.1f, 0.95f));
            Assert.That(odds.stormChance, Is.InRange(0.1f, 0.95f));
            Assert.Less(odds.ambushFrom, odds.ambushTo);
            Assert.Less(odds.stormFrom, odds.stormTo);
            Assert.LessOrEqual(odds.stormTo, 0.42f, "the storm strikes before the first city of every two-road trip");
        }

        [Test]
        public void Recruits_TellWhereTheRangedSoldiersAre() =>
            Assert.AreEqual("Okçu: Kumkale, Yesilvadi   ·   Büyücü: Yesilvadi, Tuzla", Resources.Load<RecruitData>("Recruits").RangedSellers());
    }
}
