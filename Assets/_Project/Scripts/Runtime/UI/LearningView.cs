using UnityEngine;
using TMPro;
using WonderSound.Core;

namespace WonderSound
{
    public sealed partial class GameView
    {
        public void LearningPanel(string prompt, LearningCheckpoint state, LearningKind kind, bool editing)
        {
            ClearChildren(board);
            Box(board, 0, 0, 768, 526, panel);
            Label(board, prompt, 24, 18, 720, 175, settings.largeText ? 30 : 27, ink);
            Label(board, editing ? "输入区 · 可以打字" : state.candidates ? "候选区 · 听释义选字" : "操作区 · 上下选择", 24, 204, 720, 45, 28, muted, true);
            string typed = state.buffer.Insert(state.cursor, "│");
            if (kind == LearningKind.Chinese)
            {
                Label(board, "正文：" + state.draft.Insert(state.draftCursor, state.buffer.Length == 0 ? "│" : ""), 24, 262, 720, 105, 35, ink, true);
                Label(board, "拼音：" + typed, 24, 376, 720, 70, 33, ink);
            }
            else Label(board, "输入：" + typed, 24, 278, 720, 130, 42, ink, true);
            Label(board, kind == LearningKind.Spelling ? "第 " + (state.part + 1) + " 个音节 · 逐个回车或整词输入后回车" : "当前题和草稿会保存 · 提示不扣星", 24, 465, 720, 42, 25, muted);
            footer.text = "F1 帮助  F2 重听  F3 回读  Tab 输入/操作  退格修改  Esc 暂停";
        }
    }
}
