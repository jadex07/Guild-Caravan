using System.Collections.Generic;
using Game.Simulation;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class BattleTests
    {
        // TestBattle(), front of each line first:
        //   party 0 Guard(40/6/3 melee, Defend) 1 Archer(26/9/5 ranged) 2 Mage(22/7/4 ranged, Spell)
        //   enemy 3 GoblinA(18/4/6 melee)        4 GoblinB(18/4/6 melee)  5 Imp(26/6/2 ranged)

        /// <summary>Same numbers as the TestAmbush encounter asset.</summary>
        internal static Battle TestBattle() => new Battle(new[]
        {
            new Fighter("Muhafız", Side.Party, 40, 6, 3, Move.Defend, Reach.Melee),
            new Fighter("Okçu", Side.Party, 26, 9, 5, Move.Attack, Reach.Ranged),
            new Fighter("Büyücü", Side.Party, 22, 7, 4, Move.Spell, Reach.Ranged),
            new Fighter("Goblin A", Side.Enemy, 18, 4, 6, Move.Attack, Reach.Melee),
            new Fighter("Goblin B", Side.Enemy, 18, 4, 6, Move.Attack, Reach.Melee),
            new Fighter("İmp", Side.Enemy, 26, 6, 2, Move.Attack, Reach.Ranged),
        }, 30);

        /// <summary>After the goblins' opening turns; the archer is up.</summary>
        private static Battle Started()
        {
            Battle b = TestBattle();
            b.RunEnemies();
            return b;
        }

        private static int[] Hps(Battle b)
        {
            var hp = new int[b.Fighters.Length];
            for (int i = 0; i < hp.Length; i++)
                hp[i] = b.Fighters[i].Hp;
            return hp;
        }

        private static int[] Ranks(Battle b)
        {
            var rank = new int[b.Fighters.Length];
            for (int i = 0; i < rank.Length; i++)
                rank[i] = b.Rank(i);
            return rank;
        }

        [Test]
        public void FastestActFirst_FrontGoblinHitsTheGuard_BackGoblinWaits()
        {
            Battle b = TestBattle();
            Assert.AreEqual(3, b.CurrentIndex, "goblins are fastest");
            List<TurnEvent> events = b.RunEnemies();
            Assert.AreEqual(2, events.Count);
            Assert.AreEqual(0, events[0].Hits[0].Target, "melee reaches only the front");
            Assert.AreEqual(36, b.Fighters[0].Hp);
            Assert.AreEqual(Move.Defend, events[1].Move, "goblin B reaches no one from the second rank");
            Assert.AreEqual(1, b.CurrentIndex, "archer is next");
            Assert.IsTrue(b.IsPlayerTurn);
        }

        [Test]
        public void Reach_DecidesWhoCanBeHit()
        {
            Battle b = Started();
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 0, 1, 2 }, Ranks(b));
            Assert.AreEqual(3, b.TargetOf(0), "guard: front to front");
            Assert.AreEqual(4, b.TargetOf(1), "archer: the goblin opposite");
            Assert.AreEqual(5, b.TargetOf(2), "mage: the imp opposite");
            Assert.AreEqual(-1, b.TargetOf(4), "goblin B is not in front");
            Assert.AreEqual(2, b.TargetOf(5), "imp: the mage opposite");
            Assert.IsTrue(b.CanUse(Move.Attack, 4));
            Assert.IsFalse(b.CanUse(Move.Attack, 3), "archer cannot pick the front goblin");
            Assert.IsFalse(b.CanUse(Move.Attack, 5));
        }

        [Test]
        public void Ranged_HitsTheLastFoe_WhenTheirLineIsShorter()
        {
            var b = new Battle(new[]
            {
                new Fighter("T", Side.Party, 10, 1, 1),
                new Fighter("A", Side.Party, 10, 1, 1, Move.Attack, Reach.Ranged),
                new Fighter("B", Side.Party, 10, 1, 1, Move.Attack, Reach.Ranged),
                new Fighter("E", Side.Enemy, 10, 1, 1),
            }, 0);
            Assert.AreEqual(3, b.TargetOf(1));
            Assert.AreEqual(3, b.TargetOf(2));
            Assert.AreEqual(0, b.TargetOf(3));
        }

        [Test]
        public void Attack_DealsPower_HalvedOnAGuardingFoe()
        {
            Battle b = Started();
            b.Play(Move.Attack, 4);
            Assert.AreEqual(13, b.Fighters[4].Hp, "9 halved and rounded up is 5");
            Assert.AreEqual(2, b.CurrentIndex, "mage follows the archer");
        }

        [Test]
        public void Spell_HitsEveryEnemyForHalfPower()
        {
            Battle b = Started();
            b.Play(Move.Attack, 4);
            List<TurnEvent> events = b.Play(Move.Spell);
            Assert.AreEqual(3, events[0].Hits.Count);
            Assert.AreEqual(14, b.Fighters[3].Hp);
            Assert.AreEqual(11, b.Fighters[4].Hp, "still guarding");
            Assert.AreEqual(22, b.Fighters[5].Hp);
        }

        [Test]
        public void Defend_HalvesDamageUntilOwnNextTurn()
        {
            var b = new Battle(new[]
            {
                new Fighter("G", Side.Party, 10, 1, 5, Move.Defend),
                new Fighter("E", Side.Enemy, 10, 5, 1),
            }, 0);
            b.Play(Move.Defend);
            Assert.AreEqual(7, b.Fighters[0].Hp, "5 halved and rounded up is 3");
            Assert.IsFalse(b.Fighters[0].Defending, "guard drops at the start of its next turn");
            b.Play(Move.Attack, 1);
            Assert.AreEqual(2, b.Fighters[0].Hp);
        }

        [Test]
        public void Death_ClosesTheLine_AndTheFallenLoseTheirTurns()
        {
            var b = new Battle(new[]
            {
                new Fighter("P", Side.Party, 20, 50, 9),
                new Fighter("E1", Side.Enemy, 10, 1, 5),
                new Fighter("E2", Side.Enemy, 10, 3, 1),
            }, 0);
            List<TurnEvent> events = b.Play(Move.Attack, 1);
            Assert.IsTrue(events[0].Hits[0].Killed);
            Assert.AreEqual(2, events.Count, "E1 is skipped");
            Assert.AreEqual(2, events[1].Actor);
            Assert.AreEqual(Move.Attack, events[1].Move, "E2 stepped up to the front and can strike");
            Assert.AreEqual(17, b.Fighters[0].Hp);
            Assert.AreEqual(0, b.Rank(2));
            Assert.AreEqual(-1, b.Rank(1));
        }

        [Test]
        public void Swap_TradesPlacesWithANeighbour()
        {
            Battle b = Started(); // archer's turn, rank 1
            Assert.IsTrue(b.CanUse(Move.Swap, 0));
            Assert.IsTrue(b.CanUse(Move.Swap, 2));
            Assert.IsFalse(b.CanUse(Move.Swap, 1), "self");
            Assert.IsFalse(b.CanUse(Move.Swap, 3), "enemy");

            List<TurnEvent> events = b.Play(Move.Swap, 0);
            Assert.AreEqual(Move.Swap, events[0].Move);
            Assert.AreEqual(0, events[0].Target);
            Assert.AreEqual(0, b.Rank(1));
            Assert.AreEqual(1, b.Rank(0));
            Assert.AreEqual(3, b.TargetOf(1), "archer in front now shoots the front goblin");
            Assert.AreEqual(-1, b.TargetOf(0), "guard reaches no one from behind");

            Assert.AreEqual(2, b.CurrentIndex, "mage, rank 2");
            Assert.IsTrue(b.CanUse(Move.Swap, 0));
            Assert.IsFalse(b.CanUse(Move.Swap, 1), "not a neighbour");
        }

        [Test]
        public void Formation_ReverseRotateAndSwap()
        {
            Battle b = TestBattle();
            Assert.IsTrue(b.Arranging);
            Assert.IsTrue(b.ReverseParty());
            CollectionAssert.AreEqual(new[] { 2, 1, 0 }, new[] { b.Rank(0), b.Rank(1), b.Rank(2) });
            b.ReverseParty();

            Assert.IsTrue(b.RotatePartyAfter(0), "guard | archer mage → archer mage guard");
            CollectionAssert.AreEqual(new[] { 2, 0, 1 }, new[] { b.Rank(0), b.Rank(1), b.Rank(2) });
            Assert.IsTrue(b.RotatePartyAfter(0), "behind the last one: nothing to move");
            CollectionAssert.AreEqual(new[] { 2, 0, 1 }, new[] { b.Rank(0), b.Rank(1), b.Rank(2) });

            Assert.IsTrue(b.SwapParty(0, 1), "not neighbours, still fine before the fight");
            CollectionAssert.AreEqual(new[] { 0, 2, 1 }, new[] { b.Rank(0), b.Rank(1), b.Rank(2) });
            Assert.IsFalse(b.SwapParty(0, 3), "enemies are not ours to move");
            Assert.IsFalse(b.RotatePartyAfter(4));
        }

        [Test]
        public void Formation_DecidesWhoTakesTheFirstBlow()
        {
            Battle b = TestBattle();
            b.ReverseParty(); // mage in front
            b.RunEnemies();
            Assert.AreEqual(18, b.Fighters[2].Hp, "goblin A hits the new front");
            Assert.AreEqual(40, b.Fighters[0].Hp);
        }

        [Test]
        public void Formation_LocksOnceTheFightStarts()
        {
            Battle b = Started();
            Assert.IsFalse(b.Arranging);
            Assert.IsFalse(b.ReverseParty());
            Assert.IsFalse(b.RotatePartyAfter(0));
            Assert.IsFalse(b.SwapParty(0, 2));
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, new[] { b.Rank(0), b.Rank(1), b.Rank(2) });
        }

        [Test]
        public void CanUse_RejectsWrongMoves()
        {
            Battle b = Started(); // archer's turn
            Assert.IsFalse(b.CanUse(Move.Attack, 0), "ally");
            Assert.IsFalse(b.CanUse(Move.Spell), "archer has no spell");
            Assert.IsFalse(b.CanUse(Move.Defend));
            Assert.IsFalse(b.CanUse(Move.Attack, 99));
            Assert.IsFalse(b.CanUse(Move.Swap, 99));
            Assert.IsTrue(b.CanUse(Move.Attack, 4));
        }

        [Test]
        public void TimeRune_RestoresHpAndTheLine()
        {
            Battle b = Started();
            int[] hp = Hps(b), ranks = Ranks(b);
            int actor = b.CurrentIndex;
            b.Play(Move.Swap, 0);
            b.Play(Move.Spell);
            b.Play(Move.Defend); // guard, then the imp and a new round answer
            Assert.IsTrue(b.Undo());
            Assert.IsTrue(b.Undo());
            Assert.IsTrue(b.Undo());
            CollectionAssert.AreEqual(hp, Hps(b));
            CollectionAssert.AreEqual(ranks, Ranks(b));
            Assert.AreEqual(actor, b.CurrentIndex);
            Assert.AreEqual(0, b.Runes);
        }

        [Test]
        public void TimeRune_HasLimitedCharges()
        {
            Battle b = Started();
            Assert.IsFalse(b.Undo(), "nothing to undo yet");
            Assert.AreEqual(Battle.StartRunes, b.Runes);
            for (int i = 0; i < Battle.StartRunes; i++)
            {
                b.Play(Move.Attack, 4);
                Assert.IsTrue(b.Undo());
            }
            b.Play(Move.Attack, 4);
            Assert.IsFalse(b.Undo(), "runes spent");
            Assert.IsFalse(b.CanUndo);
        }

        /// <summary>Spell if you can, else hit whoever you reach, else guard, else step forward.</summary>
        internal static void PlayGreedy(Battle b, out Move move, out int target)
        {
            int me = b.CurrentIndex;
            target = b.TargetOf(me);
            move = b.CanUse(Move.Spell) ? Move.Spell
                : target >= 0 ? Move.Attack
                : b.CanUse(Move.Defend) ? Move.Defend
                : Move.Swap;
            if (move == Move.Swap)
                for (int i = 0; i < b.Fighters.Length; i++)
                    if (b.Fighters[i].Side == Side.Party && b.Rank(i) == b.Rank(me) - 1)
                        target = i;
        }

        [Test]
        public void GreedyPlay_WinsTheTestBattle()
        {
            Battle b = Started();
            for (int turn = 0; turn < 50 && b.Outcome == Outcome.None; turn++)
            {
                PlayGreedy(b, out Move move, out int target);
                b.Play(move, target);
            }
            Assert.AreEqual(Outcome.Won, b.Outcome);
            Assert.IsFalse(b.IsPlayerTurn);
        }

        [Test]
        public void TimeRune_CanRewindADefeat()
        {
            var b = new Battle(new[]
            {
                new Fighter("P", Side.Party, 5, 1, 9),
                new Fighter("E", Side.Enemy, 50, 5, 1),
            }, 0);
            b.Play(Move.Attack, 1);
            Assert.AreEqual(Outcome.Lost, b.Outcome);
            Assert.IsTrue(b.Undo());
            Assert.AreEqual(Outcome.None, b.Outcome);
            Assert.IsTrue(b.IsPlayerTurn);
            Assert.AreEqual(50, b.Fighters[1].Hp);
        }

        [Test]
        public void LeaderFalls_IsALoss_EvenWithAlliesStanding()
        {
            var b = new Battle(new[]
            {
                new Fighter("Lider", Side.Party, 3, 1, 1) { Leader = true },
                new Fighter("Okçu", Side.Party, 30, 1, 1, Move.Attack, Reach.Ranged),
                new Fighter("E", Side.Enemy, 50, 5, 9),
            }, 0);
            b.RunEnemies();
            Assert.IsTrue(b.Fighters[1].Alive);
            Assert.AreEqual(Outcome.Lost, b.Outcome);
        }

        [Test]
        public void PartyWipe_IsALoss()
        {
            var b = new Battle(new[]
            {
                new Fighter("P", Side.Party, 3, 1, 1),
                new Fighter("E", Side.Enemy, 50, 5, 9),
            }, 0);
            b.RunEnemies();
            Assert.AreEqual(Outcome.Lost, b.Outcome);
        }
    }
}
