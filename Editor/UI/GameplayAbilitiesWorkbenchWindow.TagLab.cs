using GameplayAbilities.Editor.Export;
using GameplayAbilities.Runtime.Tags;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameplayAbilities.Editor.UI
{
    public sealed partial class GameplayAbilitiesWorkbenchWindow
    {
        private void BuildTagRegistryTab(VisualElement parent)
        {
            VisualElement assetSection = CreateSection("Registry Asset");
            ObjectField registryField = new("GameplayTagRegistry")
            {
                objectType = typeof(GameplayTagRegistry),
                value = _registry
            };
            registryField.RegisterValueChangedCallback(evt =>
            {
                _registry = evt.newValue as GameplayTagRegistry;
                RebuildTabContent();
            });
            assetSection.Add(registryField);

            VisualElement actionRow = new();
            actionRow.AddToClassList("ga-row");
            Button createBtn = new(() =>
            {
                string path = EditorUtility.SaveFilePanelInProject("Create GameplayTagRegistry", "GameplayTagRegistry", "asset", "Choose asset location.");
                if (!string.IsNullOrEmpty(path))
                {
                    var asset = CreateInstance<GameplayTagRegistry>();
                    AssetDatabase.CreateAsset(asset, path);
                    AssetDatabase.SaveAssets();
                    _registry = asset;
                    _tagFeedback = $"Created registry at {path}.";
                    RebuildTabContent();
                }
            })
            {
                text = "New Registry"
            };
            actionRow.Add(createBtn);

            Button codegenBtn = new(() =>
            {
                if (_registry == null)
                {
                    _tagFeedback = "Assign a GameplayTagRegistry first.";
                    RebuildTabContent();
                    return;
                }
                string savePath = EditorUtility.SaveFilePanel("Export C# Constants", Application.dataPath, "GameplayTags.g", "cs");
                if (!string.IsNullOrEmpty(savePath))
                {
                    GameplayTagCodeGenerator.WriteToFile(_registry, savePath);
                    AssetDatabase.Refresh();
                    _tagFeedback = $"Generated constants at {savePath}.";
                    RebuildTabContent();
                }
            })
            {
                text = "Generate C# Constants"
            };
            actionRow.Add(codegenBtn);
            assetSection.Add(actionRow);

            if (!string.IsNullOrEmpty(_tagFeedback))
            {
                assetSection.Add(new Label(_tagFeedback));
            }
            parent.Add(assetSection);

            if (_registry != null)
            {
                VisualElement addSection = CreateSection("Add Tag");
                TextField pathField = new("Tag Path") { value = _newTagPath };
                pathField.RegisterValueChangedCallback(e => _newTagPath = e.newValue);
                addSection.Add(pathField);

                TextField descField = new("Description") { value = _newTagDescription };
                descField.RegisterValueChangedCallback(e => _newTagDescription = e.newValue);
                addSection.Add(descField);

                Button addBtn = new(() =>
                {
                    Undo.RecordObject(_registry, "Add GameplayTag");
                    if (_registry.AddTag(_newTagPath, _newTagDescription, out string err))
                    {
                        EditorUtility.SetDirty(_registry);
                        _tagFeedback = $"Added '{GameplayTag.Canonicalize(_newTagPath)}'.";
                    }
                    else
                    {
                        _tagFeedback = err;
                    }
                    RebuildTabContent();
                })
                {
                    text = "Add Tag (Auto-Registers Parents)"
                };
                addSection.Add(addBtn);
                parent.Add(addSection);

                VisualElement listSection = CreateSection($"Registered Tags ({_registry.Entries.Count})");
                foreach (GameplayTagEntry entry in _registry.Entries)
                {
                    if (entry == null)
                    {
                        continue;
                    }

                    VisualElement row = new();
                    row.AddToClassList("ga-row");
                    int depth = entry.Path.Split('.').Length - 1;

                    Label label = new(entry.Path);
                    label.style.marginLeft = depth * 14f;
                    label.style.flexGrow = 1f;
                    row.Add(label);

                    if (!string.IsNullOrEmpty(entry.Description))
                    {
                        Label desc = new(entry.Description);
                        desc.style.opacity = 0.7f;
                        desc.style.marginRight = 8f;
                        row.Add(desc);
                    }

                    string capturedPath = entry.Path;
                    Button removeBtn = new(() =>
                    {
                        Undo.RecordObject(_registry, "Remove GameplayTag");
                        _registry.RemoveTag(capturedPath, removeChildren: true);
                        EditorUtility.SetDirty(_registry);
                        RebuildTabContent();
                    })
                    {
                        text = "Remove"
                    };
                    row.Add(removeBtn);
                    listSection.Add(row);
                }
                parent.Add(listSection);
            }

            VisualElement querySection = CreateSection("Query Lab");
            TextField mockField = new("Active Tags (comma-separated)") { value = _mockActiveTagsInput };
            mockField.RegisterValueChangedCallback(e => _mockActiveTagsInput = e.newValue);
            querySection.Add(mockField);

            EnumField matchField = new("Match Type", _queryMatchType);
            matchField.RegisterValueChangedCallback(e => _queryMatchType = (GameplayTagQueryMatchType)e.newValue);
            querySection.Add(matchField);

            TextField queryField = new("Query Tags (comma-separated)") { value = _queryInput };
            queryField.RegisterValueChangedCallback(e => _queryInput = e.newValue);
            querySection.Add(queryField);

            GameplayTagContainer mockContainer = new(_registry != null ? new GameplayTagRuntimeCache(_registry) : GameplayTagRuntimeCache.Default);
            foreach (string raw in (_mockActiveTagsInput ?? string.Empty).Split(','))
            {
                GameplayTag t = new(raw);
                if (t.IsValid)
                {
                    mockContainer.AddLooseTag(t);
                }
            }

            GameplayTagQuery query = new() { MatchType = _queryMatchType };
            foreach (string raw in (_queryInput ?? string.Empty).Split(','))
            {
                GameplayTag t = new(raw);
                if (t.IsValid)
                {
                    query.Tags.Add(t);
                }
            }

            bool matched = query.Matches(mockContainer);
            Label result = new(matched ? "RESULT: MATCHED" : "RESULT: NO MATCH");
            result.AddToClassList(matched ? "ga-status-ok" : "ga-status-fail");
            querySection.Add(result);

            Button evalBtn = new(RebuildTabContent) { text = "Evaluate Query" };
            querySection.Add(evalBtn);
            parent.Add(querySection);
        }
    }
}
