using UnityEngine;

namespace OneNet.UI
{
    [CreateAssetMenu(menuName = "OneNet/UI Theme", fileName = "OneNetUITheme")]
    public sealed class OneNetUITheme : ScriptableObject
    {
        [Header("Colors")]
        [SerializeField] private Color panel = new Color(0.09f, 0.10f, 0.13f, 0.96f);
        [SerializeField] private Color control = new Color(0.20f, 0.22f, 0.28f, 1f);
        [SerializeField] private Color accent = new Color(0.25f, 0.50f, 0.95f, 1f);
        [SerializeField] private Color field = new Color(0.05f, 0.06f, 0.08f, 1f);
        [SerializeField] private Color text = new Color(0.94f, 0.95f, 0.97f, 1f);
        [SerializeField] private Color mutedText = new Color(0.62f, 0.65f, 0.72f, 1f);
        [SerializeField] private Color danger = new Color(0.80f, 0.25f, 0.25f, 0.96f);
        [SerializeField] private Color success = new Color(0.20f, 0.60f, 0.35f, 0.96f);

        [Header("Text")]
        [Tooltip("Leave empty to use Unity's built-in font.")]
        [SerializeField] private Font font;
        [SerializeField] [Range(12, 48)] private int fontSize = 22;
        [SerializeField] [Range(16, 72)] private int titleSize = 34;

        [Header("Layout")]
        [SerializeField] [Range(32f, 96f)] private float controlHeight = 56f;
        [SerializeField] private int sortingOrder = 100;

        public Color Panel => panel;
        public Color Control => control;
        public Color Accent => accent;
        public Color Field => field;
        public Color Text => text;
        public Color MutedText => mutedText;
        public Color Danger => danger;
        public Color Success => success;
        public int FontSize => fontSize;
        public int TitleSize => titleSize;
        public float ControlHeight => controlHeight;
        public int SortingOrder => sortingOrder;

        internal Font ResolveFont()
        {
            if (font != null) return font;

            // LegacyRuntime.ttf ships with Unity 2022.2+; Arial.ttf is the older name.
            var builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return builtin != null ? builtin : Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        internal static OneNetUITheme CreateDefault()
        {
            var theme = CreateInstance<OneNetUITheme>();
            theme.hideFlags = HideFlags.DontSave;
            return theme;
        }
    }
}
