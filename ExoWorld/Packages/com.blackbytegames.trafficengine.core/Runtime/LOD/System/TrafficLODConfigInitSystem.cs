// Copyright © Blackbyte Games
// TrafficEngine - DOTS Traffic Simulation System
// All rights reserved.

using Unity.Burst;
using Unity.Entities;

namespace TrafficEngine
{
    /// <summary>
    /// Initialization system that creates the TrafficLODConfig singleton with default values.
    /// </summary>
    /// <remarks>
    /// Runs once during initialization to create the LOD configuration singleton.
    /// Disables itself after creation since it only needs to run once.
    /// </remarks>
    [UpdateInGroup(typeof(TrafficEngineInitializationSystemGroup))]
    [BurstCompile]
    public partial struct TrafficLODConfigInitSystem : ISystem
    {
        /// <summary>
        /// Creates the LOD config singleton and disables the system.
        /// </summary>
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            // Create singleton entity with default LOD configuration
            var config = TrafficLODConfig.Default;
            config.EnableHysteresis = false;
            var entity = state.EntityManager.CreateEntity();
            state.EntityManager.AddComponentData(entity, config);
                
            #if UNITY_EDITOR
            state.EntityManager.SetName(entity, "Traffic LOD Config (Singleton)");
            #endif
                
            // Disable this system - it only needs to run once
            state.Enabled = false;
        }
    }
}