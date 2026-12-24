using System;

namespace GameplayAbilities.Runtime.Engine
{
    public enum AbilitySystemEventType
    {
        Tick = 0,
        AbilityActivated = 1,
        AbilityFailed = 2,
        AbilityEnded = 3,
        AbilityCancelled = 4,
        EffectApplied = 5,
        EffectStacked = 6,
        EffectPeriodicTick = 7,
        EffectRemoved = 8,
        CueDispatched = 9,
        PredictionConfirmed = 10,
        PredictionRejected = 11,
        SnapshotRestored = 12
    }

    [Serializable]
    public readonly struct AbilitySystemEventRecord
    {
        public readonly uint SimulationTick;
        public readonly AbilitySystemEventType EventType;
        public readonly string Summary;
        public readonly PredictionKey PredictionKey;
        public readonly ulong StateHash;

        public AbilitySystemEventRecord(
            uint simulationTick,
            AbilitySystemEventType eventType,
            string summary,
            PredictionKey predictionKey,
            ulong stateHash)
        {
            SimulationTick = simulationTick;
            EventType = eventType;
            Summary = summary ?? string.Empty;
            PredictionKey = predictionKey;
            StateHash = stateHash;
        }
    }
}
