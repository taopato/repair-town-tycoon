using NUnit.Framework;
using UnityEngine;

namespace RepairTown
{
    public sealed class UstaRulesTests
    {
        [Test]
        public void OldInventoryAndHiredApprenticeSurviveLoading()
        {
            GameSave save = JsonUtility.FromJson<GameSave>("{\"benchParts\":[0,3],\"apprentices\":[true]}");
            UstaRules.Normalize(save);
            CollectionAssert.AreEqual(new[] { 0, 3 }, save.benchParts);
            Assert.IsTrue(save.apprentices[0]);
            Assert.AreEqual(1f, UstaRules.RepairFactor(false, false));
            Assert.AreEqual(1.25f, UstaRules.RepairFactor(false, save.apprentices[0]));
            Assert.AreEqual(2f, UstaRules.RepairFactor(true, false));
        }
    }
}
