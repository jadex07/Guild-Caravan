using Game.Collections;
using UnityEngine;

namespace Game.Runtime
{
    /// <summary>
    /// Menu history on an <see cref="ArrayStack{T}"/>: opening a screen hides the one under it, Back (Esc) closes the top one
    /// and shows the previous again.
    /// </summary>
    /// <remarks>Big-O: Push, Pop — O(1); Clear — O(n) for n open screens.</remarks>
    public sealed class UIScreenStack
    {
        private readonly ArrayStack<GameObject> screens = new ArrayStack<GameObject>(4);

        public int Count => screens.Count;
        public GameObject Top => screens.Count > 0 ? screens.Peek() : null;

        public void Push(GameObject screen)
        {
            if (screens.TryPeek(out GameObject below))
                below.SetActive(false);
            screen.SetActive(true);
            screens.Push(screen);
        }

        /// <summary>Back: closes the top screen. False when nothing is open.</summary>
        public bool Pop()
        {
            if (!screens.TryPop(out GameObject top))
                return false;
            top.SetActive(false);
            if (screens.TryPeek(out GameObject below))
                below.SetActive(true);
            return true;
        }

        /// <summary>Closes every screen.</summary>
        public void Clear()
        {
            while (Pop()) { }
        }
    }
}
