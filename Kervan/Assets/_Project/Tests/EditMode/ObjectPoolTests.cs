using System;
using Game.Collections;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class ObjectPoolTests
    {
        private sealed class Thing { }

        [Test]
        public void Get_CreatesOnlyWhenNothingIsFree()
        {
            var pool = new ObjectPool<Thing>(() => new Thing());
            Thing a = pool.Get();
            Thing b = pool.Get();

            Assert.AreNotSame(a, b);
            Assert.AreEqual(2, pool.Created);
            Assert.AreEqual(0, pool.Free);
        }

        [Test]
        public void Release_ThenGet_ReusesTheSameObject()
        {
            var pool = new ObjectPool<Thing>(() => new Thing());
            Thing a = pool.Get();
            pool.Release(a);

            Assert.AreEqual(1, pool.Free);
            Assert.AreSame(a, pool.Get());
            Assert.AreEqual(1, pool.Created);
        }

        [Test]
        public void ManyRounds_NeverCreateMoreThanThePeak()
        {
            var pool = new ObjectPool<Thing>(() => new Thing(), 2);
            var held = new Thing[3];
            for (int round = 0; round < 10; round++)
            {
                for (int i = 0; i < held.Length; i++)
                    held[i] = pool.Get();
                for (int i = 0; i < held.Length; i++)
                    pool.Release(held[i]);
            }

            Assert.AreEqual(3, pool.Created);
            Assert.AreEqual(3, pool.Free);
        }

        [Test]
        public void NullFactoryOrItem_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new ObjectPool<Thing>(null));
            var pool = new ObjectPool<Thing>(() => new Thing());
            Assert.Throws<ArgumentNullException>(() => pool.Release(null));
        }
    }
}
