using Game.Simulation;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class InnQueueTests
    {
        private static InnQueue Line()
        {
            var inn = new InnQueue();
            inn.Arrive(new Quest("Tüccar", "Kumkale", 40));
            inn.Arrive(new Quest("Elçi", "Tuzla", 60));
            return inn;
        }

        [Test]
        public void Take_ServesTheLineInArrivalOrder()
        {
            InnQueue inn = Line();
            Assert.AreEqual("Elçi", inn[1].Title);

            Assert.AreEqual("Tüccar", inn.Take().Title);
            Assert.AreEqual(1, inn.Count);
            Assert.AreEqual("Elçi", inn[0].Title);
        }

        [Test]
        public void Vip_GoesAheadOfTheLine_BestRewardFirst()
        {
            InnQueue inn = Line();
            inn.Arrive(new Quest("Elçi", "Demirgecit", 120, vip: true));
            inn.Arrive(new Quest("Büyük Elçi", "Tuzla", 200, vip: true));
            Assert.AreEqual(4, inn.Count);
            Assert.AreEqual("Büyük Elçi", inn[0].Title);

            Assert.AreEqual("Büyük Elçi", inn.Take().Title);
            Assert.AreEqual("Elçi", inn.Take().Title);
            Assert.AreEqual("Tüccar", inn.Take().Title, "then the line, in order");
        }

        private static string Order(InnQueue inn)
        {
            string s = "";
            for (int i = 0; i < inn.Count; i++)
                s += (i > 0 ? " " : "") + inn[i].Title;
            return s;
        }

        [TestCase(0, "V1", "V2 A B C D")]
        [TestCase(1, "V2", "V1 A B C D")]
        [TestCase(2, "A", "V1 V2 B C D")]
        [TestCase(3, "B", "V1 V2 A C D")]
        [TestCase(5, "D", "V1 V2 A B C")]
        public void Take_PicksAnyQuest_TheRestKeepTheirOrder(int place, string title, string rest)
        {
            var inn = new InnQueue();
            foreach (string t in new[] { "A", "B", "C", "D" })
                inn.Arrive(new Quest(t, "Tuzla", 10));
            inn.Arrive(new Quest("V2", "Tuzla", 100, vip: true));
            inn.Arrive(new Quest("V1", "Tuzla", 200, vip: true));

            Assert.AreEqual(title, inn.Take(place).Title);
            Assert.AreEqual(rest, Order(inn));
        }

        [TestCase(-1)]
        [TestCase(2)]
        public void Take_OutsideTheLine_Fails(int place)
        {
            InnQueue inn = Line();
            Assert.IsNull(inn.Take(place));
            Assert.AreEqual(2, inn.Count);
        }

        [Test]
        public void Take_EmptyLine_Fails()
        {
            Assert.IsNull(new InnQueue().Take());
        }

        [Test]
        public void FleeLoss_FollowsTheGddFormula()
        {
            Assert.AreEqual(25, Ambush.FleeLoss(10, 10, 100), "equal strength loses a quarter");
            Assert.AreEqual(10, Ambush.FleeLoss(10, 40, 100));
            Assert.AreEqual(0, Ambush.FleeLoss(10, 10, 0));
            Assert.AreEqual(0, Ambush.FleeLoss(0, 0, 100));
        }
    }
}
