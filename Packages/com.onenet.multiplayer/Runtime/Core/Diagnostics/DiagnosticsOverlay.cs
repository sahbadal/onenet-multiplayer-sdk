using UnityEngine;

namespace OneNet
{
    [AddComponentMenu("")]
    internal sealed class DiagnosticsOverlay : MonoBehaviour
    {
        private const float Width = 300f;
        private const float Margin = 10f;
        private const float Padding = 8f;

        private DiagnosticsService _service;
        private KeyCode _key;
        private GUIStyle _style;

        internal static DiagnosticsOverlay Create(DiagnosticsService service, KeyCode key)
        {
            var go = new GameObject("[OneNet] Diagnostics");
            DontDestroyOnLoad(go);

            var overlay = go.AddComponent<DiagnosticsOverlay>();
            overlay._service = service;
            overlay._key = key;
            return overlay;
        }

        internal void Release()
        {
            if (this != null) Destroy(gameObject);
        }

        // IMGUI key events work with both the old and the new Input System, so no input package is needed.
        private void OnGUI()
        {
            if (_service == null) return;

            var current = Event.current;
            if (current.type == EventType.KeyDown && current.keyCode == _key)
            {
                _service.OverlayVisible = !_service.OverlayVisible;
                current.Use();
            }

            if (!_service.OverlayVisible) return;

            _style ??= new GUIStyle(GUI.skin.label) { fontSize = 12, richText = true, wordWrap = true };

            var content = new GUIContent(_service.BuildReport());
            float height = _style.CalcHeight(content, Width - Padding * 2f) + Padding * 2f;
            var area = new Rect(Screen.width - Width - Margin, Margin, Width, height);

            GUI.Box(area, GUIContent.none);
            GUI.Label(new Rect(area.x + Padding, area.y + Padding, Width - Padding * 2f, height - Padding * 2f), content, _style);
        }
    }
}
