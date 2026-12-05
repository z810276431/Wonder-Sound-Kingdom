using System;
using TMPro;
using UnityEngine;

namespace WonderSound
{
    public sealed partial class GameView
    {
        public void UpdatePanel(string notes, int page, string status)
        {
            ClearChildren(board); Box(board, 0, 0, 768, 526, panel);
            string text = string.IsNullOrWhiteSpace(notes) ? "暂无更多更新说明。" : notes.Replace("\r", "");
            const int pageSize = 135;
            int pages = Math.Max(1, (text.Length + pageSize - 1) / pageSize); page = Math.Max(0, Math.Min(pages - 1, page));
            Label(board, status, 24, 20, 720, 80, 33, ink, true);
            Label(board, text.Substring(page * pageSize, Math.Min(pageSize, text.Length - page * pageSize)), 24, 116, 720, 325, 29, ink).richText = false;
            Label(board, "更新说明 " + (page + 1) + " / " + pages, 24, 462, 720, 45, 25, muted);
        }
    }
}
