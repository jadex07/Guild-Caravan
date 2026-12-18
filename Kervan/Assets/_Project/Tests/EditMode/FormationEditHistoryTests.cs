using Game.Simulation;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class FormationEditHistoryTests
    {
        // Party roster: 0 Guard, 1 Archer, 2 Mage (BattleTests.TestBattle).
        private static int[] Order(Battle b)
        {
            var order = new int[b.PartyCount];
            b.CopyPartyOrder(order);
            return order;
        }

        [Test]
        public void EachCommand_UndoesBackToTheStart()
        {
            Battle b = BattleTests.TestBattle();
            var history = new FormationEditHistory();

            Assert.IsTrue(history.Do(new RotateCommand(b, 0)));
            CollectionAssert.AreEqual(new[] { 1, 2, 0 }, Order(b));
            Assert.IsTrue(history.Do(new ReverseCommand(b)));
            CollectionAssert.AreEqual(new[] { 0, 2, 1 }, Order(b));
            Assert.IsTrue(history.Do(new SwapCommand(b, 0, 1)));
            CollectionAssert.AreEqual(new[] { 1, 2, 0 }, Order(b));

            history.Undo();
            CollectionAssert.AreEqual(new[] { 0, 2, 1 }, Order(b));
            history.Undo();
            CollectionAssert.AreEqual(new[] { 1, 2, 0 }, Order(b));
            history.Undo();
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, Order(b));
            Assert.IsFalse(history.Undo(), "nothing left to undo");
        }

        [Test]
        public void Redo_ReplaysInOrder()
        {
            Battle b = BattleTests.TestBattle();
            var history = new FormationEditHistory();
            history.Do(new RotateCommand(b, 1));
            history.Do(new ReverseCommand(b));
            int[] after = Order(b);

            history.Undo();
            history.Undo();
            Assert.IsTrue(history.CanRedo);
            history.Redo();
            history.Redo();
            CollectionAssert.AreEqual(after, Order(b));
            Assert.IsFalse(history.Redo());
        }

        [Test]
        public void NewEdit_ClearsRedo()
        {
            Battle b = BattleTests.TestBattle();
            var history = new FormationEditHistory();
            history.Do(new ReverseCommand(b));
            history.Undo();
            history.Do(new SwapCommand(b, 0, 2));

            Assert.IsFalse(history.CanRedo);
            Assert.IsTrue(history.CanUndo);
        }

        [Test]
        public void NoOpEdits_AreNotRecorded()
        {
            Battle b = BattleTests.TestBattle();
            var history = new FormationEditHistory();
            Assert.IsFalse(history.Do(new RotateCommand(b, 2)), "behind the last one: nothing to move");
            Assert.IsFalse(history.Do(new SwapCommand(b, 1, 1)));
            Assert.IsFalse(history.CanUndo);
        }

        [Test]
        public void LoadPartyOrder_TakesOnlyAValidOrder()
        {
            Battle b = BattleTests.TestBattle();
            Assert.IsFalse(b.LoadPartyOrder(new[] { 0, 0, 1 }), "duplicates");
            Assert.IsFalse(b.LoadPartyOrder(new[] { 0, 1, 3 }), "an enemy");
            Assert.IsFalse(b.LoadPartyOrder(new[] { 0, 1 }), "wrong size");
            Assert.IsTrue(b.LoadPartyOrder(new[] { 2, 0, 1 }));
            CollectionAssert.AreEqual(new[] { 2, 0, 1 }, Order(b));
            Assert.AreEqual(0, b.Rank(2));

            b.RunEnemies();
            Assert.IsFalse(b.LoadPartyOrder(new[] { 0, 1, 2 }), "locked once the fight starts");
        }
    }
}
