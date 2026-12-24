# Changelog

## [1.0.0] - 2026-12-24

### Added
- Hierarchical `GameplayTag` value struct with 64-bit FNV-1a IDs, `GameplayTagRegistry`, `GameplayTagRuntimeCache`, ref-counted `GameplayTagContainer`, and composable `GameplayTagQuery`.
- Data-driven `AttributeSetAsset` and `AttributeSet` with `Base -> Additive -> Multiplicative -> Override` calculation order, constant and linked-attribute clamping, and `[SerializeReference]` magnitude calculators.
- `GameplayEffectAsset` supporting `Instant`, `Duration`, `Infinite`, and periodic execution, stacking/refresh/expiration policies, tag requirements/blocks/grants/removals, and `CueTag` triggers.
- Tick-driven `AbilityDefinitionAsset` with `[SerializeReference]` `AbilityBehaviorBase` subclasses and four built-in behaviors.
- Pure-C# `AbilitySystemRunner` with monotonic `SimulationTick`, `PredictionKey` confirm/reject rollback, `CaptureSnapshot`/`RestoreSnapshot`, deterministic FNV-1a state hashing, replay cue suppression, and bounded ring-buffer telemetry.
- `AbilitySystemComponent` `MonoBehaviour` bridge with fixed-update ticking and static active-instance registry.
- Editor tools: `GameplayTagCodeGenerator`, `AbilityTraceExporter` (JSON/CSV), `GameplayTagDrawer`, custom inspectors, `QuickStartGuideWindow`, and three-tab UI Toolkit `GameplayAbilitiesWorkbenchWindow`.
- Playable 3D Arena sample with Fireball/Burn DoT, Arcane Shield, Blink Dash, Shockwave Stun cancel, and misprediction rollback demo.
- NUnit EditMode test suite covering tags, attributes, effects, ability lifecycle, prediction/rollback, codegen, and trace export.
- Optional `GameplayAbilities.InputSystem` bridge assembly (`AbilityInputBridge`) gated by `versionDefines` on `com.unity.inputsystem` (`1.0.0+`), with New Input System hotkeys as the default in the Arena sample.
