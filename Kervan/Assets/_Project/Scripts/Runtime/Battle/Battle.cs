using System;
using System.Collections.Generic;
using Game.Collections;

namespace Game.Runtime
{
    public enum Side { Party, Enemy }

    /// <summary>What a fighter does on its turn. A fighter's <see cref="Fighter.Special"/> is Attack when it has none.</summary>
    public enum Move { Attack, Defend, Spell }

    public enum Outcome { None, Won, Lost }

    public sealed class Fighter
    {
        public readonly string Name;
        public readonly string Prefab;
        public readonly Side Side;
        public readonly int MaxHp;
        public readonly int Power;
        public readonly int Speed;
        public readonly Move Special;
        public int Hp;
        public bool Defending;

        public Fighter(string name, string prefab, Side side, int hp, int power, int speed, Move special = Move.Attack)
        {
            Name = name;
            Prefab = prefab;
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
    /// Turn-based battle rules, free of Unity so they can be unit tested. Deterministic: fighters act by speed,
    /// enemies always hit the weakest party member. The Time Rune undoes the player's last move together with
    /// the enemy turns that answered it.
    /// </summary>
    public sealed class Battle
    {
        public const int StartRunes = 3;

        public readonly List<Fighter> Fighters;
        public readonly int Reward;
        public int Runes { get; private set; } = StartRunes;

        private readonly RingQueue<int> turns = new RingQueue<int>();
        private readonly ArrayStack<Snapshot> history = new ArrayStack<Snapshot>();

        private struct Snapshot
        {
            public int[] Hp;
            public bool[] Defending;
            public int[] Turns;
        }

        public Battle(List<Fighter> fighters, int reward)
        {
            Fighters = fighters;
            Reward = reward;
            NextActor();
        }

        /// <summary>The fixed encounter behind the map's test button, until road ambushes arrive.</summary>
        public static Battle Test() => new Battle(new List<Fighter>
        {
            new Fighter("Muhafız", "Guard", Side.Party, 40, 6, 3, Move.Defend),
            new Fighter("Okçu", "Archer", Side.Party, 26, 9, 5),
            new Fighter("Büyücü", "Mage", Side.Party, 22, 7, 4, Move.Spell),
            new Fighter("Goblin A", "Goblin", Side.Enemy, 18, 4, 6),
            new Fighter("Goblin B", "Goblin", Side.Enemy, 18, 4, 6),
            new Fighter("İmp", "Imp", Side.Enemy, 26, 6, 2),
        }, 30);

        public int CurrentIndex => turns.Peek();
        public Fighter Current => Fighters[turns.Peek()];
        public bool CanUndo => Runes > 0 && history.Count > 0;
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
            return target >= 0 && target < Fighters.Count && Fighters[target].Alive && Fighters[target].Side != Current.Side;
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

            history.Push(Save());
            TurnEvent mine = Apply(CurrentIndex, move, target);
            EndTurn();
            List<TurnEvent> events = RunEnemies();
            events.Insert(0, mine);
            return events;
        }

        /// <summary>Time Rune: rewinds to just before the player's last move. Costs one rune.</summary>
        public bool Undo()
        {
            if (!CanUndo)
                return false;
            Snapshot s = history.Pop();
            for (int i = 0; i < Fighters.Count; i++)
            {
                Fighters[i].Hp = s.Hp[i];
                Fighters[i].Defending = s.Defending[i];
            }
            turns.Clear();
            foreach (int t in s.Turns)
                turns.Enqueue(t);
            Runes--;
            return true;
        }

        private Snapshot Save()
        {
            var s = new Snapshot { Hp = new int[Fighters.Count], Defending = new bool[Fighters.Count], Turns = new int[turns.Count] };
            for (int i = 0; i < Fighters.Count; i++)
            {
                s.Hp[i] = Fighters[i].Hp;
                s.Defending[i] = Fighters[i].Defending;
            }
            for (int i = 0; i < turns.Count; i++)
                s.Turns[i] = turns[i];
            return s;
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
                    for (int i = 0; i < Fighters.Count; i++)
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
            for (int i = 0; i < Fighters.Count; i++)
            {
                Fighter f = Fighters[i];
                if (f.Side == Side.Party && f.Alive && (best < 0 || f.Hp < Fighters[best].Hp))
                    best = i;
            }
            return best;
        }

        private void EndTurn()
        {
            turns.Dequeue();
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
                    NewRound();
                if (Fighters[turns.Peek()].Alive)
                    break;
                turns.Dequeue();
            }
            Current.Defending = false;
        }

        private void NewRound()
        {
            var order = new List<int>();
            for (int i = 0; i < Fighters.Count; i++)
                if (Fighters[i].Alive)
                    order.Add(i);
            order.Sort((a, b) => Fighters[a].Speed != Fighters[b].Speed ? Fighters[b].Speed.CompareTo(Fighters[a].Speed) : a.CompareTo(b));
            foreach (int i in order)
                turns.Enqueue(i);
        }
    }
}
