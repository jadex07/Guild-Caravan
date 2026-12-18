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
        public void TakeNext_ServesTheLineInArrivalOrder()
        {
            InnQueue inn = Line();
            Assert.AreEqual("Elçi", inn[1].Title);

            Assert.IsTrue(inn.TakeNext());
            Assert.AreEqual("Tüccar", inn.Active.Title);
            Assert.AreEqual(1, inn.Count);
            Assert.AreEqual("Elçi", inn[0].Title);
        }

        [Test]
        public void TakeNext_OneQuestAtATime()
        {
            InnQueue inn = Line();
            Assert.IsTrue(inn.TakeNext());
            Assert.IsFalse(inn.TakeNext(), "the caravan is already carrying one");
            Assert.AreEqual(1, inn.Count);
        }

        [Test]
        public void TakeNext_EmptyLine_Fails()
        {
            Assert.IsFalse(new InnQueue().TakeNext());
        }

        [Test]
        public void Deliver_PaysOnlyAtTheDestination()
        {
            InnQueue inn = Line();
            inn.TakeNext();

            Assert.AreEqual(0, inn.Deliver("Tuzla"));
            Assert.IsNotNull(inn.Active);
            Assert.AreEqual(40, inn.Deliver("Kumkale"));
            Assert.IsNull(inn.Active);
            Assert.AreEqual(0, inn.Deliver("Kumkale"));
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
