using NUnit.Framework;
using UnityEngine;

namespace RepairTown.Tests
{
    public sealed class BuilderHelmetTests
    {
        [Test]
        public void HelmetFollowsHeadWithoutTiltingOrInheritingHeadScale()
        {
            GameObject body = new GameObject("Builder body");
            GameObject head = new GameObject("Animated head");
            GameObject hat = new GameObject("Hard hat");
            try
            {
                head.transform.SetParent(body.transform, false);
                hat.transform.SetParent(body.transform, false);
                body.transform.position = new Vector3(3f, 0f, -2f);
                body.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                head.transform.localPosition = new Vector3(0f, 1.5f, 0f);
                head.transform.localScale = Vector3.one * 0.01f;
                BuilderHelmetFollower follower = hat.AddComponent<BuilderHelmetFollower>();
                follower.Initialize(head.transform, body.transform, 0.25f, 0.7f);

                head.transform.localPosition += new Vector3(0.1f, -0.15f, 0f);
                head.transform.localRotation = Quaternion.Euler(50f, 0f, 30f);
                follower.SnapToHead();

                Assert.Less(Vector3.Distance(hat.transform.position, head.transform.position + Vector3.up * 0.25f), 0.001f);
                Assert.Less(Quaternion.Angle(hat.transform.rotation, body.transform.rotation), 0.001f);
                Assert.AreEqual(0.7f, hat.transform.lossyScale.x, 0.001f);
            }
            finally
            {
                Object.DestroyImmediate(body);
            }
        }
    }
}
