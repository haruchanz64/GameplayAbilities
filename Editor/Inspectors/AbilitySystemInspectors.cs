using System;
using System.IO;
using System.Linq;
using GameplayAbilities.Editor.Export;
using GameplayAbilities.Editor.UI;
using GameplayAbilities.Runtime.Abilities;
using GameplayAbilities.Runtime.Attributes;
using GameplayAbilities.Runtime.Components;
using GameplayAbilities.Runtime.Effects;
using GameplayAbilities.Runtime.Tags;
using UnityEditor;
using UnityEngine;

namespace GameplayAbilities.Editor.Inspectors
{
    [CustomEditor(typeof(GameplayTagRegistry))]
    public sealed class GameplayTagRegistryInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            GameplayTagRegistry registry = (GameplayTagRegistry)target;

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Open in Ability Workbench", GUILayout.Height(28f)))
            {
                GameplayAbilitiesWorkbenchWindow.OpenWithRegistry(registry);
            }
            if (GUILayout.Button("Generate C# Constants", GUILayout.Height(28f)))
            {
                string savePath = EditorUtility.SaveFilePanel("Export GameplayTag Constants", Application.dataPath, "GameplayTags.g", "cs");
                if (!string.IsNullOrEmpty(savePath))
                {
                    GameplayTagCodeGenerator.WriteToFile(registry, savePath);
                    AssetDatabase.Refresh();
                }
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(6f);
            DrawDefaultInspector();
        }
    }

    [CustomEditor(typeof(AbilityDefinitionAsset))]
    public sealed class AbilityDefinitionAssetInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            AbilityDefinitionAsset asset = (AbilityDefinitionAsset)target;

            DrawDefaultInspector();

            EditorGUILayout.Space(8f);
            if (GUILayout.Button("+ Add Behavior (TypeCache)", GUILayout.Height(26f)))
            {
                GenericMenu menu = new();
                var behaviorTypes = TypeCache.GetTypesDerivedFrom<AbilityBehaviorBase>()
                    .Where(t => !t.IsAbstract && !t.IsGenericType && t.GetConstructor(Type.EmptyTypes) != null)
                    .OrderBy(t => t.Name);

                foreach (Type type in behaviorTypes)
                {
                    Type captured = type;
                    menu.AddItem(new GUIContent(captured.Name), false, () =>
                    {
                        Undo.RecordObject(asset, $"Add {captured.Name}");
                        asset.Behaviors.Add((AbilityBehaviorBase)Activator.CreateInstance(captured));
                        EditorUtility.SetDirty(asset);
                    });
                }

                menu.ShowAsContext();
            }
        }
    }

    [CustomEditor(typeof(GameplayEffectAsset))]
    public sealed class GameplayEffectAssetInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            GameplayEffectAsset asset = (GameplayEffectAsset)target;

            DrawDefaultInspector();

            EditorGUILayout.Space(8f);
            if (GUILayout.Button("+ Add Modifier with Calculator", GUILayout.Height(26f)))
            {
                GenericMenu menu = new();
                var calcTypes = TypeCache.GetTypesDerivedFrom<ModifierMagnitudeCalculatorBase>()
                    .Where(t => !t.IsAbstract && !t.IsGenericType && t.GetConstructor(Type.EmptyTypes) != null)
                    .OrderBy(t => t.Name);

                foreach (Type type in calcTypes)
                {
                    Type captured = type;
                    menu.AddItem(new GUIContent(captured.Name), false, () =>
                    {
                        Undo.RecordObject(asset, $"Add Modifier ({captured.Name})");
                        var calc = (ModifierMagnitudeCalculatorBase)Activator.CreateInstance(captured);
                        asset.Modifiers.Add(new AttributeModifierDefinition("Health", ModifierOperation.Add, calc));
                        EditorUtility.SetDirty(asset);
                    });
                }

                menu.ShowAsContext();
            }
        }
    }

    [CustomEditor(typeof(AbilitySystemComponent))]
    public sealed class AbilitySystemComponentInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            AbilitySystemComponent component = (AbilitySystemComponent)target;

            if (GUILayout.Button("Open Live Runtime Debugger", GUILayout.Height(28f)))
            {
                GameplayAbilitiesWorkbenchWindow.OpenLiveDebugger(component);
            }

            if (Application.isPlaying)
            {
                var runner = component.Runner;
                EditorGUILayout.HelpBox(
                    $"Tick: {runner.SimulationTick}  |  Effects: {runner.ActiveEffects.Count}  |  " +
                    $"Tags: {runner.Tags.GetActiveTagsExact().Count}  |  Hash: {runner.ComputeStateHash():X16}",
                    MessageType.Info);
            }

            EditorGUILayout.Space(6f);
            DrawDefaultInspector();
        }
    }
}
