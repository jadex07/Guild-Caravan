using System;
using System.Collections.Generic;

namespace Game.Simulation
{
    public enum Side { Party, Enemy }

    /// <summary>What a fighter does on its turn. A fighter's <see cref="Fighter.Special"/> is Attack when it has none.</summary>
    public enum Move { Attack, Defend, Spell }

    public enum Outcome { None, Won, Lost }

    public sealed class Fighter
    {
        public readonly string Name;
        public readonly Side Side;
        public readonly int MaxHp;
        public readonly int Power;
        public readonly int Speed;
        public readonly Move Special;
        public int Hp;
        public bool Defending;

        public Fighter(string name, Side side, int hp, int power, int speed, Move special = Move.Attack)
        {
            Name = name;
            Side = side;
            MaxHp = Hp = hp;
            Power = power;
            Speed = speed;
            Special = special;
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
        public readonly List<Hit> Hits = new List<Hit>();
    }

    /// <summary>
    /// Turn-based battle rules, free of Unity so they can be unit tested. Deterministic: fighters act by speed
    /// (<see cref="TurnQueue"/>), enemies always hit the weakest party member. The <see cref="TimeRune"/> undoes the
    /// player's last move together with the enemy turns that answered it — even a lost battle.
    /// </summary>
    public sealed class Battle
    {
        public const int StartRunes = 3;

        public readonly Fighter[] Fighters;
        public readonly int Reward;

        private readonly TurnQueue turns;
        private readonly TimeRune rune;

        public Battle(Fighter[] fighters, int reward, int runes = StartRunes)
        {
            Fighters = fighters;
            Reward = reward;
            turns = new TurnQueue(fighters.Length);
            rune = new TimeRune(fighters.Length, runes);
            NextActor();
        }

        public int Runes => rune.Charges;
        public int CurrentIndex => turns.Current;
        public Fighter Current => Fighters[turns.Current];
        public bool CanUndo => rune.CanRewind;
        public bool IsPlayerTurn => Outcome == Outcome.None && Current.Side == Side.Party;

        public Outcome Outcome
        {
            get
            {
                bool party = false, enemy = false;
                foreach (Fighter f in Fighters)
                {
                    if (!f.Alive) continue;
                    if (f.Side == Side.Party) party = true;
                    else enemy = true;
                }
                return !enemy ? Outcome.Won : !party ? Outcome.Lost : Outcome.None;
            }
        }

        public bool CanUse(Move move, int target = -1)
        {
            if (!IsPlayerTurn)
                return false;
            if (move != Move.Attack)
                return Current.Special == move;
            return target >= 0 && target < Fighters.Length && Fighters[target].Alive && Fighters[target].Side != Current.Side;
        }

        /// <summary>Plays enemy turns until it is the player's turn or the battle is over.</summary>
        public List<TurnEvent> RunEnemies()
        {
            var events = new List<TurnEvent>();
            while (Outcome == Outcome.None && Current.Side == Side.Enemy)
            {
                events.Add(Apply(CurrentIndex, Move.Attack, WeakestParty()));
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

        private int WeakestParty()
        {
            int best = -1;
            for (int i = 0; i < Fighters.Length; i++)
            {
                Fighter f = Fighters[i];
                if (f.Side == Side.Party && f.Alive && (best < 0 || f.Hp < Fighters[best].Hp))
                    best = i;
            }
            return best;
        }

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
