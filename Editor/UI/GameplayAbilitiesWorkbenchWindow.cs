using System;
using System.Collections.Generic;
using GameplayAbilities.Runtime.Abilities;
using GameplayAbilities.Runtime.Attributes;
using GameplayAbilities.Runtime.Components;
using GameplayAbilities.Runtime.Effects;
using GameplayAbilities.Runtime.Engine;
using GameplayAbilities.Runtime.Tags;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameplayAbilities.Editor.UI
{
    /// <summary>
    /// Three-tab UI Toolkit Workbench for GameplayAbilities, split across partial files per tab:
    /// Tag Registry &amp; Query Lab, EditMode Sandbox Simulator, and Live Runtime Debugger.
    /// </summary>
    public sealed partial class GameplayAbilitiesWorkbenchWindow : EditorWindow
    {
        private enum WorkbenchTab
        {
            TagRegistry = 0,
            Sandbox = 1,
            LiveDebugger = 2
        }

        private const string PackageStyleSheetPath = "Packages/com.haruchanz64.gameplay-abilities/Editor/UI/GameplayAbilitiesStyles.uss";

        private WorkbenchTab _activeTab = WorkbenchTab.TagRegistry;
        private VisualElement _contentContainer;
        private Button _tabTagsBtn;
        private Button _tabSandboxBtn;
        private Button _tabLiveBtn;

        // Tab 1: Tag Registry & Query Lab state
        private GameplayTagRegistry _registry;
        private string _newTagPath = "State.Debuff.Stun";
        private string _newTagDescription = "";
        private string _queryInput = "State.Debuff";
        private GameplayTagQueryMatchType _queryMatchType = GameplayTagQueryMatchType.AllTagsMatch;
        private string _mockActiveTagsInput = "State.Debuff.Stun, State.Buff.Shielded";
        private string _tagFeedback = string.Empty;

        // Tab 2: EditMode Sandbox state
        private AttributeSetAsset _sandboxAttributes;
        private GameplayEffectAsset _sandboxEffect;
        private AbilityDefinitionAsset _sandboxAbility;
        private AbilitySystemRunner _sandboxRunner;
        private PredictionKey _lastPredictionKey;
        private ulong _prePredictionHash;
        private string _sandboxStatus = "Initialize or step the sandbox runner.";

        // Tab 3: Live Runtime Debugger state
        private AbilitySystemComponent _inspectedComponent;
        private bool _isPaused;
        private double _lastRefreshTime;

        [MenuItem("Tools/Gameplay Abilities/Ability Workbench")]
        public static void ShowWindow()
        {
            var window = GetWindow<GameplayAbilitiesWorkbenchWindow>("Ability Workbench");
            window.minSize = new Vector2(680f, 460f);
            window.Show();
        }

        public static void OpenWithRegistry(GameplayTagRegistry registry)
        {
            var window = GetWindow<GameplayAbilitiesWorkbenchWindow>("Ability Workbench");
            window._registry = registry;
            window._activeTab = WorkbenchTab.TagRegistry;
            window.RebuildTabContent();
            window.Show();
        }

        public static void OpenLiveDebugger(AbilitySystemComponent component)
        {
            var window = GetWindow<GameplayAbilitiesWorkbenchWindow>("Ability Workbench");
            window._inspectedComponent = component;
            window._activeTab = WorkbenchTab.LiveDebugger;
            window.RebuildTabContent();
            window.Show();
        }

        private void OnEnable()
        {
            EditorApplication.update += OnEditorUpdate;
            EnsureSandboxRunner();
        }

        private void OnDisable()
        {
            EditorApplication.update -= OnEditorUpdate;
        }

        private void OnEditorUpdate()
        {
            if (_activeTab != WorkbenchTab.LiveDebugger || _isPaused || !Application.isPlaying)
            {
                return;
            }

            double now = EditorApplication.timeSinceStartup;
            if (now - _lastRefreshTime >= 0.2)
            {
                _lastRefreshTime = now;
                RebuildTabContent();
            }
        }

        private void CreateGUI()
        {
            rootVisualElement.Clear();
            LoadStyles(rootVisualElement);

            VisualElement root = new();
            root.AddToClassList("ga-root");
            rootVisualElement.Add(root);

            VisualElement header = new();
            header.AddToClassList("ga-header");

            Label title = new("GameplayAbilities Workbench");
            title.AddToClassList("ga-title");
            header.Add(title);

            VisualElement tabBar = new();
            tabBar.AddToClassList("ga-tab-bar");

            _tabTagsBtn = CreateTabButton("Tag Registry & Query", WorkbenchTab.TagRegistry);
            _tabSandboxBtn = CreateTabButton("Sandbox Simulator", WorkbenchTab.Sandbox);
            _tabLiveBtn = CreateTabButton("Live Debugger", WorkbenchTab.LiveDebugger);

            tabBar.Add(_tabTagsBtn);
            tabBar.Add(_tabSandboxBtn);
            tabBar.Add(_tabLiveBtn);
            header.Add(tabBar);
            root.Add(header);

            ScrollView scroll = new();
            scroll.style.flexGrow = 1f;
            _contentContainer = new VisualElement();
            scroll.Add(_contentContainer);
            root.Add(scroll);

            RebuildTabContent();
        }

        private Button CreateTabButton(string label, WorkbenchTab tab)
        {
            Button btn = new(() =>
            {
                _activeTab = tab;
                RebuildTabContent();
            })
            {
                text = label
            };
            btn.AddToClassList("ga-tab-btn");
            return btn;
        }

        private void UpdateTabButtonStyles()
        {
            if (_tabTagsBtn == null)
            {
                return;
            }
            _tabTagsBtn.EnableInClassList("ga-tab-btn--active", _activeTab == WorkbenchTab.TagRegistry);
            _tabSandboxBtn.EnableInClassList("ga-tab-btn--active", _activeTab == WorkbenchTab.Sandbox);
            _tabLiveBtn.EnableInClassList("ga-tab-btn--active", _activeTab == WorkbenchTab.LiveDebugger);
        }

        private void RebuildTabContent()
        {
            if (_contentContainer == null)
            {
                return;
            }

            UpdateTabButtonStyles();
            _contentContainer.Clear();

            switch (_activeTab)
            {
                case WorkbenchTab.TagRegistry:
                    BuildTagRegistryTab(_contentContainer);
                    break;
                case WorkbenchTab.Sandbox:
                    BuildSandboxTab(_contentContainer);
                    break;
                case WorkbenchTab.LiveDebugger:
                    BuildLiveDebuggerTab(_contentContainer);
                    break;
            }
        }

        private void RenderRunnerSnapshot(VisualElement parent, AbilitySystemRunner runner)
        {
            if (runner == null)
            {
                return;
            }

            VisualElement summary = CreateSection($"State Summary — {runner.OwnerName}");
            Label meta = new($"Tick: {runner.SimulationTick}   |   State Hash: {runner.ComputeStateHash():X16}   |   Effects: {runner.ActiveEffects.Count}   |   Abilities: {runner.GrantedAbilities.Count}");
            meta.AddToClassList("ga-mono");
            summary.Add(meta);
            parent.Add(summary);

            VisualElement attrSection = CreateSection("Attributes (Base -> Add -> Mul -> Current)");
            IReadOnlyList<string> ids = runner.Attributes.OrderedIds;
            for (int i = 0; i < ids.Count; i++)
            {
                AttributeModifierBreakdown b = runner.Attributes.CaptureModifierBreakdown(ids[i]);
                VisualElement row = new();
                row.AddToClassList("ga-row");

                Label nameLabel = new(b.AttributeId) { style = { width = 120f } };
                row.Add(nameLabel);

                float maxRef = Mathf.Max(1f, b.BaseValue, b.CurrentValue, 100f);
                AttributeDefinition def = runner.Attributes.GetDefinition(b.AttributeId);
                if (def != null && !string.IsNullOrWhiteSpace(def.MaxValueAttributeId))
                {
                    maxRef = Mathf.Max(1f, runner.Attributes.GetCurrentValue(def.MaxValueAttributeId, maxRef));
                }
                else if (def != null && def.ClampMax)
                {
                    maxRef = Mathf.Max(1f, def.MaxValue);
                }

                VisualElement barBg = new();
                barBg.AddToClassList("ga-bar-bg");
                VisualElement barFill = new();
                barFill.AddToClassList("ga-bar-fill");
                barFill.style.width = Length.Percent(Mathf.Clamp01(b.CurrentValue / maxRef) * 100f);
                barBg.Add(barFill);
                row.Add(barBg);

                string mathText = b.HasOverride
                    ? $"Base {b.BaseValue:0.#} -> OVR {b.OverrideValue:0.#} = {b.CurrentValue:0.#}"
                    : $"Base {b.BaseValue:0.#} (+{b.AdditiveSum:0.#}) x{b.MultiplicativeProduct:0.##} = {b.CurrentValue:0.#}";
                Label valLabel = new(mathText);
                valLabel.AddToClassList("ga-mono");
                valLabel.style.width = 230f;
                row.Add(valLabel);

                attrSection.Add(row);
            }
            parent.Add(attrSection);

            VisualElement tagSection = CreateSection("Active Tags");
            VisualElement pills = new();
            pills.AddToClassList("ga-pill-container");
            List<ActiveTagDebugEntry> activeTags = runner.Tags.CaptureDebugEntries();
            if (activeTags.Count == 0)
            {
                pills.Add(new Label("(none)"));
            }
            else
            {
                for (int i = 0; i < activeTags.Count; i++)
                {
                    Label pill = new($"{activeTags[i].Tag.Path} ({activeTags[i].ExactCount})");
                    pill.AddToClassList("ga-pill");
                    pills.Add(pill);
                }
            }
            tagSection.Add(pills);
            parent.Add(tagSection);

            VisualElement effSection = CreateSection($"Active Effects ({runner.ActiveEffects.Count})");
            for (int i = 0; i < runner.ActiveEffects.Count; i++)
            {
                ActiveGameplayEffect eff = runner.ActiveEffects[i];
                string dur = eff.Definition.DurationPolicy == EffectDurationPolicy.Infinite
                    ? "Infinite"
                    : $"{eff.RemainingSeconds:0.00}s";
                string status = eff.IsInhibited ? " [INHIBITED]" : string.Empty;
                Label row = new($"• {eff.Definition.ResolvedDisplayName}  x{eff.StackCount}  ({dur})  [{eff.PredictionKey}]{status}");
                row.AddToClassList("ga-mono");
                effSection.Add(row);
            }
            parent.Add(effSection);

            VisualElement logSection = CreateSection($"Recent Events ({runner.EventHistory.Count})");
            int start = Math.Max(0, runner.EventHistory.Count - 20);
            for (int i = runner.EventHistory.Count - 1; i >= start; i--)
            {
                AbilitySystemEventRecord ev = runner.EventHistory[i];
                Label row = new($"[T{ev.SimulationTick}] {ev.EventType}: {ev.Summary} ({ev.PredictionKey})");
                row.AddToClassList("ga-mono");
                logSection.Add(row);
            }
            parent.Add(logSection);
        }

        private static VisualElement CreateSection(string title)
        {
            VisualElement section = new();
            section.AddToClassList("ga-section");
            Label header = new(title);
            header.AddToClassList("ga-section-title");
            section.Add(header);
            return section;
        }

        private static void LoadStyles(VisualElement root)
        {
            StyleSheet sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(PackageStyleSheetPath);
            if (sheet == null)
            {
                string[] guids = AssetDatabase.FindAssets("GameplayAbilitiesStyles t:StyleSheet");
                if (guids.Length > 0)
                {
                    sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(AssetDatabase.GUIDToAssetPath(guids[0]));
                }
            }

            if (sheet != null)
            {
                root.styleSheets.Add(sheet);
            }
        }
    }
}
