using System;
using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    public sealed partial class RepairTownGame
    {
        // Android's back button arrives as Escape: it presses the close button of the topmost open panel.
        private void TickBackButton()
        {
            if (!Input.GetKeyDown(KeyCode.Escape)) return;
            if (photoMode) { ExitPhotoMode(); return; }
            Button top = TopmostCloseButton();
            if (top != null) top.onClick.Invoke();
        }

        private Button TopmostCloseButton()
        {
            Button top = null;
            int topDepth = -1;
            foreach (var pair in buttons)
            {
                Button button = pair.Value;
                if (!pair.Key.EndsWith("Close", StringComparison.Ordinal) && !pair.Key.EndsWith("X", StringComparison.Ordinal)) continue;
                if (button == null || !button.IsActive() || !button.IsInteractable() || button.targetGraphic == null) continue;
                int depth = button.targetGraphic.depth;
                if (depth <= topDepth) continue;
                topDepth = depth;
                top = button;
            }
            return top;
        }
    }
}
