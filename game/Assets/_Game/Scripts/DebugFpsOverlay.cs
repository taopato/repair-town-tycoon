using UnityEngine;

namespace RepairTown
{
    // Development builds only: shows FPS and the slowest frame so phone tests are measurable.
    public sealed class DebugFpsOverlay : MonoBehaviour
    {
        private float elapsed;
        private int frames;
        private float worstFrame;
        private string text = "";
        private GUIStyle style;

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            elapsed += dt;
            frames++;
            if (dt > worstFrame) worstFrame = dt;
            if (elapsed < 0.5f) return;
            text = Mathf.RoundToInt(frames / elapsed) + " FPS  max " + Mathf.RoundToInt(worstFrame * 1000f) + " ms";
            elapsed = 0f;
            frames = 0;
            worstFrame = 0f;
        }

        private void OnGUI()
        {
            if (style == null) style = new GUIStyle(GUI.skin.box) { fontSize = Mathf.Max(18, Screen.height / 70) };
            float width = style.fontSize * 11f;
            // Below the notice toast, so test screenshots never show the two overlapping.
            GUI.Box(new Rect(Screen.width - width - 12f, Screen.height * 0.108f, width, style.fontSize * 1.8f), text, style);
        }
    }
}
