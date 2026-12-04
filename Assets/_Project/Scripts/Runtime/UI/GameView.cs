using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using WonderSound.Core;

namespace WonderSound
{
    public sealed class MenuEntry
    {
        public string label;
        public string[] speech;
        public Action activate;
        public Action<int> adjust;
        public bool disabled;
        public MenuEntry(string label, string[] speech, Action activate, Action<int> adjust = null, bool disabled = false)
        { this.label = label; this.speech = speech; this.activate = activate; this.adjust = adjust; this.disabled = disabled; }
    }

    public sealed partial class GameView : MonoBehaviour
    {
        private RectTransform root;
        private RectTransform content;
        private RectTransform board;
        private RectTransform menu;
        private TextMeshProUGUI caption;
        private TextMeshProUGUI counter;
        private TextMeshProUGUI footer;
        private TMP_FontAsset font;
        private Sprite rounded;
        private Sprite circle;
        private readonly List<Image> rows = new List<Image>();
        private readonly List<TextMeshProUGUI> rowLabels = new List<TextMeshProUGUI>();
        private AccessibilitySettings settings;
        private Color ink;
        private Color paper;
        private Color panel;
        private Color accent;
        private Color muted;
        private int lastFocus;
        public event Action<int, bool> MenuPointer;
        public event Action<GameCommand> CommandPointer;
        public event Action<Vector2> DirectionPointer;
        public event Action<int> NotePointer;
        public void Initialize(AccessibilitySettings preferences)
        {
            settings = preferences;
            var nativeFont = Resources.Load<Font>("Fonts/NotoSansSC-Regular");
            if (nativeFont == null) throw new InvalidOperationException("Chinese font missing.");
            font = TMP_FontAsset.CreateFontAsset(nativeFont, 48, 6, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 2048, 2048);
            font.isMultiAtlasTexturesEnabled = true;
            font.atlasPopulationMode = AtlasPopulationMode.Dynamic;
            rounded = Shape(false);
            circle = Shape(true);
            var canvasObject = new GameObject("Accessible Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            root = canvasObject.GetComponent<RectTransform>();
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 1000);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            if (EventSystem.current == null)
            {
                var events = new GameObject("Pointer Events", typeof(EventSystem), typeof(InputSystemUIInputModule));
                events.transform.SetParent(transform, false);
                var module = events.GetComponent<InputSystemUIInputModule>();
                module.AssignDefaultActions(); module.move = null; module.submit = null; module.cancel = null;
            }
        }
        private void Palette()
        {
            ink = settings.highContrast ? Color.white : Hex("183D36");
            paper = settings.highContrast ? Hex("10171E") : Hex("F1F3E9");
            panel = settings.highContrast ? Hex("192731") : Hex("FFFFFF");
            accent = settings.highContrast ? Hex("FFE177") : Hex("D9ECCB");
            muted = settings.highContrast ? Hex("D6E4EE") : Hex("527064");
            paper *= settings.brightness; paper.a = 1;
        }
        public void Page(string title, string description, int stars, string badge = "奇妙声音王国  /  王国冒险")
        {
            Palette();
            if (content != null) { content.gameObject.SetActive(false); Destroy(content.gameObject); }
            rows.Clear(); rowLabels.Clear();
            content = Rect("Page", root, 0, 0, 1600, 1000);
            content.anchorMin = content.anchorMax = new Vector2(.5f, 1); content.anchoredPosition = new Vector2(-800, 0);
            Box(content, 0, 0, 1600, 1000, paper, false);
            Label(content, badge, 72, 40, 1150, 40, 24, muted);
            Label(content, title, 72, 96, 1350, 85, 58, ink, true);
            Label(content, description, 76, 186, 1400, 75, settings.largeText ? 31 : 26, muted);
            var starBox = Box(content, 1310, 36, 220, 55, accent);
            Label(starBox.rectTransform, "声音星星  " + stars, 12, 3, 196, 48, 25, settings.highContrast ? Color.black : ink, true, TextAlignmentOptions.Center);
            menu = Rect("Choices", content, 72, 284, 646, 520);
            board = Rect("Forest illustration", content, 760, 278, 768, 526);
            caption = Label(content, "", 95, 832, 1410, 102, settings.largeText ? 29 : 25, ink);
            Box(content, 72, 819, 1456, 2, settings.highContrast ? Color.white : Hex("CCD8CA"), false);
            footer = Label(content, "方向键 / 十字键 选择    回车 / 下方键 确认    R 重听    H 帮助    Esc 返回", 76, 940, 1450, 38, 23, muted);
        }
        public void ShowMenu(List<MenuEntry> entries, int focus)
        {
            ClearChildren(menu); rows.Clear(); rowLabels.Clear();
            float height = 72;
            for (int i = 0; i < entries.Count; i++)
            {
                int index = i;
                Image row = Box(menu, 0, i * height, 646, height - 9, panel);
                rows.Add(row);
                var label = Label(row.rectTransform, entries[i].label, 28, 0, 590, height - 9, settings.largeText ? 31 : 26, ink, true);
                rowLabels.Add(label);
                var button = row.gameObject.AddComponent<Button>();
                button.targetGraphic = row; button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.onClick.AddListener(() => { if (MenuPointer != null) MenuPointer(index, true); });
            }
            if (entries.Count > 6)
            {
                MenuPageButton("上一页", 0, -1);
                MenuPageButton("下一页", 330, 1);
            }
            Focus(focus);
        }
        private void MenuPageButton(string text, float x, int direction)
        {
            var box = Box(menu, x, 446, 300, 62, accent);
            Label(box.rectTransform, text, 10, 4, 280, 52, 27, settings.highContrast ? Color.black : ink, true, TextAlignmentOptions.Center);
            var button = box.gameObject.AddComponent<Button>(); button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => {
                int pages = (rows.Count + 5) / 6;
                int page = (lastFocus / 6 + direction + pages) % pages;
                if (MenuPointer != null) MenuPointer(page * 6, false);
            });
        }
        public void Focus(int focus)
        {
            lastFocus = focus;
            for (int i = 0; i < rows.Count; i++)
            {
                int first = focus / 6 * 6;
                rows[i].gameObject.SetActive(i >= first && i < first + 6);
                rows[i].rectTransform.anchoredPosition = new Vector2(0, -(i - first) * 72);
                bool selected = i == focus;
                rows[i].color = selected ? accent : panel;
                rowLabels[i].color = selected && settings.highContrast ? Color.black : ink;
                // Text and a visible marker carry focus, never color alone.
                string text = rowLabels[i].text.TrimStart('›', ' ');
                rowLabels[i].text = selected ? "›  " + text : text;
            }
        }
        public void UpdateMenu(List<MenuEntry> entries)
        {
            for (int i = 0; i < entries.Count && i < rowLabels.Count; i++) rowLabels[i].text = entries[i].label;
            Focus(lastFocus);
        }
        public void Caption(string text) { if (caption != null) caption.text = text; }
        public void Forest(ForestSession session, string pet)
        {
            ClearChildren(board); ClearChildren(menu);
            float size = Mathf.Min(485f / session.Level.height, 645f / session.Level.width);
            float left = (768 - session.Level.width * size) / 2;
            for (int y = 0; y < session.Level.height; y++)
                for (int x = 0; x < session.Level.width; x++)
                {
                    var point = new GridPoint(x, y);
                    float top = (session.Level.height - 1 - y) * size;
                    Image tile = Box(board, left + x * size, top, size - 7, size - 7, settings.highContrast ? Hex("283F48") : Hex((x + y) % 2 == 0 ? "DDE9D2" : "E5EEDB"));
                    if (!session.Level.IsWalkable(point)) Tree(tile.rectTransform, (size - 7) / 2, (size - 7) / 2, size * .64f);
                    else if (point == session.Level.treasure) Gem(tile.rectTransform, (size - 7) / 2, (size - 7) / 2, size * .38f);
                    if (point == session.Position)
                    {
                        if (pet == "owl") Owl(tile.rectTransform, (size - 7) / 2, (size - 7) / 2, size * .7f);
                        else Rabbit(tile.rectTransform, (size - 7) / 2, (size - 7) / 2 + size * .1f, size * .7f);
                    }
                }
            Label(menu, "跟着声音，慢慢探索", 0, 10, 640, 60, 36, ink, true);
            Label(menu, "每走一步，都是新的发现。\n按 L 聆听安全路线。\n空格询问当前位置。", 0, 90, 630, 150, settings.largeText ? 32 : 27, muted);
            counter = Label(menu, "位置 " + (session.Position.x + 1) + " 列 · " + (session.Position.y + 1) + " 行\n已经探索 " + session.Moves + " 步", 0, 235, 640, 96, 30, ink);
            CommandButton(menu, "聆听方向  L", 0, 354, 300, GameCommand.Listen);
            CommandButton(menu, "暂停冒险  Esc", 320, 354, 300, GameCommand.Pause);
            DirectionButtons(menu, 170, 435);
        }
        public void Hero(string kind, string pet = "rabbit")
        {
            if (PlayerSaveData.IsRegion(kind)) { RegionalHero(kind); return; }
            ClearChildren(board);
            Box(board, 0, 0, 768, 526, settings.highContrast ? Hex("1C3039") : Hex("DDE9D2"));
            Box(board, 45, 40, 678, 352, settings.highContrast ? Hex("263C43") : Hex("E9F0DF"));
            Circle(board, 625, 68, 68, Hex("F4D781"));
            for (int i = 0; i < 6; i++) Tree(board, 70 + i * 126, 135 + (i % 2) * 52, 100 + (i % 3) * 16);
            for (int i = 0; i < 5; i++) Circle(board, 202 + i * 66, 350 - i * 12, 48, settings.highContrast ? Hex("55716B") : Hex("B8CCAA"));
            if (pet == "owl" || kind == "animal") Owl(board, 395, 286, 164);
            else Rabbit(board, 378, 299, 170);
            Gem(board, 574, 320, 64);
            Label(board, kind == "concert" ? "哆 瑞 咪 发 嗦 啦 西 哆" : kind == "collection" ? "每一颗星星，都是你的成长" : "小兔米米陪你一起探索", 35, 437, 698, 60, 30, ink, true, TextAlignmentOptions.Center);
        }
        public void Story(string text, int chapter, int total)
        {
            ClearChildren(board);
            Box(board, 0, 0, 768, 526, panel);
            Label(board, "声音树的邀请  ·  " + (chapter + 1) + " / " + total, 32, 30, 704, 56, 34, ink, true);
            Label(board, text, 32, 112, 704, 330, settings.largeText ? 36 : 31, ink);
        }
        public void Concert(MusicSession session, int activeNote = -1, bool celebration = false)
        {
            footer.text = "数字 1—8 演奏    L 重听旋律    R 重听语音    H 帮助    Esc / Start 暂停";
            ClearChildren(menu); ClearChildren(board);
            Label(menu, celebration ? "八个琴键，奏响朋友的庆典" : "八个琴键，唤醒音乐村庄", 0, 10, 635, 60, 34, ink, true);
            Label(menu, "1 哆 · 2 瑞 · 3 咪 · 4 发\n5 嗦 · 6 啦 · 7 西 · 8 高音哆\n按数字演奏，不用赶速度。", 0, 95, 630, 150, 31, muted);
            Label(menu, "第 " + (session.Round + 1) + " 段旋律    " + session.NoteIndex + " / " + session.Sequence.Length + " 个音", 0, 264, 630, 60, 31, ink);
            CommandButton(menu, "重听旋律  L", 0, 362, 300, GameCommand.Listen);
            CommandButton(menu, "暂停  Esc", 320, 362, 300, GameCommand.Pause);
            string[] labels = { "哆", "瑞", "咪", "发", "嗦", "啦", "西", "高音哆" };
            for (int i = 0; i < 8; i++)
            {
                int note = i;
                var tile = Box(board, 12 + i * 94, 44, 86, 364, i == activeNote ? accent : panel);
                Color textColor = settings.highContrast && i == activeNote ? Color.black : ink;
                Label(tile.rectTransform, (i + 1).ToString(), 0, 40, 86, 88, 50, textColor, true, TextAlignmentOptions.Center);
                Label(tile.rectTransform, labels[i], 7, 202, 72, 135, i == 7 ? 29 : 40, textColor, true, TextAlignmentOptions.Center);
                var button = tile.gameObject.AddComponent<Button>(); button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.onClick.AddListener(() => { if (NotePointer != null) NotePointer(note); });
            }
            Label(board, "主键盘 1—8 / 数字小键盘 1—8", 20, 448, 728, 62, 29, muted, false, TextAlignmentOptions.Center);
        }
        private void CommandButton(RectTransform parent, string text, float x, float y, float width, GameCommand command)
        {
            var box = Box(parent, x, y, width, 67, accent);
            Label(box.rectTransform, text, 8, 5, width - 16, 57, 27, settings.highContrast ? Color.black : ink, true, TextAlignmentOptions.Center);
            var button = box.gameObject.AddComponent<Button>(); button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => { if (CommandPointer != null) CommandPointer(command); });
        }
        private void DirectionButtons(RectTransform parent, float x, float y)
        {
            string[] labels = { "↑", "↓", "←", "→" };
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                var box = Box(parent, x + i * 75, y, 64, 64, panel);
                Label(box.rectTransform, labels[i], 0, 0, 64, 64, 40, ink, true, TextAlignmentOptions.Center);
                var button = box.gameObject.AddComponent<Button>(); button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.onClick.AddListener(() => { if (DirectionPointer != null) DirectionPointer(index == 0 ? Vector2.up : index == 1 ? Vector2.down : index == 2 ? Vector2.left : Vector2.right); });
            }
        }
        private void Rabbit(RectTransform parent, float x, float y, float size)
        {
            Color cream = Hex("FFFAEA");
            Ellipse(parent, x - size * .18f, y - size * .55f, size * .25f, size * .64f, cream);
            Ellipse(parent, x + size * .16f, y - size * .55f, size * .25f, size * .64f, cream);
            Ellipse(parent, x - size * .18f, y - size * .57f, size * .1f, size * .42f, Hex("EFB8A6"));
            Ellipse(parent, x + size * .16f, y - size * .57f, size * .1f, size * .42f, Hex("EFB8A6"));
            Ellipse(parent, x, y + size * .15f, size * .8f, size * .8f, cream);
            Circle(parent, x, y - size * .13f, size * .82f, cream);
            Circle(parent, x - size * .17f, y - size * .18f, size * .065f, Hex("183D36"));
            Circle(parent, x + size * .17f, y - size * .18f, size * .065f, Hex("183D36"));
            Circle(parent, x, y - size * .03f, size * .075f, Hex("D79083"));
            Box(parent, x - size * .26f, y + size * .22f, size * .52f, size * .15f, Hex("D7A449"));
        }
        private void Owl(RectTransform parent, float x, float y, float size)
        {
            Ellipse(parent, x, y, size * .92f, size, Hex("B48C62"));
            Circle(parent, x - size * .21f, y - size * .12f, size * .43f, Hex("FFF6DD"));
            Circle(parent, x + size * .21f, y - size * .12f, size * .43f, Hex("FFF6DD"));
            Circle(parent, x - size * .21f, y - size * .12f, size * .12f, Hex("183D36"));
            Circle(parent, x + size * .21f, y - size * .12f, size * .12f, Hex("183D36"));
            Gem(parent, x, y + size * .09f, size * .17f);
        }
        private void Tree(RectTransform parent, float x, float y, float size)
        {
            Box(parent, x - size * .07f, y, size * .14f, size * .4f, Hex("A47C54"), false);
            Circle(parent, x, y - size * .1f, size * .76f, settings.highContrast ? Hex("699C7A") : Hex("78A07C"));
            Circle(parent, x - size * .22f, y + size * .04f, size * .6f, settings.highContrast ? Hex("4B8066") : Hex("94B487"));
            Circle(parent, x + size * .19f, y + size * .07f, size * .58f, Hex("537E66"));
        }
        private void Gem(RectTransform parent, float x, float y, float size)
        {
            var gem = Box(parent, x - size / 2, y - size / 2, size, size, Hex("EAB958"));
            gem.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            var shine = Box(parent, x - size * .12f, y - size * .28f, size * .22f, size * .22f, Hex("FFF2BA"));
            shine.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
        }
        private void Circle(RectTransform parent, float x, float y, float size, Color color) { Ellipse(parent, x, y, size, size, color); }
        private void Ellipse(RectTransform parent, float x, float y, float w, float h, Color color)
        { var image = Box(parent, x - w / 2, y - h / 2, w, h, color); image.sprite = circle; image.type = Image.Type.Simple; }
        private Image Box(RectTransform parent, float x, float y, float w, float h, Color color, bool round = true)
        {
            var rect = Rect("Shape", parent, x, y, w, h);
            var image = rect.gameObject.AddComponent<Image>(); image.color = color;
            if (round) { image.sprite = rounded; image.type = Image.Type.Sliced; }
            return image;
        }
        private TextMeshProUGUI Label(RectTransform parent, string text, float x, float y, float w, float h, float size, Color color, bool bold = false, TextAlignmentOptions align = TextAlignmentOptions.TopLeft)
        {
            var rect = Rect("Text", parent, x, y, w, h);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font; label.text = text; label.fontSize = size; label.color = color;
            label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            label.alignment = align; label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Ellipsis; label.raycastTarget = false;
            return label;
        }
        private static RectTransform Rect(string name, RectTransform parent, float x, float y, float w, float h)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1); rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(w, h);
            return rect;
        }
        private static void ClearChildren(RectTransform parent)
        { for (int i = parent.childCount - 1; i >= 0; i--) { parent.GetChild(i).gameObject.SetActive(false); Destroy(parent.GetChild(i).gameObject); } }
        private static Color Hex(string value) { Color color; ColorUtility.TryParseHtmlString("#" + value, out color); return color; }
        private static Sprite Shape(bool isCircle)
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = isCircle ? "Circle" : "Rounded rectangle";
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs(x - 31.5f), dy = Mathf.Abs(y - 31.5f);
                float distance = isCircle ? Mathf.Sqrt(dx * dx + dy * dy) - 30.5f : new Vector2(Mathf.Max(dx - 19.5f, 0), Mathf.Max(dy - 19.5f, 0)).magnitude - 11.5f;
                texture.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(.5f - distance)));
            }
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(14, 14, 14, 14));
        }
        private void OnDestroy()
        {
            if (rounded != null) { Destroy(rounded.texture); Destroy(rounded); }
            if (circle != null) { Destroy(circle.texture); Destroy(circle); }
            if (font != null) { foreach (Texture2D atlas in font.atlasTextures) if (atlas != null) Destroy(atlas); Destroy(font.material); Destroy(font); }
        }
    }
}
