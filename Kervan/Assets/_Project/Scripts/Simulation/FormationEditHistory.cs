using Game.Collections;

namespace Game.Simulation
{
    /// <summary>An undoable edit (Command pattern). <see cref="Do"/> returns false when it changed nothing.</summary>
    public interface IEditorCommand
    {
        bool Do();
        void Undo();
    }

    /// <summary>R: the caravan turns around; turning it again undoes it.</summary>
    public sealed class ReverseCommand : IEditorCommand
    {
        private readonly Battle battle;
        public ReverseCommand(Battle battle) => this.battle = battle;
        public bool Do() => battle.ReverseParty();
        public void Undo() => battle.ReverseParty();
    }

    /// <summary>Two allies trade places; trading again undoes it.</summary>
    public sealed class SwapCommand : IEditorCommand
    {
        private readonly Battle battle;
        private readonly int a, b;
        public SwapCommand(Battle battle, int a, int b)
        {
            this.battle = battle;
            this.a = a;
            this.b = b;
        }
        public bool Do() => battle.SwapParty(a, b);
        public void Undo() => battle.SwapParty(a, b);
    }

    /// <summary>
    /// Q: split behind a fighter and bring the tail to the front. A B | C D → C D A B. The old last fighter (B… here D)
    /// now ends the first part, so splitting behind it again puts A B C D back.
    /// </summary>
    public sealed class RotateCommand : IEditorCommand
    {
        private readonly Battle battle;
        private readonly int fighter;
        private int oldLast;
        public RotateCommand(Battle battle, int fighter)
        {
            this.battle = battle;
            this.fighter = fighter;
        }
        public bool Do()
        {
            oldLast = battle.PartyLast;
            return fighter != oldLast && battle.RotatePartyAfter(fighter); // behind the last one there is nothing to move
        }
        public void Undo() => battle.RotatePartyAfter(oldLast);
    }

    /// <summary>
    /// Ctrl+Z / Ctrl+Y for the formation editor: done commands on one <see cref="ArrayStack{T}"/>, undone ones on another.
    /// A new edit clears the redo stack.
    /// </summary>
    /// <remarks>Big-O: Do, Undo, Redo — O(1) amortised plus the command's own cost.</remarks>
    public sealed class FormationEditHistory
    {
        private readonly ArrayStack<IEditorCommand> done = new ArrayStack<IEditorCommand>();
        private readonly ArrayStack<IEditorCommand> undone = new ArrayStack<IEditorCommand>();

        public bool CanUndo => done.Count > 0;
        public bool CanRedo => undone.Count > 0;

        public bool Do(IEditorCommand command)
        {
            if (!command.Do())
                return false;
            done.Push(command);
            undone.Clear();
            return true;
        }

        public bool Undo()
        {
            if (!done.TryPop(out IEditorCommand command))
                return false;
            command.Undo();
            undone.Push(command);
            return true;
        }

        public bool Redo()
        {
            if (!undone.TryPop(out IEditorCommand command))
                return false;
            command.Do();
            done.Push(command);
            return true;
        }

        public void Clear()
        {
            done.Clear();
            undone.Clear();
        }
    }
}
