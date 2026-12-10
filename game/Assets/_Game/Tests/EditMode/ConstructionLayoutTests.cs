using NUnit.Framework;
using UnityEngine;

namespace RepairTown.Tests
{
    public sealed class ConstructionLayoutTests
    {
        [Test]
        public void RenovationStaffHaveSeparateInteriorSpacesOnEveryPlot()
        {
            float[] plotColumns = { -5.5f, 5.5f, 16.5f };
            float[] plotRows = { 1.4f, 1.4f + RepairTownGame.RowSpacing };
            foreach (float x in plotColumns)
            foreach (float z in plotRows)
            {
                var center = new Vector3(x, 0f, z);
                var door = center + Vector3.back * 2.3f;
                var previous = center;
                for (int slot = 0; slot < 7; slot++)
                {
                    Vector3 rest = center + BuildRules.RefitRestOffset(slot);
                    Assert.That(Mathf.Abs(rest.x - center.x), Is.LessThan(4f));
                    Assert.That(rest.z, Is.InRange(door.z + 1f, center.z + 3.95f));
                    Assert.That(Mathf.Abs(rest.z - (center.z - 6.3f)), Is.GreaterThan(1.2f));
                    Assert.That(rest.z - (center.z + 1.9f), Is.GreaterThan(1.2f),
                        "Leave clearance behind the builders' interior work spots.");
                    if (slot > 0) Assert.That(Vector3.Distance(rest, previous), Is.GreaterThan(0.7f));
                    previous = rest;
                }
            }
        }
    }
}
