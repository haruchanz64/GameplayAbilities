using GameplayAbilities.Runtime.Abilities;
using GameplayAbilities.Runtime.Attributes;
using GameplayAbilities.Runtime.Effects;
using GameplayAbilities.Runtime.Engine;
using GameplayAbilities.Runtime.Tags;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace GameplayAbilities.Editor.UI
{
    public sealed partial class GameplayAbilitiesWorkbenchWindow
    {
        private void EnsureSandboxRunner()
        {
            if (_sandboxRunner == null)
            {
                _sandboxRunner = new AbilitySystemRunner(_sandboxAttributes, _registry, "SandboxRunner");
                if (_sandboxAttributes == null)
                {
                    _sandboxRunner.Attributes.DefineAttribute(new AttributeDefinition("MaxHealth", 100f));
                    _sandboxRunner.Attributes.DefineAttribute(new AttributeDefinition("Health", 100f, true, 0f, false, 0f, "MaxHealth"));
                    _sandboxRunner.Attributes.DefineAttribute(new AttributeDefinition("Mana", 100f, true, 0f, true, 100f));
                    _sandboxRunner.Attributes.DefineAttribute(new AttributeDefinition("Armor", 10f));
                    _sandboxRunner.Attributes.RecalculateAll(false);
                }
            }
        }

        private void BuildSandboxTab(VisualElement parent)
        {
            EnsureSandboxRunner();

            VisualElement configSection = CreateSection("Sandbox Assets");
            ObjectField attrField = new("AttributeSetAsset")
            {
                objectType = typeof(AttributeSetAsset),
                value = _sandboxAttributes
            };
            attrField.RegisterValueChangedCallback(e =>
            {
                _sandboxAttributes = e.newValue as AttributeSetAsset;
                _sandboxRunner.InitializeAttributes(_sandboxAttributes);
                RebuildTabContent();
            });
            configSection.Add(attrField);

            ObjectField effectField = new("GameplayEffectAsset")
            {
                objectType = typeof(GameplayEffectAsset),
                value = _sandboxEffect
            };
            effectField.RegisterValueChangedCallback(e => _sandboxEffect = e.newValue as GameplayEffectAsset);
            configSection.Add(effectField);

            ObjectField abilityField = new("AbilityDefinitionAsset")
            {
                objectType = typeof(AbilityDefinitionAsset),
                value = _sandboxAbility
            };
            abilityField.RegisterValueChangedCallback(e => _sandboxAbility = e.newValue as AbilityDefinitionAsset);
            configSection.Add(abilityField);

            VisualElement btnRow = new();
            btnRow.AddToClassList("ga-row");

            btnRow.Add(new Button(() =>
            {
                _sandboxRunner.Tick(0.1f);
                _sandboxStatus = $"Stepped +0.1s -> Tick {_sandboxRunner.SimulationTick}.";
                RebuildTabContent();
            })
            { text = "Step +0.1s" });

            btnRow.Add(new Button(() =>
            {
                _sandboxRunner.Tick(1.0f);
                _sandboxStatus = $"Stepped +1.0s -> Tick {_sandboxRunner.SimulationTick}.";
                RebuildTabContent();
            })
            { text = "Step +1.0s" });

            btnRow.Add(new Button(() =>
            {
                if (_sandboxEffect != null)
                {
                    _sandboxRunner.ApplyEffect(_sandboxEffect, _sandboxRunner);
                    _sandboxStatus = $"Applied {_sandboxEffect.ResolvedDisplayName}.";
                    RebuildTabContent();
                }
            })
            { text = "Apply Effect" });

            btnRow.Add(new Button(() =>
            {
                if (_sandboxAbility != null)
                {
                    int handle = _sandboxRunner.GrantAbility(_sandboxAbility);
                    bool ok = _sandboxRunner.TryActivateAbility(handle, _sandboxRunner, PredictionKey.None, out string reason);
                    _sandboxStatus = ok ? $"Activated {_sandboxAbility.ResolvedDisplayName}." : $"Failed: {reason}";
                    RebuildTabContent();
                }
            })
            { text = "Grant & Cast Ability" });

            configSection.Add(btnRow);

            VisualElement predRow = new();
            predRow.AddToClassList("ga-row");

            predRow.Add(new Button(() =>
            {
                _prePredictionHash = _sandboxRunner.ComputeStateHash();
                _lastPredictionKey = PredictionKey.CreateNext();
                _sandboxRunner.Tags.AddLooseTag(new GameplayTag("State.Predicted.Action"), 1, _lastPredictionKey);
                if (_sandboxEffect != null)
                {
                    _sandboxRunner.ApplyEffect(_sandboxEffect, _sandboxRunner, _lastPredictionKey);
                }
                _sandboxStatus = $"Predicted {_lastPredictionKey} | Pre-Hash: {_prePredictionHash:X16} -> Now: {_sandboxRunner.ComputeStateHash():X16}";
                RebuildTabContent();
            })
            { text = "Predict" });

            predRow.Add(new Button(() =>
            {
                if (_lastPredictionKey.IsPredicted)
                {
                    _sandboxRunner.ConfirmPrediction(_lastPredictionKey);
                    _sandboxStatus = $"Confirmed {_lastPredictionKey} | Hash: {_sandboxRunner.ComputeStateHash():X16}";
                    _lastPredictionKey = PredictionKey.None;
                    RebuildTabContent();
                }
            })
            { text = "Confirm Prediction" });

            predRow.Add(new Button(() =>
            {
                if (_lastPredictionKey.IsPredicted)
                {
                    _sandboxRunner.RejectPrediction(_lastPredictionKey);
                    ulong postHash = _sandboxRunner.ComputeStateHash();
                    _sandboxStatus = $"Rejected {_lastPredictionKey} | Pre: {_prePredictionHash:X16} | Post: {postHash:X16} | Match: {postHash == _prePredictionHash}";
                    _lastPredictionKey = PredictionKey.None;
                    RebuildTabContent();
                }
            })
            { text = "Reject & Rollback" });

            configSection.Add(predRow);
            configSection.Add(new Label(_sandboxStatus));
            parent.Add(configSection);

            RenderRunnerSnapshot(parent, _sandboxRunner);
        }
    }
}
