using System;
using GameplayAbilities.Runtime.Tags;
using UnityEngine;

namespace GameplayAbilities.Runtime.Engine
{
    public enum GameplayCuePhase
    {
        Executed = 0,
        Added = 1,
        Removed = 2
    }

    public readonly struct GameplayCueEvent
    {
        public readonly GameplayTag CueTag;
        public readonly GameplayCuePhase Phase;
        public readonly Vector3 Position;
        public readonly float Magnitude;
        public readonly uint SimulationTick;
        public readonly PredictionKey PredictionKey;

        public GameplayCueEvent(
            GameplayTag cueTag,
            GameplayCuePhase phase,
            Vector3 position,
            float magnitude,
            uint simulationTick,
            PredictionKey predictionKey)
        {
            CueTag = cueTag;
            Phase = phase;
            Position = position;
            Magnitude = magnitude;
            SimulationTick = simulationTick;
            PredictionKey = predictionKey;
        }
    }

    public interface IGameplayCueDispatcher
    {
        void DispatchCue(in GameplayCueEvent cueEvent);
    }
}
