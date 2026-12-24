using UnityEditor;
using UnityEngine;

namespace GameplayAbilities.Editor.UI
{
    public sealed class QuickStartGuideWindow : EditorWindow
    {
        [MenuItem("Tools/Gameplay Abilities/Quick Start Guide")]
        public static void ShowWindow()
        {
            var window = GetWindow<QuickStartGuideWindow>("Gameplay Abilities Guide");
            window.minSize = new Vector2(460f, 320f);
            window.Show();
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("GameplayAbilities Quick Start", EditorStyles.boldLabel);
            EditorGUILayout.Space(6f);

            EditorGUILayout.HelpBox(
                "1. Create a GameplayTagRegistry (Assets > Create > GameplayAbilities > Gameplay Tag Registry).\n" +
                "2. Create an AttributeSetAsset and define Health, MaxHealth, Mana, and Armor.\n" +
                "3. Create GameplayEffectAsset entries for costs, damage, buffs, or periodic DoTs.\n" +
                "4. Create AbilityDefinitionAsset entries and add [SerializeReference] behaviors.\n" +
                "5. Attach AbilitySystemComponent to a GameObject and assign the assets.\n" +
                "6. Open Tools > Gameplay Abilities > Ability Workbench to test tags, simulate ticks, or inspect Play Mode.",
                MessageType.Info);

            EditorGUILayout.Space(8f);
            if (GUILayout.Button("Open Ability Workbench", GUILayout.Height(30f)))
            {
                GameplayAbilitiesWorkbenchWindow.ShowWindow();
            }
        }
    }
}
