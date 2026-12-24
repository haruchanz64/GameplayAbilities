using System.Collections.Generic;
using GameplayAbilities.Editor.Export;
using GameplayAbilities.Runtime.Components;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameplayAbilities.Editor.UI
{
    public sealed partial class GameplayAbilitiesWorkbenchWindow
    {
        private void BuildLiveDebuggerTab(VisualElement parent)
        {
            VisualElement toolbar = CreateSection("Play Mode Target");

            if (!Application.isPlaying)
            {
                toolbar.Add(new Label("Enter Play Mode to inspect live AbilitySystemComponent instances."));
                parent.Add(toolbar);
                return;
            }

            List<AbilitySystemComponent> candidates = new(AbilitySystemComponent.ActiveComponents);
            if (candidates.Count == 0)
            {
                candidates.AddRange(UnityEngine.Object.FindObjectsByType<AbilitySystemComponent>());
            }

            if (candidates.Count == 0)
            {
                toolbar.Add(new Label("No active AbilitySystemComponent found in the scene."));
                parent.Add(toolbar);
                return;
            }

            if (_inspectedComponent == null || !candidates.Contains(_inspectedComponent))
            {
                _inspectedComponent = candidates[0];
            }

            PopupField<AbilitySystemComponent> picker = new(
                "Component",
                candidates,
                _inspectedComponent,
                c => c != null ? c.gameObject.name : "(null)",
                c => c != null ? c.gameObject.name : "(null)");
            picker.RegisterValueChangedCallback(e =>
            {
                _inspectedComponent = e.newValue;
                RebuildTabContent();
            });
            toolbar.Add(picker);

            VisualElement ctrlRow = new();
            ctrlRow.AddToClassList("ga-row");

            ctrlRow.Add(new Button(() =>
            {
                _isPaused = !_isPaused;
                RebuildTabContent();
            })
            { text = _isPaused ? "Resume Refresh" : "Pause Refresh" });

            ctrlRow.Add(new Button(RebuildTabContent) { text = "Refresh Now" });

            ctrlRow.Add(new Button(() =>
            {
                string path = EditorUtility.SaveFilePanel("Export Trace JSON", Application.dataPath, $"{_inspectedComponent.gameObject.name}_trace", "json");
                if (!string.IsNullOrEmpty(path))
                {
                    AbilityTraceExporter.WriteJson(_inspectedComponent.Runner, path);
                }
            })
            { text = "Export JSON" });

            ctrlRow.Add(new Button(() =>
            {
                string path = EditorUtility.SaveFilePanel("Export Trace CSV", Application.dataPath, $"{_inspectedComponent.gameObject.name}_trace", "csv");
                if (!string.IsNullOrEmpty(path))
                {
                    AbilityTraceExporter.WriteCsv(_inspectedComponent.Runner, path);
                }
            })
            { text = "Export CSV" });

            toolbar.Add(ctrlRow);
            parent.Add(toolbar);

            RenderRunnerSnapshot(parent, _inspectedComponent.Runner);
        }
    }
}
