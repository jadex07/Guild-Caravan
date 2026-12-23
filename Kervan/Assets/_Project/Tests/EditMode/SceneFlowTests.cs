using Game.Runtime;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class SceneFlowTests
    {
        [Test]
        public void Inn_OffersTheMap()
        {
            Assert.IsTrue(SceneFlow.TryGetAction(SceneNames.Inn, SceneNames.HomeCity, false, out string label, out string target));
            Assert.AreEqual(SceneNames.WorldMap, target);
            Assert.AreEqual("Haritaya Çık", label);
        }

        [Test]
        public void City_OffersTheMap()
        {
            Assert.IsTrue(SceneFlow.TryGetAction(SceneNames.City, "Kumkale", false, out _, out string target));
            Assert.AreEqual(SceneNames.WorldMap, target);
        }

        [Test]
        public void CityNames_AreShownInTurkish()
        {
            Assert.IsTrue(SceneFlow.TryGetAction(SceneNames.WorldMap, "Yesilvadi", false, out string label, out _));
            Assert.AreEqual("Yeşilvadi Şehrine Gir", label);
            Assert.AreEqual("Han → Demirgeçit", SceneNames.Shown("Han → Demirgecit"));
            Assert.AreEqual("Kumkale", SceneNames.Shown("Kumkale"));
        }

        [Test]
        public void Map_AtHomeCity_OffersTheInn()
        {
            Assert.IsTrue(SceneFlow.TryGetAction(SceneNames.WorldMap, SceneNames.HomeCity, false, out _, out string target));
            Assert.AreEqual(SceneNames.Inn, target);
        }

        [Test]
        public void Map_AtOtherCity_OffersThatCity()
        {
            Assert.IsTrue(SceneFlow.TryGetAction(SceneNames.WorldMap, "Kumkale", false, out string label, out string target));
            Assert.AreEqual(SceneNames.City, target);
            StringAssert.Contains("Kumkale", label);
        }

        [Test]
        public void Map_WhileMoving_OffersNothing()
        {
            Assert.IsFalse(SceneFlow.TryGetAction(SceneNames.WorldMap, "Kumkale", true, out string label, out string target));
            Assert.IsNull(label);
            Assert.IsNull(target);
        }

        [Test]
        public void Boot_OffersNothing()
        {
            Assert.IsFalse(SceneFlow.TryGetAction(SceneNames.Boot, SceneNames.HomeCity, false, out _, out _));
        }
    }
}
