using System.Collections.Generic;
using GameplayAbilities.Runtime.Abilities;
using GameplayAbilities.Runtime.Abilities.Behaviors;
using GameplayAbilities.Runtime.Attributes;
using GameplayAbilities.Runtime.Components;
using GameplayAbilities.Runtime.Effects;
using GameplayAbilities.Runtime.Engine;
using GameplayAbilities.Runtime.Tags;
using UnityEngine;
using UnityEngine.Rendering;
#if ENABLE_INPUT_SYSTEM
using GameplayAbilities.InputSystemBridge;
using UnityEngine.InputSystem;
#endif

namespace GameplayAbilities.Samples
{
    /// <summary>
    /// 3D Arena sample controller demonstrating Fireball/Burn DoT, Arcane Shield,
    /// Blink Dash, Shockwave Stun channel cancel, and a misprediction rollback demo.
    /// Uses serialized scene GameObjects instead of spawning actors at runtime.
    /// </summary>
    [ExecuteAlways]
    public sealed class GameplayAbilitiesSampleController : MonoBehaviour
    {
        [Header("Scene Actors")]
        [SerializeField] private AbilitySystemComponent _player;
        [SerializeField] private AbilitySystemComponent _dummy;
        [SerializeField] private Transform _playerVisual;
        [SerializeField] private Transform _dummyVisual;

        private GameplayTagRegistry _registry;
        private AttributeSetAsset _attributeAsset;

        private int _fireballHandle;
        private int _shieldHandle;
        private int _dashHandle;
        private int _stunHandle;

        private Vector3 _playerHome = new(-2.5f, 1f, 0f);
        private bool _dashOffsetActive;

        private PredictionKey _pendingRollbackKey;
        private float _rollbackTimer;
        private ulong _preRollbackPlayerHash;
        private ulong _preRollbackDummyHash;
        private string _lastLog = "Press 1-4 or use the buttons to cast abilities.";

        private void OnEnable()
        {
            ApplyActiveRenderPipelineDefaultMaterial();
        }

        private void Awake()
        {
            ApplyActiveRenderPipelineDefaultMaterial();
        }

        private void Start()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            if (_player == null || _dummy == null)
            {
                Debug.LogWarning("[GameplayAbilitiesSample] Assign Player and TargetDummy AbilitySystemComponents in the Inspector or open GameplayAbilitiesSample.unity.");
                return;
            }

            if (_playerVisual == null)
            {
                _playerVisual = _player.transform;
            }

            if (_dummyVisual == null)
            {
                _dummyVisual = _dummy.transform;
            }

            _playerHome = _playerVisual.position;
            BuildRuntimeAssetsAndGrantAbilities();

            _player.Runner.OnEventRecorded += OnPlayerEventRecorded;

#if ENABLE_INPUT_SYSTEM
            AbilityInputBridge inputBridge = _player.GetComponent<AbilityInputBridge>();
            if (inputBridge != null && inputBridge.Bindings.Count == 0)
            {
                inputBridge.Bind("Fireball", null, Key.Digit1);
                inputBridge.Bind("ArcaneShield", null, Key.Digit2);
                inputBridge.Bind("BlinkDash", null, Key.Digit3);
                inputBridge.Bind("ShockwaveStun", null, Key.Digit4);
            }
#endif
        }

        private void OnDestroy()
        {
            if (Application.isPlaying && _player != null)
            {
                _player.Runner.OnEventRecorded -= OnPlayerEventRecorded;
            }
        }

        private void OnPlayerEventRecorded(AbilitySystemEventRecord record)
        {
            if (record.EventType == AbilitySystemEventType.AbilityActivated)
            {
                _lastLog = $"Activated {record.Summary} ({record.PredictionKey}).";
                if (record.Summary == "Blink Dash")
                {
                    _dashOffsetActive = true;
                }
            }
            else if (record.EventType == AbilitySystemEventType.AbilityFailed)
            {
                _lastLog = $"Failed: {record.Summary}";
            }
        }

        private void Update()
        {
            if (!Application.isPlaying || _player == null || _dummy == null)
            {
                return;
            }

            // Complete delayed misprediction rollback demo.
            if (_pendingRollbackKey.IsPredicted)
            {
                _rollbackTimer -= Time.deltaTime;
                if (_rollbackTimer <= 0f)
                {
                    _player.Runner.RejectPrediction(_pendingRollbackKey);
                    _dummy.Runner.RejectPrediction(_pendingRollbackKey);
                    ulong postPlayerHash = _player.Runner.ComputeStateHash();
                    ulong postDummyHash = _dummy.Runner.ComputeStateHash();
                    _lastLog = $"Rejected {_pendingRollbackKey}: playerHashMatch={postPlayerHash == _preRollbackPlayerHash}, dummyHashMatch={postDummyHash == _preRollbackDummyHash}.";
                    _pendingRollbackKey = PredictionKey.None;
                }
            }

            // Simple visual feedback for Blink Dash & Stun.
            if (_playerVisual != null)
            {
                bool invuln = _player.Runner.Tags.HasTag(new GameplayTag("State.Invulnerable"));
                Vector3 targetPos = invuln && _dashOffsetActive ? _playerHome + Vector3.right * 1.6f : _playerHome;
                _playerVisual.position = Vector3.Lerp(_playerVisual.position, targetPos, Time.deltaTime * 12f);
            }

            if (_dummyVisual != null)
            {
                bool stunned = _dummy.Runner.Tags.HasTag(new GameplayTag("State.Debuff.Stun"));
                _dummyVisual.localScale = stunned ? new Vector3(1.1f, 0.7f, 1.1f) : Vector3.one;
            }
        }

        private static void ApplyActiveRenderPipelineDefaultMaterial()
        {
            var rp = GraphicsSettings.currentRenderPipeline ?? GraphicsSettings.defaultRenderPipeline;
            if (rp == null || rp.defaultMaterial == null)
            {
                return;
            }

            foreach (var renderer in FindObjectsByType<MeshRenderer>())
            {
                if (renderer.sharedMaterial == null ||
                    renderer.sharedMaterial.name == "Default-Material" ||
                    renderer.sharedMaterial.shader == null ||
                    renderer.sharedMaterial.shader.name == "Hidden/InternalErrorShader")
                {
                    renderer.sharedMaterial = rp.defaultMaterial;
                }
            }
        }

        private void BuildRuntimeAssetsAndGrantAbilities()
        {
            _registry = ScriptableObject.CreateInstance<GameplayTagRegistry>();
            _registry.AddTag("Ability.Fireball", "Direct damage + Burn DoT");
            _registry.AddTag("Ability.Shield", "Temporary armor buff");
            _registry.AddTag("Ability.Dash", "Invulnerable blink");
            _registry.AddTag("Ability.Stun", "Applies Stun and cancels channels");
            _registry.AddTag("State.Buff.Shielded");
            _registry.AddTag("State.Debuff.Burn");
            _registry.AddTag("State.Debuff.Stun");
            _registry.AddTag("State.Invulnerable");
            _registry.AddTag("Cue.Fireball");
            _registry.AddTag("Cue.Shield");
            _registry.AddTag("Cue.Dash");
            _registry.AddTag("Cue.Stun");

            _attributeAsset = ScriptableObject.CreateInstance<AttributeSetAsset>();
            _attributeAsset.Attributes = new List<AttributeDefinition>
            {
                new("MaxHealth", 100f),
                new("Health", 100f, true, 0f, false, 0f, "MaxHealth"),
                new("MaxMana", 100f),
                new("Mana", 100f, true, 0f, false, 0f, "MaxMana"),
                new("Armor", 10f, true, 0f),
                new("AttackPower", 15f, true, 0f)
            };

            // Costs
            GameplayEffectAsset fireballCost = CreateInstantEffect("ManaCost_20", "Mana", ModifierOperation.Add, new FlatMagnitudeCalculator(-20f));
            GameplayEffectAsset shieldCost = CreateInstantEffect("ManaCost_15", "Mana", ModifierOperation.Add, new FlatMagnitudeCalculator(-15f));

            // Fireball damage + stacking Burn DoT
            GameplayEffectAsset fireballDamage = CreateInstantEffect(
                "FireballDamage",
                "Health",
                ModifierOperation.Add,
                new AttributeScaledMagnitudeCalculator("AttackPower", -1f, AttributeCaptureSource.Source));
            fireballDamage.CueTag = new GameplayTag("Cue.Fireball");

            GameplayEffectAsset burnDot = ScriptableObject.CreateInstance<GameplayEffectAsset>();
            burnDot.EffectId = "BurnDoT";
            burnDot.DisplayName = "Burn DoT";
            burnDot.DurationPolicy = EffectDurationPolicy.Duration;
            burnDot.DurationSeconds = 3f;
            burnDot.PeriodSeconds = 1f;
            burnDot.StackingPolicy = EffectStackingPolicy.AggregateByTarget;
            burnDot.MaxStacks = 3;
            burnDot.GrantedTags.Add(new GameplayTag("State.Debuff.Burn"));
            burnDot.Modifiers.Add(new AttributeModifierDefinition("Health", ModifierOperation.Add, new FlatMagnitudeCalculator(-4f)));

            // Arcane Shield buff
            GameplayEffectAsset shieldBuff = ScriptableObject.CreateInstance<GameplayEffectAsset>();
            shieldBuff.EffectId = "ArcaneShield";
            shieldBuff.DisplayName = "Arcane Shield";
            shieldBuff.DurationPolicy = EffectDurationPolicy.Duration;
            shieldBuff.DurationSeconds = 4f;
            shieldBuff.GrantedTags.Add(new GameplayTag("State.Buff.Shielded"));
            shieldBuff.Modifiers.Add(new AttributeModifierDefinition("Armor", ModifierOperation.Multiply, new FlatMagnitudeCalculator(2f)));
            shieldBuff.CueTag = new GameplayTag("Cue.Shield");

            // Blink Dash invulnerability
            GameplayEffectAsset dashBuff = ScriptableObject.CreateInstance<GameplayEffectAsset>();
            dashBuff.EffectId = "DashInvuln";
            dashBuff.DisplayName = "Dash Invulnerability";
            dashBuff.DurationPolicy = EffectDurationPolicy.Duration;
            dashBuff.DurationSeconds = 0.5f;
            dashBuff.GrantedTags.Add(new GameplayTag("State.Invulnerable"));
            dashBuff.CueTag = new GameplayTag("Cue.Dash");

            // Shockwave Stun
            GameplayEffectAsset stunDebuff = ScriptableObject.CreateInstance<GameplayEffectAsset>();
            stunDebuff.EffectId = "ShockwaveStun";
            stunDebuff.DisplayName = "Stun";
            stunDebuff.DurationPolicy = EffectDurationPolicy.Duration;
            stunDebuff.DurationSeconds = 2f;
            stunDebuff.GrantedTags.Add(new GameplayTag("State.Debuff.Stun"));
            stunDebuff.CueTag = new GameplayTag("Cue.Stun");

            // Abilities
            AbilityDefinitionAsset fireball = ScriptableObject.CreateInstance<AbilityDefinitionAsset>();
            fireball.Id = "Fireball";
            fireball.DisplayName = "Fireball";
            fireball.AbilityTag = new GameplayTag("Ability.Fireball");
            fireball.CostEffect = fireballCost;
            fireball.CooldownSeconds = 1.5f;
            fireball.Behaviors.Add(new ApplyEffectAbilityBehavior { Effect = fireballDamage, ApplyTo = AbilityEffectTarget.Target });
            fireball.Behaviors.Add(new ApplyEffectAbilityBehavior { Effect = burnDot, ApplyTo = AbilityEffectTarget.Target });

            AbilityDefinitionAsset shield = ScriptableObject.CreateInstance<AbilityDefinitionAsset>();
            shield.Id = "ArcaneShield";
            shield.DisplayName = "Arcane Shield";
            shield.AbilityTag = new GameplayTag("Ability.Shield");
            shield.CostEffect = shieldCost;
            shield.CooldownSeconds = 3f;
            shield.Behaviors.Add(new ApplyEffectAbilityBehavior { Effect = shieldBuff, ApplyTo = AbilityEffectTarget.Self });

            AbilityDefinitionAsset dash = ScriptableObject.CreateInstance<AbilityDefinitionAsset>();
            dash.Id = "BlinkDash";
            dash.DisplayName = "Blink Dash";
            dash.AbilityTag = new GameplayTag("Ability.Dash");
            dash.CooldownSeconds = 2f;
            dash.ActivationBlockedTags.Add(new GameplayTag("State.Debuff.Stun"));
            dash.Behaviors.Add(new ApplyEffectAbilityBehavior { Effect = dashBuff, ApplyTo = AbilityEffectTarget.Self });

            AbilityDefinitionAsset stun = ScriptableObject.CreateInstance<AbilityDefinitionAsset>();
            stun.Id = "ShockwaveStun";
            stun.DisplayName = "Shockwave Stun";
            stun.AbilityTag = new GameplayTag("Ability.Stun");
            stun.CooldownSeconds = 3f;
            stun.Behaviors.Add(new ApplyEffectAbilityBehavior { Effect = stunDebuff, ApplyTo = AbilityEffectTarget.Target });

            _player.Reinitialize(_attributeAsset, _registry, new[] { fireball, shield, dash, stun });
            _dummy.Reinitialize(_attributeAsset, _registry, null);

            _fireballHandle = _player.Runner.FindAbilityById("Fireball").Handle;
            _shieldHandle = _player.Runner.FindAbilityById("ArcaneShield").Handle;
            _dashHandle = _player.Runner.FindAbilityById("BlinkDash").Handle;
            _stunHandle = _player.Runner.FindAbilityById("ShockwaveStun").Handle;
        }

        private static GameplayEffectAsset CreateInstantEffect(
            string id,
            string attributeId,
            ModifierOperation op,
            ModifierMagnitudeCalculatorBase calc)
        {
            GameplayEffectAsset eff = ScriptableObject.CreateInstance<GameplayEffectAsset>();
            eff.EffectId = id;
            eff.DisplayName = id;
            eff.DurationPolicy = EffectDurationPolicy.Instant;
            eff.Modifiers.Add(new AttributeModifierDefinition(attributeId, op, calc));
            return eff;
        }

        private void CastFireball()
        {
            bool ok = _player.Runner.TryActivateAbility(_fireballHandle, _dummy.Runner, PredictionKey.None, out string reason);
            _lastLog = ok ? "Cast Fireball -> Damage + Burn DoT." : $"Fireball failed: {reason}";
        }

        private void CastShield()
        {
            bool ok = _player.Runner.TryActivateAbility(_shieldHandle, _player.Runner, PredictionKey.None, out string reason);
            _lastLog = ok ? "Cast Arcane Shield -> Armor x2 (4s)." : $"Shield failed: {reason}";
        }

        private void CastDash()
        {
            bool ok = _player.Runner.TryActivateAbility(_dashHandle, _player.Runner, PredictionKey.None, out string reason);
            _dashOffsetActive = ok;
            _lastLog = ok ? "Cast Blink Dash -> Invulnerable (0.5s)." : $"Dash failed: {reason}";
        }

        private void CastStun()
        {
            bool ok = _player.Runner.TryActivateAbility(_stunHandle, _dummy.Runner, PredictionKey.None, out string reason);
            _lastLog = ok ? "Cast Shockwave Stun -> Target stunned (2s)." : $"Stun failed: {reason}";
        }

        private void SimulateMispredictionRollback()
        {
            if (_pendingRollbackKey.IsPredicted)
            {
                return;
            }

            _preRollbackPlayerHash = _player.Runner.ComputeStateHash();
            _preRollbackDummyHash = _dummy.Runner.ComputeStateHash();
            _pendingRollbackKey = PredictionKey.CreateNext();
            _rollbackTimer = 0.5f;

            _player.Runner.TryActivateAbility(_fireballHandle, _dummy.Runner, _pendingRollbackKey, out _);
            _player.Runner.TryActivateAbility(_shieldHandle, _player.Runner, _pendingRollbackKey, out _);
            _lastLog = $"Predicted {_pendingRollbackKey} (Fireball + Shield). Rolling back in 0.5s...";
        }

        private void OnGUI()
        {
            if (!Application.isPlaying || _player == null || _dummy == null)
            {
                return;
            }

            GUILayout.BeginArea(new Rect(14f, 14f, 380f, 340f), GUI.skin.box);
            GUILayout.Label("GameplayAbilities — Arena Sample");
            GUILayout.Label($"Player  HP: {_player.Runner.Attributes.GetCurrentValue("Health"):0.#}  Mana: {_player.Runner.Attributes.GetCurrentValue("Mana"):0.#}  Armor: {_player.Runner.Attributes.GetCurrentValue("Armor"):0.#}");
            GUILayout.Label($"Dummy   HP: {_dummy.Runner.Attributes.GetCurrentValue("Health"):0.#}  Effects: {_dummy.Runner.ActiveEffects.Count}  Tags: {_dummy.Runner.Tags.GetActiveTagsExact().Count}");
            GUILayout.Label($"Hash: {_player.Runner.ComputeStateHash():X16}");
            GUILayout.Space(6f);

            if (GUILayout.Button("[1] Fireball (20 Mana, Burn DoT)")) CastFireball();
            if (GUILayout.Button("[2] Arcane Shield (15 Mana, Armor x2)")) CastShield();
            if (GUILayout.Button("[3] Blink Dash (Invulnerable 0.5s)")) CastDash();
            if (GUILayout.Button("[4] Shockwave Stun (2s Stun)")) CastStun();
            GUILayout.Space(4f);
            if (GUILayout.Button("Simulate Misprediction Rollback (0.5s)")) SimulateMispredictionRollback();
            if (GUILayout.Button("Reset Arena Stats"))
            {
                _player.Runner.Attributes.SetBaseValue("Health", 100f);
                _player.Runner.Attributes.SetBaseValue("Mana", 100f);
                _dummy.Runner.Attributes.SetBaseValue("Health", 100f);
                _lastLog = "Reset Health & Mana to 100.";
            }

            GUILayout.Space(6f);
            GUILayout.Label(_lastLog);
            GUILayout.EndArea();
        }
    }
}
