using TMPro;
using UnityEngine;

namespace WonderSound
{
    public sealed partial class GameView
    {
        public void StoryWorkshopPanel(string heading, string details, string instruction)
        {
            ClearChildren(board);
            Box(board, 0, 0, 768, 526, panel);
            Label(board, heading, 28, 28, 712, 70, settings.largeText ? 37 : 33, ink, true);
            Label(board, details, 28, 116, 712, 260, settings.largeText ? 34 : 30, ink);
            Label(board, instruction, 28, 414, 712, 75, settings.largeText ? 28 : 25, muted);
        }
    }
}
