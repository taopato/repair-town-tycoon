using UnityEngine;

namespace RepairTown
{
    // Follow the animated head position without inheriting the head bone's pitch or imported model scale.
    // The old hat was parented to the rotating bone and repeatedly clipped through the scalp.
    public sealed class BuilderHelmetFollower : MonoBehaviour
    {
        private Transform head;
        private Transform body;
        private float height;

        public void Initialize(Transform headBone, Transform builderBody, float brimHeight, float worldScale)
        {
            head = headBone;
            body = builderBody;
            height = brimHeight;
            transform.localScale = Vector3.one * worldScale;
            SnapToHead();
        }

        public void SnapToHead()
        {
            if (head == null || body == null) return;
            transform.SetPositionAndRotation(head.position + Vector3.up * height,
                Quaternion.Euler(0f, body.eulerAngles.y, 0f));
        }

        private void LateUpdate() { SnapToHead(); }
    }
}
