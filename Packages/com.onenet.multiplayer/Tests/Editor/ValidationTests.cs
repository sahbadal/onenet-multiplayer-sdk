using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using OneNet.Editor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OneNet.Tests
{
    public class ValidationTests
    {
        private sealed class FixedRule : IValidationRule
        {
            private readonly ValidationIssue[] _issues;

            public FixedRule(params ValidationIssue[] issues)
            {
                _issues = issues;
            }

            public IEnumerable<ValidationIssue> Check(ValidationContext context) => _issues;
        }

        private sealed class ThrowingRule : IValidationRule
        {
            public ThrowingRule(bool unused)
            {
            }

            public IEnumerable<ValidationIssue> Check(ValidationContext context) =>
                throw new InvalidOperationException("boom");
        }

        private OneNetSettings _settings;
        private readonly List<GameObject> _objects = new List<GameObject>();

        [SetUp]
        public void SetUp() => _settings = ScriptableObject.CreateInstance<OneNetSettings>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _objects) Object.DestroyImmediate(go);
            _objects.Clear();
            Object.DestroyImmediate(_settings);
        }

        private GameObject SceneObject(string name)
        {
            var go = new GameObject(name);
            _objects.Add(go);
            return go;
        }

        private List<ValidationIssue> Run(IValidationRule rule) =>
            ValidationRunner.Run(_settings, new[] { rule });

        private static ValidationIssue Find(IEnumerable<ValidationIssue> issues, string code) =>
            issues.FirstOrDefault(issue => issue.Code == code);

        [Test]
        public void BackendRule_UnknownBackend_ErrorWithSafeFix()
        {
            _settings.general.backendId = "does-not-exist";

            var issue = Find(Run(new BackendRule()), "ON-SETUP-101");

            Assert.IsNotNull(issue);
            Assert.AreEqual(ValidationSeverity.Error, issue.Severity);
            Assert.IsTrue(issue.IsSafeFix);

            issue.Fix();
            Assert.AreEqual(GeneralOptions.AutoBackend, _settings.General.BackendId);
        }

        [Test]
        public void PlayerPrefabRule_Missing_IsWarning()
        {
            var issue = Find(Run(new PlayerPrefabRule()), "ON-SETUP-201");
            Assert.AreEqual(ValidationSeverity.Warning, issue.Severity);
        }

        [Test]
        public void PlayerPrefabRule_SceneObject_IsError()
        {
            _settings.player.playerPrefab = SceneObject("NotAPrefab");

            var issue = Find(Run(new PlayerPrefabRule()), "ON-SETUP-202");

            Assert.AreEqual(ValidationSeverity.Error, issue.Severity);
        }

        [Test]
        public void NetworkPrefabsRule_EmptySlots_SafeFixRemovesThem()
        {
            _settings.objects.prefabs.Add(null);
            _settings.objects.prefabs.Add(null);

            var issue = Find(Run(new NetworkPrefabsRule()), "ON-SETUP-301");
            Assert.IsTrue(issue.IsSafeFix);

            issue.Fix();
            Assert.AreEqual(0, _settings.objects.prefabs.Count);
        }

        [Test]
        public void NetworkPrefabsRule_SceneObject_IsError()
        {
            _settings.objects.prefabs.Add(SceneObject("Box"));
            Assert.IsNotNull(Find(Run(new NetworkPrefabsRule()), "ON-SETUP-302"));
        }

        [Test]
        public void NetworkPrefabsRule_DuplicateNames_IsError()
        {
            _settings.objects.prefabs.Add(SceneObject("Box"));
            _settings.objects.prefabs.Add(SceneObject("Box"));

            Assert.IsNotNull(Find(Run(new NetworkPrefabsRule()), "ON-SETUP-304"));
        }

        [Test]
        public void SyncRule_ShortDelay_SafeFixSetsMinimum()
        {
            _settings.sync.sendRate = 10;
            _settings.sync.interpolationDelay = 0.1f;

            var issue = Find(Run(new SyncRule()), "ON-SETUP-401");
            Assert.IsTrue(issue.IsSafeFix);

            issue.Fix();
            Assert.AreEqual(0.2f, _settings.Sync.InterpolationDelay, 0.0001f);
        }

        [Test]
        public void SyncRule_DefaultSettings_NoIssue()
        {
            Assert.IsEmpty(Run(new SyncRule()));
        }

        [Test]
        public void Runner_SortsBySeverity_AndReportsBrokenRules()
        {
            var rules = new IValidationRule[]
            {
                new FixedRule(new ValidationIssue("A", ValidationSeverity.Info, "tip")),
                new ThrowingRule(false),
                new FixedRule(new ValidationIssue("B", ValidationSeverity.Warning, "warn"))
            };

            var issues = ValidationRunner.Run(_settings, rules);

            CollectionAssert.AreEqual(new[] { "ON-SETUP-000", "B", "A" }, issues.Select(issue => issue.Code).ToArray());
        }

        [Test]
        public void FixAllSafe_AppliesOnlySafeFixes()
        {
            int safeRuns = 0, unsafeRuns = 0;
            var issues = new[]
            {
                new ValidationIssue("S", ValidationSeverity.Info, "safe", fix: () => safeRuns++, isSafeFix: true),
                new ValidationIssue("U", ValidationSeverity.Error, "unsafe", fix: () => unsafeRuns++)
            };

            int applied = ValidationRunner.FixAllSafe(issues);

            Assert.AreEqual(1, applied);
            Assert.AreEqual(1, safeRuns);
            Assert.AreEqual(0, unsafeRuns);
        }

        [Test]
        public void DiscoverRules_FindsCoreRules_AndSkipsRulesWithArguments()
        {
            var types = ValidationRunner.DiscoverRules().Select(rule => rule.GetType()).ToList();

            CollectionAssert.Contains(types, typeof(BackendRule));
            CollectionAssert.Contains(types, typeof(PlayerPrefabRule));
            CollectionAssert.DoesNotContain(types, typeof(FixedRule));
            CollectionAssert.DoesNotContain(types, typeof(ThrowingRule));
        }
    }
}
