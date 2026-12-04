using UnityEngine;
using WonderSound.Core;

namespace WonderSound
{
    public sealed partial class GameView
    {
        private void RegionalHero(string kind)
        {
            ClearChildren(board);
            Color background = settings.highContrast ? panel : Hex(kind == "ocean" ? "D6EDF2" : kind == "castle" ? "E8E0F0" : "F6E7D0");
            Box(board, 0, 0, 768, 526, background);
            if (kind == "ocean")
            {
                for (int i = 0; i < 6; i++) Circle(board, 70 + i * 120, 100 + i % 2 * 140, 24 + i * 3, settings.highContrast ? Color.white : Hex("A3D4DE"));
                Ellipse(board, 340, 285, 260, 180, Hex("669E7A"));
                Circle(board, 485, 255, 95, Hex("A8D7A9"));
                Circle(board, 500, 240, 12, Hex("183D36"));
                Ellipse(board, 260, 370, 80, 46, Hex("A8D7A9")); Ellipse(board, 405, 370, 80, 46, Hex("A8D7A9"));
                Label(board, "海龟波波 · 一步一步找回方向", 30, 435, 708, 65, 31, ink, true, TMPro.TextAlignmentOptions.Center);
            }
            else if (kind == "castle")
            {
                Box(board, 130, 150, 500, 230, settings.highContrast ? muted : Hex("B4A3C7"));
                Box(board, 100, 80, 115, 300, settings.highContrast ? muted : Hex("C9BDDC"));
                Box(board, 545, 80, 115, 300, settings.highContrast ? muted : Hex("C9BDDC"));
                Circle(board, 380, 190, 120, paper);
                Label(board, "故事钟", 315, 160, 130, 55, 28, ink, true, TMPro.TextAlignmentOptions.Center);
                Owl(board, 380, 320, 145);
                Label(board, "猫头鹰咕咕 · 故事可以反复听", 30, 435, 708, 65, 31, ink, true, TMPro.TextAlignmentOptions.Center);
            }
            else
            {
                for (int i = 0; i < 7; i++) Circle(board, 90 + i * 95, 80 + Mathf.Abs(i - 3) * 12, 45, settings.highContrast ? accent : Hex(i % 2 == 0 ? "DDAA8E" : "A8CBA2"));
                Box(board, 95, 370, 575, 26, settings.highContrast ? accent : Hex("BC9069"));
                Rabbit(board, 280, 285, 155); Owl(board, 490, 285, 150);
                Label(board, "声音庆典 · 每个人都能被听见", 30, 435, 708, 65, 31, ink, true, TMPro.TextAlignmentOptions.Center);
            }
        }
        public void RegionSummary(string title, string status)
        {
            ClearChildren(board);
            Box(board, 0, 0, 768, 526, panel);
            Label(board, title, 30, 25, 708, 80, 38, ink, true);
            Label(board, status, 30, 125, 708, 260, settings.largeText ? 32 : 28, ink);
            Label(board, "听清楚，再确认。\n需要帮助时，伙伴一直在。", 30, 398, 708, 100, 29, muted);
        }
        public void Ocean(RegionSession session, string target, string pet)
        {
            ClearChildren(board); ClearChildren(menu);
            ForestLevelData map = session.Level.map;
            float size = Mathf.Min(480f / map.height, 640f / map.width);
            float left = (768 - map.width * size) / 2;
            for (int y = 0; y < map.height; y++) for (int x = 0; x < map.width; x++)
            {
                var point = new GridPoint(x, y);
                var tile = Box(board, left + x * size, (map.height - 1 - y) * size, size - 6, size - 6, settings.highContrast ? Hex("283F48") : Hex("D6EDF2"));
                string marker = "";
                if (!map.IsWalkable(point)) marker = "珊瑚";
                else if (point == session.Level.targets[session.State.stage]) marker = "目标";
                if (point == session.Position) marker = "我";
                if (marker.Length > 0) Label(tile.rectTransform, marker, 3, size * .25f, size - 12, size * .5f, 28, ink, true, TMPro.TextAlignmentOptions.Center);
            }
            Label(menu, "当前目标：" + target, 0, 12, 640, 85, 36, ink, true);
            Label(menu, "按 L 聆听安全路线。\n确认或空格查询位置。\n走到当前目标会自动收集。", 0, 115, 640, 145, settings.largeText ? 31 : 27, muted);
            Label(menu, "位置 " + (session.Position.x + 1) + " 列 · " + (session.Position.y + 1) + " 行    目标 " + session.State.stage + "/" + session.Level.targets.Length, 0, 275, 640, 65, 29, ink);
            CommandButton(menu, "聆听路线", 0, 365, 300, GameCommand.Listen);
            CommandButton(menu, "暂停冒险", 320, 365, 300, GameCommand.Pause);
            DirectionButtons(menu, 170, 446);
        }
    }
}
