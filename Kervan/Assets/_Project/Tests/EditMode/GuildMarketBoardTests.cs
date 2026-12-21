using Game.Simulation;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class GuildMarketBoardTests
    {
        // Same numbers as the loot assets.
        private static Loot Dagger => new Loot("Goblin Hançeri", 12, 2);
        private static Loot Ring => new Loot("Gümüş Yüzük", 30, 1);
        private static Loot Horn => new Loot("İmp Boynuzu", 25, 3);
        private static Loot Ingot => new Loot("Demir Külçe", 15, 8);

        private static string[] Names(GuildMarketBoard bag)
        {
            var names = new string[bag.Count];
            for (int i = 0; i < bag.Count; i++)
                names[i] = bag[i].Name;
            return names;
        }

        [Test]
        public void Fits_ChecksTheLoadLeft()
        {
            var bag = new GuildMarketBoard(12);
            bag.Add(new Loot("Demir Külçe", 15, 8));
            Assert.IsTrue(bag.Fits(new Loot("Gümüş Kadeh", 35, 2)));
            Assert.IsTrue(bag.Fits(new Loot("Taş", 1, 4)), "exactly full is fine");
            Assert.IsFalse(bag.Fits(new Loot("Kalkan", 20, 5)));
        }

        [Test]
        public void Add_InsertsInPriceOrder()
        {
            var bag = new GuildMarketBoard(100);
            bag.Add(Dagger);
            bag.Add(Ring);
            bag.Add(Ingot);
            bag.Add(Horn);
            CollectionAssert.AreEqual(new[] { "Gümüş Yüzük", "İmp Boynuzu", "Demir Külçe", "Goblin Hançeri" }, Names(bag));
            Assert.AreEqual(82, bag.Value);
            Assert.AreEqual(14, bag.Weight);
        }

        [Test]
        public void SortBy_ReordersAndLaterAddsFollowTheNewColumn()
        {
            var bag = new GuildMarketBoard(100);
            bag.Add(Dagger);
            bag.Add(Ring);
            bag.Add(Ingot);
            bag.SortBy(GuildMarketBoard.ByWeightDesc);
            CollectionAssert.AreEqual(new[] { "Demir Külçe", "Goblin Hançeri", "Gümüş Yüzük" }, Names(bag));
            bag.Add(Horn);
            CollectionAssert.AreEqual(new[] { "Demir Külçe", "İmp Boynuzu", "Goblin Hançeri", "Gümüş Yüzük" }, Names(bag));
            bag.SortBy(GuildMarketBoard.ByNameAsc);
            Assert.AreEqual("Demir Külçe", bag[0].Name);
        }

        [Test]
        public void SortBy_IsStableOnTies()
        {
            var bag = new GuildMarketBoard(100);
            bag.Add(new Loot("A", 10, 2));
            bag.Add(new Loot("B", 20, 2));
            bag.Add(new Loot("C", 30, 2));
            bag.SortBy(GuildMarketBoard.ByWeightAsc); // all the same weight: price order stays
            CollectionAssert.AreEqual(new[] { "C", "B", "A" }, Names(bag));
        }

        [Test]
        public void AutoLoad_GreedyKeepsBestGoldPerWeight()
        {
            var bag = new GuildMarketBoard(12);
            bag.Add(Dagger);
            bag.Add(Ring);
            bag.Add(Horn);
            bag.Add(Ingot); // 14 > 12
            Loot[] left = bag.AutoLoad();

            Assert.AreEqual(1, left.Length);
            Assert.AreEqual("Demir Külçe", left[0].Name, "worst gold per weight");
            Assert.AreEqual(6, bag.Weight);
            CollectionAssert.AreEqual(new[] { "Gümüş Yüzük", "İmp Boynuzu", "Goblin Hançeri" }, Names(bag), "kept in table order");
        }

        [Test]
        public void AutoLoad_SkipsATooHeavyOneButTakesALighterOneAfterIt()
        {
            var bag = new GuildMarketBoard(5);
            bag.Add(new Loot("Heavy", 40, 4));  // 10 per weight
            bag.Add(new Loot("Big", 27, 3));    // 9 per weight, no longer fits after Heavy
            bag.Add(new Loot("Light", 5, 1));   // 5 per weight, still fits
            Loot[] left = bag.AutoLoad();

            Assert.AreEqual(5, bag.Weight);
            Assert.AreEqual(1, left.Length);
            Assert.AreEqual("Big", left[0].Name);
        }

        [Test]
        public void AutoLoad_LeavesNothingWhenEverythingFits()
        {
            var bag = new GuildMarketBoard(12);
            bag.Add(Ingot);
            Assert.AreEqual(0, bag.AutoLoad().Length);
            Assert.AreEqual(1, bag.Count);
        }

        [Test]
        public void RemoveAt_ClosesTheGap()
        {
            var bag = new GuildMarketBoard(100);
            bag.Add(Dagger);
            bag.Add(Ring);
            bag.Add(Horn);
            Assert.AreEqual("İmp Boynuzu", bag.RemoveAt(1).Name);
            CollectionAssert.AreEqual(new[] { "Gümüş Yüzük", "Goblin Hançeri" }, Names(bag));
        }

        [Test]
        public void Leaderboard_ShowsTheBestFive()
        {
            var board = new Leaderboard();
            int[] gold = { 40, 15, 90, 60, 5, 75, 30 };
            foreach (int g in gold)
                board.Add(new RunRecord("Han → X", g));
            var top = new RunRecord[5];
            Assert.AreEqual(5, board.Top(top));
            CollectionAssert.AreEqual(new[] { 90, 75, 60, 40, 30 }, new[] { top[0].Gold, top[1].Gold, top[2].Gold, top[3].Gold, top[4].Gold });
        }

        [Test]
        public void AutoArrange_PutsTheToughestInFront_AndUndoes()
        {
            Battle b = BattleTests.TestBattle();
            b.LoadPartyOrder(new[] { 2, 1, 0 });
            var history = new FormationEditHistory();

            Assert.IsTrue(history.Do(new AutoArrangeCommand(b)));
            Assert.AreEqual(0, b.Rank(0), "guard (40 HP) leads");
            Assert.AreEqual(2, b.Rank(2), "mage (22 HP) at the back");
            Assert.IsFalse(history.Do(new AutoArrangeCommand(b)), "already arranged");

            history.Undo();
            Assert.AreEqual(0, b.Rank(2));
        }

        [Test]
        public void AutoArrange_KeepsThePlayersOrder_ForEqualHp()
        {
            var b = new Battle(new[]
            {
                new Fighter("A", Side.Party, 10, 1, 1),
                new Fighter("B", Side.Party, 30, 1, 1),
                new Fighter("C", Side.Party, 10, 1, 1),
                new Fighter("E", Side.Enemy, 10, 1, 1),
            }, 0);
            b.LoadPartyOrder(new[] { 2, 1, 0 });

            Assert.IsTrue(new FormationEditHistory().Do(new AutoArrangeCommand(b)));
            var order = new int[3];
            b.CopyPartyOrder(order);
            CollectionAssert.AreEqual(new[] { 1, 2, 0 }, order, "B leads; C stays ahead of A as the player had it");
        }
    }
}
