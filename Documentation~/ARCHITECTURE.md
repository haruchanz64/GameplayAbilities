# GameplayAbilities Architecture

`GameplayAbilities` (`com.haruchanz64.gameplay-abilities`) is a zero-dependency Gameplay Ability System (GAS-lite) package for Unity 6. It separates simulation state (`AbilitySystemRunner`) from Unity scene components (`AbilitySystemComponent`) and optional New Input System bindings (`AbilityInputBridge`).

## Assembly & Dependency Graph

```mermaid
flowchart TD
    Runtime["GameplayAbilities.Runtime"]
    InputBridge["GameplayAbilities.InputSystem (optional)"]
    Editor["GameplayAbilities.Editor (Editor-only)"]
    Tests["GameplayAbilities.Editor.Tests (Editor-only)"]

    InputBridge --> Runtime
    InputBridge --> UnityInput["Unity.InputSystem"]
    Editor --> Runtime
    Tests --> Runtime
    Tests --> Editor
```

| Assembly | Root Namespace | Platforms | References |
| --- | --- | --- | --- |
| `GameplayAbilities.Runtime` | `GameplayAbilities.Runtime` | All | None |
| `GameplayAbilities.InputSystem` | `GameplayAbilities.InputSystemBridge` | All | `GameplayAbilities.Runtime`, `Unity.InputSystem` |
| `GameplayAbilities.Editor` | `GameplayAbilities.Editor` | `Editor` | `GameplayAbilities.Runtime` |
| `GameplayAbilities.Editor.Tests` | `GameplayAbilities.Tests` | `Editor` | `UnityEngine.TestRunner`, `UnityEditor.TestRunner`, `GameplayAbilities.Runtime`, `GameplayAbilities.Editor` |

`GameplayAbilities.InputSystem` is gated by `versionDefines` on `com.unity.inputsystem` (`1.0.0+`).

## Folder & Namespace Map

| Path | Responsibility |
| --- | --- |
| `Runtime/Tags/` | `GameplayTag`, `GameplayTagRegistry`, `GameplayTagRuntimeCache`, ref-counted `GameplayTagContainer`, and composable `GameplayTagQuery`. |
| `Runtime/Attributes/` | `AttributeDefinition`, `AttributeSetAsset`, `ModifierMagnitudeCalculatorBase` (and built-ins), and `AttributeSet`. |
| `Runtime/Effects/` | `GameplayEffectAsset`, `GameplayEffectSpec`, `ActiveGameplayEffect`. |
| `Runtime/Abilities/` | `AbilityDefinitionAsset`, `GrantedAbilityState`, `AbilityBehaviorBase`, and built-in behaviors under `Behaviors/`. |
| `Runtime/Engine/` | `PredictionKey`, `GameplayCueEvent`, `IGameplayCueDispatcher`, `AbilitySystemEventRecord`, `AbilitySystemStateSnapshot`, and `AbilitySystemRunner`. |
| `Runtime/Components/` | `AbilitySystemComponent` (`MonoBehaviour` bridge with `AutoTickInFixedUpdate` and static active-instance registry). |
| `Runtime/InputSystem/` | `AbilityInputBridge` and `AbilityInputBinding` (`InputActionReference` + `Keyboard.current` fallback + input buffer). |
| `Editor/Export/` | `GameplayTagCodeGenerator` (`GameplayTags.g.cs`) and `AbilityTraceExporter` (JSON/CSV). |
| `Editor/Inspectors/` | `GameplayTagDrawer` and custom inspectors with `TypeCache` `+ Add Behavior` / `+ Add Calculator` menus. |
| `Editor/UI/` | `GameplayAbilitiesWorkbenchWindow` and `QuickStartGuideWindow`. |
| `Samples~/Sample/` | `GameplayAbilitiesSample.unity` and `GameplayAbilitiesSampleController`. |
| `Tests/Editor/` | `GameplayTagAndQueryTests`, `AttributeAndEffectTests`, `AbilityLifecycleTests`, `PredictionAndSnapshotTests`, `TagCodeGeneratorAndExporterTests`. |

## Core Execution Flow

1. **Tag matching:** `GameplayTag` canonicalizes dot-delimited paths and hashes them with 64-bit FNV-1a. `GameplayTagRuntimeCache` caches ancestor ID arrays so `GameplayTagContainer` tracks exact and hierarchical ref-counts in O(1).
2. **Ability activation:** `AbilitySystemRunner.TryActivateAbility` verifies ownership, cooldown, `ActivationRequiredTags`, `ActivationBlockedTags`, active-ability `BlockAbilitiesWithTags`, cost affordability, and behavior `CanActivate`. It then cancels abilities matching `CancelAbilitiesWithTags`, commits cost/cooldown effects, grants `ActivationOwnedTags`, and invokes `AbilityBehaviorBase.OnActivate` / `OnTick`.
3. **Effect application:** `ApplyEffectSpec` checks application tag gates, executes `RemoveEffectsWithTags`, and either applies `Instant` modifiers to `BaseValue` (recording `PredictedBaseDelta` if predicted) or creates/stacks an `ActiveGameplayEffect` for `Duration` / `Infinite` / periodic execution.
4. **Attribute recalculation:** `AttributeSet.RecalculateAll` evaluates `Base -> Add -> Multiply/Divide -> Override -> Constant Clamp`, then runs a second pass for linked upper bounds (`MaxValueAttributeId`, e.g., `Health <= MaxHealth`).
5. **Prediction & rollback:** `ConfirmPrediction(key)` promotes predicted effects, tags, abilities, and deltas to authoritative state. `RejectPrediction(key)` sets `IsReplaying = true` (suppressing cues) and reverts all predicted entries for `key`. `CaptureSnapshot()` / `RestoreSnapshot()` provide full state rewind verified by a deterministic 64-bit FNV-1a `ComputeStateHash()`.

## Extension Points

- Subclass `AbilityBehaviorBase` with `[Serializable]` to add new tick-driven ability behaviors; `AbilityDefinitionAssetInspector` discovers them via `TypeCache`.
- Subclass `ModifierMagnitudeCalculatorBase` with `[Serializable]` to add custom damage or scaling formulas; `GameplayEffectAssetInspector` discovers them via `TypeCache`.
- Implement `IGameplayCueDispatcher` to route VFX/SFX cues to your audio and particle systems.

## Editor Tooling & Tests

- **Menu items:** `Tools/Gameplay Abilities/Ability Workbench`, `Tools/Gameplay Abilities/Quick Start Guide`.
- **Tests:** `GameplayTagAndQueryTests`, `AttributeAndEffectTests`, `AbilityLifecycleTests`, `PredictionAndSnapshotTests`, `TagCodeGeneratorAndExporterTests` (EditMode NUnit).
