using UnityEngine;

namespace RepairTown
{
    // Follow the animated head pose without inheriting the imported rig's scale.
    public sealed class BuilderHelmetFollower : MonoBehaviour
    {
        private Transform head;
        private Vector3 brimInHead;
        private Quaternion rotationInHead;

        public void Initialize(Transform headAnchor, Vector3 brim, Quaternion rotation, float scale)
        {
            head = headAnchor;
            brimInHead = head.InverseTransformPoint(brim);
            rotationInHead = Quaternion.Inverse(head.rotation) * rotation;
            transform.localScale = Vector3.one * scale;
            SnapToHead();
        }

        private void LateUpdate() { SnapToHead(); }

        public void SnapToHead()
        {
            if (head == null) return;
            transform.SetPositionAndRotation(head.TransformPoint(brimInHead), head.rotation * rotationInHead);
        }
    }
}
