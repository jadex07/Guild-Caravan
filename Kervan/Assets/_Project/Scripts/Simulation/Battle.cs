using System;
using System.Collections.Generic;

namespace Game.Simulation
{
    public enum Side { Party, Enemy }

    /// <summary>What a fighter does on its turn. A fighter's <see cref="Fighter.Special"/> is Attack when it has none.</summary>
    public enum Move { Attack, Defend, Spell, Swap }

    /// <summary>Melee hits only front to front; ranged hits the enemy standing opposite, or the nearest one left.</summary>
    public enum Reach { Melee, Ranged }

    public enum Outcome { None, Won, Lost }

    public sealed class Fighter
    {
        public readonly string Name;
        public readonly Side Side;
        public readonly int MaxHp;
        public readonly int Power;
        public readonly int Speed;
        public readonly Move Special;
        public readonly Reach Reach;
        public int Hp;
        public bool Defending;
        /// <summary>The Leader Knight: when it falls the battle, and the run, is lost.</summary>
        public bool Leader;

        public Fighter(string name, Side side, int hp, int power, int speed, Move special = Move.Attack, Reach reach = Reach.Melee)
        {
            Name = name;
            Side = side;
            MaxHp = Hp = hp;
            Power = power;
            Speed = speed;
            Special = special;
            Reach = reach;
        }

        public bool Alive => Hp > 0;
    }

    public struct Hit
    {
        public int Target;
        public int Damage;
        public bool Killed;
    }

    /// <summary>One turn, for the view to animate.</summary>
    public sealed class TurnEvent
    {
        public int Actor;
        public Move Move;
        /// <summary>The ally swapped with, for <see cref="Move.Swap"/>.</summary>
        public int Target = -1;
        public readonly List<Hit> Hits = new List<Hit>();
    }

    /// <summary>
    /// Turn-based battle rules, free of Unity so they can be unit tested. Deterministic: fighters act by speed
    /// (<see cref="TurnQueue"/>), each side stands in a line (<see cref="CaravanChain"/>) and where you stand decides
    /// whom you can hit (<see cref="Reach"/>). Enemies hit whoever they can reach and guard when they reach no one.
    /// The <see cref="TimeRune"/> undoes the player's last move together with the enemy turns that answered it —
    /// even a lost battle.
    /// </summary>
    public sealed class Battle
    {
        public const int StartRunes = 3;

        public readonly Fighter[] Fighters;
        public readonly int Reward;

        private readonly TurnQueue turns;
        private readonly TimeRune rune;
        private readonly CaravanChain party, enemies;

        /// <summary>Each side lines up in roster order, the first one in front.</summary>
        public Battle(Fighter[] fighters, int reward, int runes = StartRunes)
        {
            Fighters = fighters;
            Reward = reward;
            party = new CaravanChain(fighters);
            enemies = new CaravanChain(fighters);
            for (int i = 0; i < fighters.Length; i++)
                Line(fighters[i].Side).Add(i);
            turns = new TurnQueue(fighters.Length);
            rune = new TimeRune(fighters.Length, runes);
            NextActor();
        }

        public int Runes => rune.Charges;
        public int CurrentIndex => turns.Current;
        public Fighter Current => Fighters[turns.Current];
        public bool CanUndo => rune.CanRewind;
        /// <summary>Before the first turn the player may rearrange the caravan; any turn played ends it.</summary>
        public bool Arranging { get; private set; } = true;

        /// <summary>Formation, R: the whole caravan turns around.</summary>
        public bool ReverseParty()
        {
            if (!Arranging)
                return false;
            party.Reverse();
            return true;
        }

        /// <summary>Formation, Q: split behind <paramref name="fighter"/> and join the tail on in front.</summary>
        public bool RotatePartyAfter(int fighter)
        {
            if (!Arranging || !IsPartyMember(fighter))
                return false;
            party.RotateAfter(fighter);
            return true;
        }

        /// <summary>Formation: sorts the party's chain in place (stable linked-list merge sort).</summary>
        public bool SortParty(Comparison<int> cmp)
        {
            if (!Arranging)
                return false;
            party.MergeSort(cmp);
            return true;
        }

        /// <summary>Formation: any two party members trade places, neighbours or not.</summary>
        public bool SwapParty(int a, int b)
        {
            if (!Arranging || a == b || !IsPartyMember(a) || !IsPartyMember(b))
                return false;
            party.Swap(a, b);
            return true;
        }

        /// <summary>The party member at the back of the caravan.</summary>
        public int PartyLast => party.Last;

        public int PartyCount => party.Count;

        /// <summary>The party's order, front first, as roster indices (for saving the formation).</summary>
        public void CopyPartyOrder(int[] order) => party.CopyTo(order, 0);

        /// <summary>Formation: puts back a saved order. Refused unless it is the same party members, each once.</summary>
        public bool LoadPartyOrder(int[] order)
        {
            if (!Arranging || order == null || order.Length != party.Count)
                return false;
            for (int i = 0; i < order.Length; i++)
            {
                if (!IsPartyMember(order[i]))
                    return false;
                for (int j = 0; j < i; j++)
                    if (order[j] == order[i])
                        return false;
            }
            party.Load(order, 0);
            return true;
        }

        private bool IsPartyMember(int fighter) => fighter >= 0 && fighter < Fighters.Length && Fighters[fighter].Side == Side.Party;

        public bool IsPlayerTurn => Outcome == Outcome.None && Current.Side == Side.Party;

        public Outcome Outcome
        {
            get
            {
                bool party = false, enemy = false;
                foreach (Fighter f in Fighters)
                {
                    if (!f.Alive)
                    {
                        if (f.Leader) return Outcome.Lost;
                        continue;
                    }
                    if (f.Side == Side.Party) party = true;
                    else enemy = true;
                }
                return !enemy ? Outcome.Won : !party ? Outcome.Lost : Outcome.None;
            }
        }

        /// <summary>Place in its side's line, 0 at the front; -1 once fallen.</summary>
        public int Rank(int fighter) => Line(Fighters[fighter].Side).RankOf(fighter);

        /// <summary>Place in its side's line counting the fallen too.</summary>
        public int LinePosition(int fighter) => Line(Fighters[fighter].Side).IndexOf(fighter);

        /// <summary>
        /// The one enemy <paramref name="fighter"/> can strike from where it stands, or -1. Melee: front to front only.
        /// Ranged: the enemy at the same rank, or the last one in line when theirs is shorter.
        /// </summary>
        public int TargetOf(int fighter)
        {
            Fighter f = Fighters[fighter];
            CaravanChain foes = Line(f.Side == Side.Party ? Side.Enemy : Side.Party);
            int rank = Rank(fighter), alive = foes.AliveCount;
            if (rank < 0 || alive == 0)
                return -1;
            if (f.Reach == Reach.Melee)
                return rank == 0 ? foes.AtRank(0) : -1;
            return foes.AtRank(Math.Min(rank, alive - 1));
        }

        public bool CanUse(Move move, int target = -1)
        {
            if (!IsPlayerTurn)
                return false;
            switch (move)
            {
                case Move.Attack:
                    return target >= 0 && target == TargetOf(CurrentIndex);
                case Move.Swap:
                    return target >= 0 && target < Fighters.Length && target != CurrentIndex
                        && Fighters[target].Alive && Fighters[target].Side == Current.Side
                        && Math.Abs(Rank(target) - Rank(CurrentIndex)) == 1;
                default:
                    return Current.Special == move;
            }
        }

        /// <summary>Plays enemy turns until it is the player's turn or the battle is over.</summary>
        public List<TurnEvent> RunEnemies()
        {
            Arranging = false;
            var events = new List<TurnEvent>();
            while (Outcome == Outcome.None && Current.Side == Side.Enemy)
            {
                int target = TargetOf(CurrentIndex);
                events.Add(Apply(CurrentIndex, target >= 0 ? Move.Attack : Move.Defend, target));
                EndTurn();
            }
            return events;
        }

        /// <summary>Plays the player's move and the enemy turns that follow it, in order.</summary>
        public List<TurnEvent> Play(Move move, int target = -1)
        {
            if (!CanUse(move, target))
                throw new InvalidOperationException("Move not allowed: " + move + " -> " + target);

            Save(rune.Record());
            TurnEvent mine = Apply(CurrentIndex, move, target);
            EndTurn();
            List<TurnEvent> events = RunEnemies();
            events.Insert(0, mine);
            return events;
        }

        /// <summary>Time Rune: rewinds to just before the player's last move. Costs one charge.</summary>
        public bool Undo()
        {
            if (!rune.TryRewind(out BattleSnapshot s))
                return false;
            for (int i = 0; i < Fighters.Length; i++)
            {
                Fighters[i].Hp = s.Hp[i];
                Fighters[i].Defending = s.Defending[i];
            }
            party.Load(s.Order, 0);
            enemies.Load(s.Order, party.Count);
            turns.Clear();
            for (int i = 0; i < s.TurnCount; i++)
                turns.Enqueue(s.Turns[i]);
            return true;
        }

        private void Save(BattleSnapshot s)
        {
            for (int i = 0; i < Fighters.Length; i++)
            {
                s.Hp[i] = Fighters[i].Hp;
                s.Defending[i] = Fighters[i].Defending;
            }
            party.CopyTo(s.Order, 0);
            enemies.CopyTo(s.Order, party.Count);
            s.TurnCount = turns.Count;
            for (int i = 0; i < turns.Count; i++)
                s.Turns[i] = turns[i];
        }

        private TurnEvent Apply(int actor, Move move, int target)
        {
            var e = new TurnEvent { Actor = actor, Move = move };
            Fighter a = Fighters[actor];
            switch (move)
            {
                case Move.Defend:
                    a.Defending = true;
                    break;
                case Move.Attack:
                    e.Hits.Add(Damage(target, a.Power));
                    break;
                case Move.Swap:
                    Line(a.Side).Swap(actor, target);
                    e.Target = target;
                    break;
                case Move.Spell:
                    for (int i = 0; i < Fighters.Length; i++)
                        if (Fighters[i].Alive && Fighters[i].Side != a.Side)
                            e.Hits.Add(Damage(i, (a.Power + 1) / 2));
                    break;
            }
            return e;
        }

        private Hit Damage(int target, int amount)
        {
            Fighter f = Fighters[target];
            if (f.Defending)
                amount = (amount + 1) / 2;
            f.Hp = Math.Max(0, f.Hp - amount);
            return new Hit { Target = target, Damage = amount, Killed = !f.Alive };
        }

        private CaravanChain Line(Side side) => side == Side.Party ? party : enemies;

        private void EndTurn()
        {
            turns.Advance();
            NextActor();
        }

        /// <summary>Skips the dead, starts a new round when the queue runs dry, and ends the new actor's guard.</summary>
        private void NextActor()
        {
            if (Outcome != Outcome.None)
                return;
            while (true)
            {
                if (turns.Count == 0)
                    turns.BuildRound(Fighters);
                if (Fighters[turns.Current].Alive)
                    break;
                turns.Advance();
            }
            Current.Defending = false;
        }
    }
}
