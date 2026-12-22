using Game.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class UIScreenStackTests
    {
        private GameObject menu, controls;

        [SetUp]
        public void Make()
        {
            menu = new GameObject("Menu");
            controls = new GameObject("Controls");
            menu.SetActive(false);
            controls.SetActive(false);
        }

        [TearDown]
        public void Drop()
        {
            Object.DestroyImmediate(menu);
            Object.DestroyImmediate(controls);
        }

        [Test]
        public void Push_ShowsOnlyTheTopScreen()
        {
            var stack = new UIScreenStack();
            stack.Push(menu);
            Assert.IsTrue(menu.activeSelf);
            stack.Push(controls);

            Assert.IsFalse(menu.activeSelf);
            Assert.IsTrue(controls.activeSelf);
            Assert.AreSame(controls, stack.Top);
        }

        [Test]
        public void Pop_GoesBackOneScreen()
        {
            var stack = new UIScreenStack();
            stack.Push(menu);
            stack.Push(controls);

            Assert.IsTrue(stack.Pop());
            Assert.IsFalse(controls.activeSelf);
            Assert.IsTrue(menu.activeSelf);
            Assert.IsTrue(stack.Pop());
            Assert.IsFalse(menu.activeSelf);
            Assert.IsFalse(stack.Pop(), "nothing open");
            Assert.IsNull(stack.Top);
        }

        [Test]
        public void Push_ScreenAlreadyOpen_IsIgnored()
        {
            var stack = new UIScreenStack();
            stack.Push(menu);
            stack.Push(menu);
            Assert.AreEqual(1, stack.Count);
            stack.Push(controls);
            stack.Push(menu);

            Assert.AreEqual(2, stack.Count);
            Assert.AreSame(controls, stack.Top);
            Assert.IsFalse(menu.activeSelf);
        }

        [Test]
        public void Clear_ClosesEverything()
        {
            var stack = new UIScreenStack();
            stack.Push(menu);
            stack.Push(controls);
            stack.Clear();

            Assert.AreEqual(0, stack.Count);
            Assert.IsFalse(menu.activeSelf);
            Assert.IsFalse(controls.activeSelf);
        }
    }
}
