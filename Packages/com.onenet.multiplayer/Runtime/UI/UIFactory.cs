using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace OneNet.UI
{
    internal sealed class UIFactory
    {
        private const float ReferenceWidth = 1920f;
        private const float ReferenceHeight = 1080f;

        private readonly OneNetUITheme _theme;
        private readonly Font _font;

        public UIFactory(OneNetUITheme theme)
        {
            _theme = theme;
            _font = theme.ResolveFont();
        }

        public OneNetUITheme Theme => _theme;

        public Canvas AddCanvas(Transform parent)
        {
            var rt = Create("Canvas", parent);
            var canvas = rt.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = _theme.SortingOrder;
            canvas.pixelPerfect = true;

            var scaler = rt.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
            scaler.matchWidthOrHeight = 0.5f;

            rt.gameObject.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public RectTransform AddPanel(Transform parent, string name, float width, Vector2 anchor, Vector2 offset,
            Color? color = null)
        {
            var rt = Create(name, parent);
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.sizeDelta = new Vector2(width, 0f);
            rt.anchoredPosition = offset;

            rt.gameObject.AddComponent<Image>().color = color ?? _theme.Panel;

            var layout = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(24, 24, 24, 24);
            layout.spacing = 12f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            rt.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return rt;
        }

        public RectTransform AddGroup(Transform parent, float spacing = 6f)
        {
            var rt = Create("Group", parent);
            var layout = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return rt;
        }

        public RectTransform AddRow(Transform parent)
        {
            var rt = Create("Row", parent);
            var layout = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 10f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;
            SetHeight(rt.gameObject, _theme.ControlHeight);
            return rt;
        }

        public Text AddTitle(Transform parent, string text) =>
            AddLabel(parent, text, _theme.TitleSize, _theme.Text, FontStyle.Bold, TextAnchor.MiddleCenter);

        public Text AddLabel(Transform parent, string text, Color? color = null, TextAnchor alignment = TextAnchor.MiddleLeft) =>
            AddLabel(parent, text, _theme.FontSize, color ?? _theme.Text, FontStyle.Normal, alignment);

        public Text AddLabel(Transform parent, string text, int fontSize, Color color, FontStyle style, TextAnchor alignment)
        {
            var rt = Create("Label", parent);
            var label = rt.gameObject.AddComponent<Text>();
            label.font = _font;
            label.fontSize = fontSize;
            label.fontStyle = style;
            label.color = color;
            label.alignment = alignment;
            label.supportRichText = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            label.alignByGeometry = true;
            label.text = text;
            return label;
        }

        public Button AddButton(Transform parent, string text, UnityAction onClick, bool primary = false)
        {
            var rt = Create("Button", parent);
            var image = rt.gameObject.AddComponent<Image>();
            image.color = Color.white;

            var button = rt.gameObject.AddComponent<Button>();
            var baseColor = primary ? _theme.Accent : _theme.Control;
            var colors = button.colors;
            colors.normalColor = baseColor;
            colors.highlightedColor = Color.Lerp(baseColor, Color.white, 0.12f);
            colors.pressedColor = Color.Lerp(baseColor, Color.black, 0.2f);
            colors.selectedColor = baseColor;
            colors.disabledColor = new Color(baseColor.r, baseColor.g, baseColor.b, 0.35f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            button.targetGraphic = image;
            if (onClick != null) button.onClick.AddListener(onClick);

            var label = AddLabel(rt, text, _theme.FontSize, _theme.Text, FontStyle.Bold, TextAnchor.MiddleCenter);
            Stretch(label.rectTransform, 12f, 12f, 4f, 4f);

            SetHeight(rt.gameObject, _theme.ControlHeight);
            return button;
        }

        public InputField AddInput(Transform parent, string placeholder, int characterLimit)
        {
            var rt = Create("Input", parent);
            var image = rt.gameObject.AddComponent<Image>();
            image.color = _theme.Field;

            var input = rt.gameObject.AddComponent<InputField>();

            var text = AddLabel(rt, string.Empty, _theme.FontSize, _theme.Text, FontStyle.Normal, TextAnchor.MiddleLeft);
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            Stretch(text.rectTransform, 16f, 16f, 6f, 6f);

            var hint = AddLabel(rt, placeholder, _theme.FontSize, _theme.MutedText, FontStyle.Italic, TextAnchor.MiddleLeft);
            Stretch(hint.rectTransform, 16f, 16f, 6f, 6f);

            input.textComponent = text;
            input.placeholder = hint;
            input.targetGraphic = image;
            input.characterLimit = characterLimit;
            input.lineType = InputField.LineType.SingleLine;

            SetHeight(rt.gameObject, _theme.ControlHeight);
            return input;
        }

        public RectTransform AddList(Transform parent, float height, out ScrollRect scroll)
        {
            var rt = Create("List", parent);
            rt.gameObject.AddComponent<Image>().color = _theme.Field;

            scroll = rt.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;

            var element = LayoutOf(rt.gameObject);
            element.minHeight = height;
            element.preferredHeight = height;

            var viewport = Create("Viewport", rt);
            Stretch(viewport, 10f, 10f, 10f, 10f);
            viewport.gameObject.AddComponent<RectMask2D>();

            var content = Create("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;

            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 6f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewport;
            scroll.content = content;
            return content;
        }

        public static void Flexible(Component component, float weight = 1f) =>
            LayoutOf(component.gameObject).flexibleWidth = weight;

        public static void FixedWidth(Component component, float width)
        {
            var element = LayoutOf(component.gameObject);
            element.minWidth = width;
            element.preferredWidth = width;
        }

        public static void Clear(Transform container)
        {
            for (int i = container.childCount - 1; i >= 0; i--)
            {
                var child = container.GetChild(i).gameObject;
                child.SetActive(false);
                Object.Destroy(child);
            }
        }

        private static RectTransform Create(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static void Stretch(RectTransform rt, float left, float right, float top, float bottom)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        private static void SetHeight(GameObject go, float height)
        {
            var element = LayoutOf(go);
            element.minHeight = height;
            element.preferredHeight = height;
        }

        private static LayoutElement LayoutOf(GameObject go)
        {
            var element = go.GetComponent<LayoutElement>();
            return element != null ? element : go.AddComponent<LayoutElement>();
        }
    }
}
