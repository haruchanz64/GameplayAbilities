using System.Collections.Generic;
using GameplayAbilities.Runtime.Tags;
using UnityEditor;
using UnityEngine;

namespace GameplayAbilities.Editor.Inspectors
{
    /// <summary>
    /// Custom PropertyDrawer for GameplayTag providing a registry dropdown picker and manual fallback.
    /// </summary>
    [CustomPropertyDrawer(typeof(GameplayTag))]
    public sealed class GameplayTagDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            SerializedProperty pathProp = property.FindPropertyRelative("_path");
            if (pathProp == null)
            {
                EditorGUI.PropertyField(position, property, label);
                return;
            }

            EditorGUI.BeginProperty(position, label, property);

            Rect fieldRect = EditorGUI.PrefixLabel(position, GUIUtility.GetControlID(FocusType.Passive), label);
            float buttonWidth = 26f;
            Rect textRect = new(fieldRect.x, fieldRect.y, fieldRect.width - buttonWidth - 2f, fieldRect.height);
            Rect btnRect = new(fieldRect.x + fieldRect.width - buttonWidth, fieldRect.y, buttonWidth, fieldRect.height);

            EditorGUI.BeginChangeCheck();
            string nextValue = EditorGUI.TextField(textRect, pathProp.stringValue);
            if (EditorGUI.EndChangeCheck())
            {
                pathProp.stringValue = GameplayTag.Canonicalize(nextValue);
            }

            if (GUI.Button(btnRect, "▾"))
            {
                ShowTagMenu(btnRect, pathProp);
            }

            EditorGUI.EndProperty();
        }

        private static void ShowTagMenu(Rect anchor, SerializedProperty pathProp)
        {
            GenericMenu menu = new();
            menu.AddItem(new GUIContent("(None)"), string.IsNullOrEmpty(pathProp.stringValue), () =>
            {
                pathProp.stringValue = string.Empty;
                pathProp.serializedObject.ApplyModifiedProperties();
            });

            string[] guids = AssetDatabase.FindAssets("t:GameplayTagRegistry");
            HashSet<string> allPaths = new();
            for (int i = 0; i < guids.Length; i++)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guids[i]);
                GameplayTagRegistry registry = AssetDatabase.LoadAssetAtPath<GameplayTagRegistry>(assetPath);
                if (registry == null)
                {
                    continue;
                }

                List<string> paths = registry.GetSortedPaths();
                for (int p = 0; p < paths.Count; p++)
                {
                    allPaths.Add(paths[p]);
                }
            }

            List<string> sorted = new(allPaths);
            sorted.Sort();

            if (sorted.Count == 0)
            {
                menu.AddDisabledItem(new GUIContent("No GameplayTagRegistry found in project"));
            }
            else
            {
                for (int i = 0; i < sorted.Count; i++)
                {
                    string captured = sorted[i];
                    string menuPath = captured.Replace('.', '/');
                    bool selected = string.Equals(pathProp.stringValue, captured, System.StringComparison.OrdinalIgnoreCase);
                    menu.AddItem(new GUIContent(menuPath), selected, () =>
                    {
                        pathProp.stringValue = captured;
                        pathProp.serializedObject.ApplyModifiedProperties();
                    });
                }
            }

            menu.DropDown(anchor);
        }
    }
}
