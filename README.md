# GameplayAbilities

Zero-dependency Gameplay Ability System (GAS-lite) package for Unity 6. It pairs a pure-C# deterministic runner (`AbilitySystemRunner`) with hierarchical Gameplay Tags, data-driven Attributes, Gameplay Effects, tick-driven Abilities, `PredictionKey` rollback hooks, and a three-tab UI Toolkit Workbench.

## Features

- **Hierarchical Gameplay Tags (`GameplayTag`, `GameplayTagRegistry`, `GameplayTagRuntimeCache`):** Canonical dot-delimited paths (`State.Debuff.Stun`) hashed to 64-bit FNV-1a IDs with precomputed ancestor arrays for allocation-free matching. Optional static C# constants codegen via `GameplayTagCodeGenerator`.
- **Ref-counted tags and queries (`GameplayTagContainer`, `GameplayTagQuery`):** Tracks loose tag grants (with `PredictionKey`) and effect-granted tags separately so removal and rollback stay exact. Supports flat and nested boolean queries (`All`, `Any`, `None`).
- **Data-driven Attributes (`AttributeSetAsset`, `AttributeSet`):** Evaluates modifiers in deterministic order: `Base -> Additive -> Multiplicative/Divide -> Override -> Clamp`. Supports linked upper-bound clamping (`Health <= MaxHealth`) and `[SerializeReference]` magnitude calculators (`FlatMagnitudeCalculator`, `AttributeScaledMagnitudeCalculator`, `SetByCallerMagnitudeCalculator`).
- **Gameplay Effects (`GameplayEffectAsset`, `GameplayEffectSpec`):** Supports `Instant`, `Duration`, `Infinite`, and periodic execution, stacking (`None`, `AggregateBySource`, `AggregateByTarget`), refresh/expiration policies, `OngoingRequiredTags` inhibition, `RemoveEffectsWithTags`, and `CueTag` triggers.
- **Tick-driven Abilities (`AbilityDefinitionAsset`, `AbilityBehaviorBase`):** Discovers `[SerializeReference]` behaviors via `TypeCache`. Built-in behaviors include `ApplyEffectAbilityBehavior`, `GrantTemporaryTagBehavior`, `ChannelDurationBehavior`, and `TriggerCueAbilityBehavior`.
- **Prediction and snapshots (`PredictionKey`, `AbilitySystemStateSnapshot`):** Tracks monotonic `SimulationTick`, supports `ConfirmPrediction` and `RejectPrediction` (reverting predicted instant attribute deltas, duration/infinite effects, loose tags, and active abilities), captures/restores full state snapshots with 64-bit FNV-1a hashing, and suppresses cues when `IsReplaying` is true.
- **UI Toolkit Workbench (`Tools > Gameplay Abilities > Ability Workbench`):**
  - **Tag Registry & Query Lab:** Manage registry tags, test queries against mock tag sets, and export C# constants.
  - **Sandbox Simulator:** Step ticks (`+0.1s`, `+1.0s`), apply effects or abilities, and test **Predict -> Confirm / Reject Rollback** with visible state hash comparison.
  - **Live Debugger:** Inspect Play Mode `AbilitySystemComponent` instances with attribute math bars, tag pills, active effect timers/stacks, event ring buffer, and JSON/CSV export.
- **Input System Bridge (`GameplayAbilities.InputSystem`):** Automatically compiles when `com.unity.inputsystem` (`1.0.0+`) is installed. `AbilityInputBridge` binds `InputActionReference` assets (or `Keyboard.current` fallback keys) to abilities with configurable input buffering, keeping `GameplayAbilities.Runtime` zero-dependency.

## Requirements

- Unity `6000.0` or newer
- Zero required external package dependencies
- Optional: `com.unity.inputsystem` (`1.0.0+`) enables `GameplayAbilities.InputSystem` (`AbilityInputBridge`) and is used by default in the sample arena

## Installation

### Local package (`Packages/manifest.json`)

```json
{
  "dependencies": {
    "com.haruchanz64.gameplay-abilities": "file:../Plugins/GameplayAbilities"
  },
  "testables": [
    "com.haruchanz64.gameplay-abilities"
  ]
}
```

## Quick start

1. Open **Tools > Gameplay Abilities > Ability Workbench**.
2. In **Tag Registry & Query**, create a `GameplayTagRegistry` asset and add hierarchical tags (parents are registered automatically).
3. Create an `AttributeSetAsset` (**Assets > Create > GameplayAbilities > Attribute Set**) and define stats such as `MaxHealth`, `Health` (`MaxValueAttributeId = "MaxHealth"`), `Mana`, and `Armor`.
4. Create `GameplayEffectAsset` assets for costs, damage, buffs, or periodic DoTs, and `AbilityDefinitionAsset` assets with `[SerializeReference]` behaviors.
5. Attach `AbilitySystemComponent` to a GameObject and assign your assets, or import the **Sample** from Package Manager and open `GameplayAbilitiesSample.unity`.

## Code examples

### Predict and roll back an ability activation

```csharp
using GameplayAbilities.Runtime.Engine;

PredictionKey key = PredictionKey.CreateNext();
ulong preHash = caster.Runner.ComputeStateHash();

if (caster.Runner.TryActivateAbility(fireballHandle, target.Runner, key, out string reason))
{
    // Later, if server rejects the prediction:
    caster.Runner.RejectPrediction(key);
    target.Runner.RejectPrediction(key);
    bool exactMatch = caster.Runner.ComputeStateHash() == preHash;
}
```

### Write a custom `AbilityBehaviorBase`

```csharp
using System;
using GameplayAbilities.Runtime.Abilities;

[Serializable]
public sealed class DashBurstBehavior : AbilityBehaviorBase
{
    public float Impulse = 12f;

    public override string DisplayName => $"Dash Burst ({Impulse:0.#})";

    public override void OnActivate(AbilityExecutionContext context)
    {
        // Trigger movement impulse from your controller.
    }

    public override AbilityTickStatus OnTick(AbilityExecutionContext context, float deltaTime)
    {
        return AbilityTickStatus.Completed;
    }
}
```

## Architecture & Codebase Guide

See [Documentation~/ARCHITECTURE.md](Documentation~/ARCHITECTURE.md) for the assembly dependency graph, folder map, execution flow, extension points, and test suite.

## License

MIT — see [LICENSE.md](LICENSE.md).
