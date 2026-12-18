using System.Collections.Generic;
using Game.Simulation;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class BattleTests
    {
        // TestBattle(): 0 Guard(40/6/3 Defend) 1 Archer(26/9/5) 2 Mage(22/7/4 Spell) 3 GoblinA(18/4/6) 4 GoblinB(18/4/6) 5 Imp(26/6/2)

        /// <summary>Same numbers as the TestAmbush encounter asset.</summary>
        internal static Battle TestBattle() => new Battle(new[]
        {
            new Fighter("Muhafız", Side.Party, 40, 6, 3, Move.Defend),
            new Fighter("Okçu", Side.Party, 26, 9, 5),
            new Fighter("Büyücü", Side.Party, 22, 7, 4, Move.Spell),
            new Fighter("Goblin A", Side.Enemy, 18, 4, 6),
            new Fighter("Goblin B", Side.Enemy, 18, 4, 6),
            new Fighter("İmp", Side.Enemy, 26, 6, 2),
        }, 30);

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

        [Test]
        public void FastestActFirst_EnemiesHitTheWeakest()
        {
            Battle b = TestBattle();
            Assert.AreEqual(3, b.CurrentIndex, "goblins are fastest");
            List<TurnEvent> events = b.RunEnemies();
            Assert.AreEqual(2, events.Count);
            Assert.AreEqual(2, events[0].Hits[0].Target, "mage has the least hp");
            Assert.AreEqual(14, b.Fighters[2].Hp);
            Assert.AreEqual(1, b.CurrentIndex, "archer is next");
            Assert.IsTrue(b.IsPlayerTurn);
        }

        [Test]
        public void Attack_DealsPower()
        {
            Battle b = Started();
            b.Play(Move.Attack, 3);
            Assert.AreEqual(9, b.Fighters[3].Hp);
            Assert.AreEqual(2, b.CurrentIndex, "mage follows the archer");
        }

        [Test]
        public void Spell_HitsEveryEnemyForHalfPower()
        {
            Battle b = Started();
            b.Play(Move.Attack, 3);
            List<TurnEvent> events = b.Play(Move.Spell);
            Assert.AreEqual(3, events[0].Hits.Count);
            Assert.AreEqual(5, b.Fighters[3].Hp);
            Assert.AreEqual(14, b.Fighters[4].Hp);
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
        public void CanUse_RejectsWrongMoves()
        {
            Battle b = Started(); // archer's turn
            Assert.IsFalse(b.CanUse(Move.Attack, 0), "ally");
            Assert.IsFalse(b.CanUse(Move.Spell), "archer has no spell");
            Assert.IsFalse(b.CanUse(Move.Defend));
            Assert.IsFalse(b.CanUse(Move.Attack, 99));
            Assert.IsTrue(b.CanUse(Move.Attack, 5));
        }

        [Test]
        public void TimeRune_RestoresExactState()
        {
            Battle b = Started();
            int[] before = Hps(b);
            int actor = b.CurrentIndex;
            b.Play(Move.Attack, 3);
            b.Play(Move.Spell);
            b.Play(Move.Attack, 3); // guard kills goblin A, imp answers
            Assert.IsTrue(b.Undo());
            Assert.IsTrue(b.Undo());
            Assert.IsTrue(b.Undo());
            CollectionAssert.AreEqual(before, Hps(b));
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
                b.Play(Move.Attack, 5);
                Assert.IsTrue(b.Undo());
            }
            b.Play(Move.Attack, 5);
            Assert.IsFalse(b.Undo(), "runes spent");
            Assert.IsFalse(b.CanUndo);
        }

        [Test]
        public void DeadFightersLoseTheirTurns()
        {
            Battle b = Started();
            b.Play(Move.Attack, 3);
            b.Play(Move.Spell);
            List<TurnEvent> events = b.Play(Move.Attack, 3);
            Assert.IsTrue(events[0].Hits[0].Killed);
            foreach (TurnEvent e in events)
                Assert.AreNotEqual(3, e.Actor);
            Assert.AreEqual(5, events[1].Actor, "imp closes the round");
            Assert.AreEqual(4, events[2].Actor, "next round starts with the surviving goblin");
        }

        [Test]
        public void GreedyPlay_WinsTheTestBattle()
        {
            Battle b = Started();
            for (int guard = 0; guard < 50 && b.Outcome == Outcome.None; guard++)
            {
                if (b.CanUse(Move.Spell)) { b.Play(Move.Spell); continue; }
                int weakest = -1;
                for (int i = 0; i < b.Fighters.Length; i++)
                    if (b.CanUse(Move.Attack, i) && (weakest < 0 || b.Fighters[i].Hp < b.Fighters[weakest].Hp))
                        weakest = i;
                b.Play(Move.Attack, weakest);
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
