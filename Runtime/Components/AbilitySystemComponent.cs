using System;
using System.Collections.Generic;
using GameplayAbilities.Runtime.Abilities;
using GameplayAbilities.Runtime.Attributes;
using GameplayAbilities.Runtime.Engine;
using GameplayAbilities.Runtime.Tags;
using UnityEngine;
using UnityEngine.Events;

namespace GameplayAbilities.Runtime.Components
{
    [Serializable]
    public sealed class GameplayCueUnityEvent : UnityEvent<GameplayCueEvent>
    {
    }

    /// <summary>
    /// MonoBehaviour bridge hosting an AbilitySystemRunner with optional FixedUpdate ticking
    /// and a static registry for the Play Mode Live Runtime Debugger.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AbilitySystemComponent : MonoBehaviour, IGameplayCueDispatcher
    {
        private static readonly List<AbilitySystemComponent> s_activeComponents = new();
        public static IReadOnlyList<AbilitySystemComponent> ActiveComponents => s_activeComponents;

        [Header("Configuration")]
        [SerializeField] private GameplayTagRegistry _tagRegistry;
        [SerializeField] private AttributeSetAsset _attributeSetAsset;
        [SerializeField] private List<AbilityDefinitionAsset> _initialAbilities = new();
        [SerializeField] private bool _autoTickInFixedUpdate = true;

        [Header("Cues")]
        [SerializeField] private GameplayCueUnityEvent _onGameplayCue = new();

        private AbilitySystemRunner _runner;
        private bool _initialized;

        public GameplayTagRegistry TagRegistry
        {
            get => _tagRegistry;
            set => _tagRegistry = value;
        }

        public AttributeSetAsset AttributeSetAsset
        {
            get => _attributeSetAsset;
            set => _attributeSetAsset = value;
        }

        public IReadOnlyList<AbilityDefinitionAsset> InitialAbilities => _initialAbilities;
        public bool AutoTickInFixedUpdate
        {
            get => _autoTickInFixedUpdate;
            set => _autoTickInFixedUpdate = value;
        }

        public GameplayCueUnityEvent OnGameplayCue => _onGameplayCue;

        public AbilitySystemRunner Runner
        {
            get
            {
                EnsureInitialized();
                return _runner;
            }
        }

        public void EnsureInitialized()
        {
            if (_initialized && _runner != null)
            {
                return;
            }

            _runner = new AbilitySystemRunner(_attributeSetAsset, _tagRegistry, gameObject.name)
            {
                CueDispatcher = this
            };

            for (int i = 0; i < _initialAbilities.Count; i++)
            {
                if (_initialAbilities[i] != null)
                {
                    _runner.GrantAbility(_initialAbilities[i]);
                }
            }

            _initialized = true;
        }

        public void Reinitialize(AttributeSetAsset attributes, GameplayTagRegistry registry, IReadOnlyList<AbilityDefinitionAsset> abilities = null)
        {
            _attributeSetAsset = attributes;
            _tagRegistry = registry;
            _initialAbilities.Clear();
            if (abilities != null)
            {
                for (int i = 0; i < abilities.Count; i++)
                {
                    if (abilities[i] != null)
                    {
                        _initialAbilities.Add(abilities[i]);
                    }
                }
            }

            _initialized = false;
            EnsureInitialized();
        }

        public void DispatchCue(in GameplayCueEvent cueEvent)
        {
            _onGameplayCue?.Invoke(cueEvent);
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnEnable()
        {
            if (!s_activeComponents.Contains(this))
            {
                s_activeComponents.Add(this);
            }
        }

        private void OnDisable()
        {
            s_activeComponents.Remove(this);
        }

        private void FixedUpdate()
        {
            if (_autoTickInFixedUpdate && _initialized && _runner != null)
            {
                _runner.Tick(Time.fixedDeltaTime);
            }
        }
    }
}
