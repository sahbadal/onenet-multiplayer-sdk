using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace OneNet.Editor
{
    internal sealed class OneNetSetupWindow : EditorWindow
    {
        private enum Tab
        {
            Home,
            Backend,
            Validation,
            Settings
        }

        private static readonly Color Good = new Color(0.30f, 0.75f, 0.40f);
        private static readonly Color Caution = new Color(0.95f, 0.75f, 0.20f);
        private static readonly Color Bad = new Color(0.90f, 0.30f, 0.30f);
        private static readonly Color Neutral = new Color(0.35f, 0.60f, 0.95f);
        private static readonly Color ActiveTab = new Color(0.24f, 0.48f, 0.90f, 0.6f);

        private readonly Dictionary<Tab, Button> _tabButtons = new Dictionary<Tab, Button>();
        private List<ValidationIssue> _issues = new List<ValidationIssue>();
        private VisualElement _body;
        private Tab _tab;

        [MenuItem("Tools/OneNet/Setup", priority = 0)]
        public static void Open() => ShowTab(Tab.Home);

        [MenuItem("Tools/OneNet/Validate Project", priority = 1)]
        private static void OpenValidation() => ShowTab(Tab.Validation);

        private static void ShowTab(Tab tab)
        {
            var window = GetWindow<OneNetSetupWindow>("OneNet Setup");
            window.minSize = new Vector2(460f, 420f);
            window.Select(tab);
        }

        private void CreateGUI()
        {
            var root = rootVisualElement;
            root.style.paddingLeft = 12;
            root.style.paddingRight = 12;
            root.style.paddingTop = 10;
            root.style.paddingBottom = 10;

            var title = new Label(OneNetInfo.DisplayName);
            title.style.fontSize = 18;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            root.Add(title);

            var version = new Label($"Version {OneNetInfo.Version}");
            version.style.opacity = 0.7f;
            version.style.marginBottom = 8;
            root.Add(version);

            var tabs = new VisualElement();
            tabs.style.flexDirection = FlexDirection.Row;
            tabs.style.marginBottom = 8;
            foreach (Tab tab in Enum.GetValues(typeof(Tab)))
            {
                var target = tab;
                var button = new Button(() => Select(target)) { text = target.ToString() };
                button.style.flexGrow = 1;
                _tabButtons[target] = button;
                tabs.Add(button);
            }
            root.Add(tabs);

            var scroll = new ScrollView();
            scroll.style.flexGrow = 1;
            _body = new VisualElement();
            scroll.Add(_body);
            root.Add(scroll);

            Refresh();
        }

        private void OnFocus()
        {
            // The settings tab holds live editors, so it is not rebuilt just because the window got focus.
            if (_body != null && _tab != Tab.Settings) Refresh();
        }

        private void Select(Tab tab)
        {
            _tab = tab;
            if (_body != null) Refresh();
        }

        private void Refresh()
        {
            var settings = OneNetSettingsAsset.GetOrCreate();
            _issues = ValidationRunner.Run(settings);

            int problems = _issues.Count(issue => issue.Severity != ValidationSeverity.Info);
            foreach (var pair in _tabButtons)
            {
                pair.Value.style.backgroundColor = pair.Key == _tab ? new StyleColor(ActiveTab) : new StyleColor(StyleKeyword.Null);
                pair.Value.text = pair.Key == Tab.Validation && problems > 0 ? $"Validation ({problems})" : pair.Key.ToString();
            }

            _body.Clear();
            switch (_tab)
            {
                case Tab.Home: BuildHome(settings); break;
                case Tab.Backend: BuildBackend(settings); break;
                case Tab.Validation: BuildValidation(); break;
                case Tab.Settings: _body.Add(new InspectorElement(settings)); break;
            }
        }

        private void BuildHome(OneNetSettings settings)
        {
            var resolved = BackendRegistry.Resolve(settings.General.BackendId);
            if (resolved.IsSuccess)
            {
                bool offline = resolved.Value.Priority <= 0;
                AddCard("Backend", resolved.Value.DisplayName,
                    offline ? "Offline only. Install Photon Fusion 2 to play online." : $"Setting: {settings.General.BackendId}",
                    offline ? Caution : Good);
            }
            else
            {
                AddCard("Backend", "None", $"{resolved.Error.Message} {resolved.Error.Detail}", Bad);
            }

            var prefab = settings.Player.PlayerPrefab;
            AddCard("Player Prefab", prefab != null ? prefab.name : "Not set",
                prefab != null ? "Spawned for every player in the session." : "Players will not get an avatar.",
                prefab != null ? Good : Caution);

            AddCard("Network Prefabs", settings.Objects.Prefabs.Count(p => p != null).ToString(),
                "Prefabs that can be spawned with Multiplayer.Objects.Spawn.", Neutral);

            int errors = _issues.Count(issue => issue.Severity == ValidationSeverity.Error);
            int warnings = _issues.Count(issue => issue.Severity == ValidationSeverity.Warning);
            int tips = _issues.Count(issue => issue.Severity == ValidationSeverity.Info);
            string summary = errors > 0 ? $"{errors} error(s)" : warnings > 0 ? $"{warnings} warning(s)" : "All good";
            AddCard("Validation", summary, $"{errors} errors, {warnings} warnings, {tips} tips",
                errors > 0 ? Bad : warnings > 0 ? Caution : Good);

            var actions = Row();
            actions.Add(new Button(Refresh) { text = "Validate" });
            actions.Add(FixAllButton());
            actions.Add(new Button(() => SettingsService.OpenProjectSettings(OneNetSettingsProvider.SettingsPath))
            {
                text = "Open Project Settings"
            });
            _body.Add(actions);
        }

        private void BuildBackend(OneNetSettings settings)
        {
            string selected = settings.General.BackendId;
            bool isAuto = string.Equals(selected, GeneralOptions.AutoBackend, StringComparison.OrdinalIgnoreCase);

            _body.Add(new Label($"Selected: {selected}") { style = { marginBottom = 6 } });

            var actions = Row();
            var useAuto = new Button(() =>
            {
                SettingsEditing.SetBackend(settings, GeneralOptions.AutoBackend);
                Refresh();
            }) { text = "Use Auto" };
            useAuto.SetEnabled(!isAuto);
            actions.Add(useAuto);
            actions.Add(new Button(() =>
            {
                BackendDefineDetector.Refresh();
                BackendRegistry.Rediscover();
                Refresh();
            }) { text = "Refresh Detection" });
            _body.Add(actions);

            foreach (var factory in BackendRegistry.All.OrderByDescending(factory => factory.Priority))
            {
                bool isSelected = string.Equals(selected, factory.Id, StringComparison.OrdinalIgnoreCase);
                var card = AddCard(factory.DisplayName,
                    factory.IsAvailable ? "Available" : "Not configured",
                    $"id: {factory.Id}   priority: {factory.Priority}\n{factory.Capabilities}",
                    factory.IsAvailable ? Good : Caution);

                var id = factory.Id;
                var use = new Button(() =>
                {
                    SettingsEditing.SetBackend(settings, id);
                    Refresh();
                }) { text = isSelected ? "Selected" : "Use" };
                use.SetEnabled(!isSelected);
                use.style.alignSelf = Align.FlexStart;
                use.style.marginTop = 4;
                card.Add(use);
            }
        }

        private void BuildValidation()
        {
            var actions = Row();
            actions.Add(new Button(Refresh) { text = "Validate" });
            actions.Add(FixAllButton());
            _body.Add(actions);

            if (_issues.Count == 0)
            {
                _body.Add(new HelpBox("No issues found. OneNet is ready.", HelpBoxMessageType.Info));
                return;
            }

            foreach (var issue in _issues)
            {
                var row = Row();
                row.style.alignItems = Align.Center;

                var box = new HelpBox($"{issue.Code}  {issue.Message}", ToMessageType(issue.Severity));
                box.style.flexGrow = 1;
                box.style.flexShrink = 1;
                row.Add(box);

                if (issue.Context != null)
                {
                    var context = issue.Context;
                    row.Add(new Button(() =>
                    {
                        Selection.activeObject = context;
                        EditorGUIUtility.PingObject(context);
                    }) { text = "Select" });
                }

                if (issue.HasFix)
                {
                    var target = issue;
                    row.Add(new Button(() => ApplyFix(target)) { text = issue.FixLabel ?? "Fix" });
                }

                _body.Add(row);
            }
        }

        private Button FixAllButton()
        {
            int safe = _issues.Count(issue => issue.HasFix && issue.IsSafeFix);
            var button = new Button(() =>
            {
                int applied = ValidationRunner.FixAllSafe(_issues);
                OneNetLog.Info("Setup", $"Applied {applied} fix(es).");
                Refresh();
            }) { text = $"Fix All Safe Issues ({safe})" };
            button.SetEnabled(safe > 0);
            return button;
        }

        private void ApplyFix(ValidationIssue issue)
        {
            if (!issue.IsSafeFix &&
                !EditorUtility.DisplayDialog("OneNet Setup", $"{issue.FixLabel}?\n\n{issue.Message}", "Apply", "Cancel"))
            {
                return;
            }

            try
            {
                issue.Fix();
            }
            catch (Exception e)
            {
                OneNetLog.Error("Setup", $"Fix for {issue.Code} failed: {e}");
            }

            Refresh();
        }

        private VisualElement AddCard(string title, string value, string detail, Color accent)
        {
            var card = new VisualElement();
            card.style.borderLeftWidth = 4;
            card.style.borderLeftColor = accent;
            card.style.backgroundColor = new Color(0f, 0f, 0f, 0.12f);
            card.style.borderTopRightRadius = 4;
            card.style.borderBottomRightRadius = 4;
            card.style.paddingLeft = 10;
            card.style.paddingRight = 10;
            card.style.paddingTop = 6;
            card.style.paddingBottom = 6;
            card.style.marginBottom = 6;

            var titleLabel = new Label(title);
            titleLabel.style.fontSize = 11;
            titleLabel.style.opacity = 0.7f;
            card.Add(titleLabel);

            var valueLabel = new Label(value);
            valueLabel.style.fontSize = 14;
            valueLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            card.Add(valueLabel);

            if (!string.IsNullOrEmpty(detail))
            {
                var detailLabel = new Label(detail);
                detailLabel.style.whiteSpace = WhiteSpace.Normal;
                detailLabel.style.opacity = 0.85f;
                card.Add(detailLabel);
            }

            _body.Add(card);
            return card;
        }

        private static VisualElement Row()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            row.style.marginBottom = 6;
            return row;
        }

        private static HelpBoxMessageType ToMessageType(ValidationSeverity severity)
        {
            switch (severity)
            {
                case ValidationSeverity.Error: return HelpBoxMessageType.Error;
                case ValidationSeverity.Warning: return HelpBoxMessageType.Warning;
                default: return HelpBoxMessageType.Info;
            }
        }
    }
}
