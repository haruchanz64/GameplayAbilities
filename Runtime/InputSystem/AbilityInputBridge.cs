using System;
using System.Collections.Generic;
using GameplayAbilities.Runtime.Abilities;
using GameplayAbilities.Runtime.Components;
using GameplayAbilities.Runtime.Engine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameplayAbilities.InputSystemBridge
{
    [Serializable]
    public sealed class AbilityInputBinding
    {
        public string AbilityId = string.Empty;
        public AbilityDefinitionAsset AbilityAsset;
        public InputActionReference InputAction;
        public Key FallbackKey = Key.None;

        [NonSerialized]
        internal float BufferRemaining;
    }

    /// <summary>
    /// Unity Input System bridge for AbilitySystemComponent with optional input buffering.
    /// Uses assigned InputActionReference assets when present, or falls back to Keyboard.current keys.
    /// </summary>
    public sealed class AbilityInputBridge : MonoBehaviour
    {
        [SerializeField] private AbilitySystemComponent _abilitySystem;
        [SerializeField] private AbilitySystemComponent _defaultTarget;
        [SerializeField] [Min(0f)] private float _inputBufferSeconds = 0.15f;
        [SerializeField] private List<AbilityInputBinding> _bindings = new();

        public AbilitySystemComponent AbilitySystem
        {
            get => _abilitySystem;
            set => _abilitySystem = value;
        }

        public AbilitySystemComponent DefaultTarget
        {
            get => _defaultTarget;
            set => _defaultTarget = value;
        }

        public float InputBufferSeconds
        {
            get => _inputBufferSeconds;
            set => _inputBufferSeconds = Mathf.Max(0f, value);
        }

        public IReadOnlyList<AbilityInputBinding> Bindings => _bindings;

        private void Awake()
        {
            if (_abilitySystem == null)
            {
                _abilitySystem = GetComponent<AbilitySystemComponent>();
            }
        }

        private void OnEnable()
        {
            for (int i = 0; i < _bindings.Count; i++)
            {
                _bindings[i]?.InputAction?.action?.Enable();
            }
        }

        private void OnDisable()
        {
            for (int i = 0; i < _bindings.Count; i++)
            {
                if (_bindings[i] != null)
                {
                    _bindings[i].BufferRemaining = 0f;
                }
            }
        }

        private void Update()
        {
            if (_abilitySystem == null || _bindings.Count == 0)
            {
                return;
            }

            float dt = Time.deltaTime;
            Keyboard kb = Keyboard.current;
            AbilitySystemRunner caster = _abilitySystem.Runner;
            AbilitySystemRunner target = _defaultTarget != null ? _defaultTarget.Runner : caster;

            for (int i = 0; i < _bindings.Count; i++)
            {
                AbilityInputBinding binding = _bindings[i];
                if (binding == null)
                {
                    continue;
                }

                if (WasPressedThisFrame(binding, kb))
                {
                    binding.BufferRemaining = Mathf.Max(_inputBufferSeconds, 0.0001f);
                }

                if (binding.BufferRemaining <= 0f)
                {
                    continue;
                }

                GrantedAbilityState state = ResolveAbilityState(caster, binding);
                if (state != null && caster.TryActivateAbility(state.Handle, target, PredictionKey.None, out _))
                {
                    binding.BufferRemaining = 0f;
                    continue;
                }

                binding.BufferRemaining = Mathf.Max(0f, binding.BufferRemaining - dt);
            }
        }

        public void Bind(string abilityId, InputActionReference action, Key fallbackKey = Key.None)
        {
            AbilityInputBinding binding = new()
            {
                AbilityId = abilityId ?? string.Empty,
                InputAction = action,
                FallbackKey = fallbackKey
            };

            _bindings.Add(binding);
            if (isActiveAndEnabled)
            {
                binding.InputAction?.action?.Enable();
            }
        }

        public void Bind(AbilityDefinitionAsset abilityAsset, InputActionReference action, Key fallbackKey = Key.None)
        {
            AbilityInputBinding binding = new()
            {
                AbilityId = abilityAsset != null ? abilityAsset.ResolvedId : string.Empty,
                AbilityAsset = abilityAsset,
                InputAction = action,
                FallbackKey = fallbackKey
            };

            _bindings.Add(binding);
            if (isActiveAndEnabled)
            {
                binding.InputAction?.action?.Enable();
            }
        }

        private static bool WasPressedThisFrame(AbilityInputBinding binding, Keyboard kb)
        {
            if (binding.InputAction != null && binding.InputAction.action != null)
            {
                return binding.InputAction.action.WasPressedThisFrame();
            }

            if (kb != null && binding.FallbackKey != Key.None)
            {
                return kb[binding.FallbackKey].wasPressedThisFrame;
            }

            return false;
        }

        private static GrantedAbilityState ResolveAbilityState(AbilitySystemRunner runner, AbilityInputBinding binding)
        {
            if (runner == null)
            {
                return null;
            }

            if (binding.AbilityAsset != null)
            {
                IReadOnlyList<GrantedAbilityState> granted = runner.GrantedAbilities;
                for (int i = 0; i < granted.Count; i++)
                {
                    if (granted[i].Definition == binding.AbilityAsset)
                    {
                        return granted[i];
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(binding.AbilityId))
            {
                return runner.FindAbilityById(binding.AbilityId);
            }

            return null;
        }
    }
}
