using UnityEngine;

namespace RepairTown
{
    // Grey puffs rising from a broken item; the game hides this object once the repair is done.
    public sealed class BrokenSmoke : MonoBehaviour
    {
        private Transform[] puffs;
        private float clock;

        private void Awake()
        {
            puffs = new Transform[transform.childCount];
            for (int i = 0; i < puffs.Length; i++) puffs[i] = transform.GetChild(i);
            clock = Random.value;
        }

        private void Update()
        {
            clock += Time.deltaTime * 0.8f;
            for (int i = 0; i < puffs.Length; i++)
            {
                float t = (clock + i / (float)puffs.Length) % 1f;
                puffs[i].localPosition = new Vector3(Mathf.Sin((clock + i) * 3f) * 0.05f, 0.05f + t * 0.45f, 0f);
                puffs[i].localScale = Vector3.one * Mathf.Lerp(0.12f, 0.02f, t);
            }
        }
    }
}
