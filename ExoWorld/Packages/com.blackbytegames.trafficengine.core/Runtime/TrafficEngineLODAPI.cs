// Copyright © Blackbyte Games
// TrafficEngine - DOTS Traffic Simulation System
// All rights reserved.

using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace TrafficEngine
{
    /// <summary>
    /// Public API class for controlling Traffic LOD system at runtime.
    /// </summary>
    /// <remarks>
    /// Provides API for:
    /// - Setting custom camera for LOD calculations
    /// - Adjusting LOD distance thresholds
    /// - Manually overriding entity LOD levels
    /// - Enabling/disabling LOD features
    /// </remarks>
    [BurstCompile] // ReSharper disable once InconsistentNaming
    public static class TrafficEngineLODAPI
    {
        /// <summary>
        /// Sets the camera to use for LOD calculations.
        /// </summary>
        /// <param name="world">ECS world containing the LOD system</param>
        /// <param name="camera">Camera to use (null to use Camera.main)</param>
        /// <remarks>
        /// The camera is stored in a managed component and accessed by the camera system.
        /// If null is passed, the system will fall back to Camera.main.
        /// </remarks>
        public static void SetCamera(World world, Camera camera)
        {
            var entityManager = world.EntityManager;
            
            // Find or create managed camera component
            var query = entityManager.CreateEntityQuery(typeof(TrafficLODCameraManaged));
            
            if (query.CalculateEntityCount() == 0)
            {
                // Create new managed component
                var entity = entityManager.CreateEntity();
                var cameraManaged = new TrafficLODCameraManaged { Camera = camera };
                entityManager.AddComponentData(entity, cameraManaged);
                
                #if UNITY_EDITOR
                entityManager.SetName(entity, "Traffic LOD Camera (Managed)");
                #endif
            }
            else
            {
                // Update existing managed component
                var entity = query.GetSingletonEntity();
                var cameraManaged = entityManager.GetComponentData<TrafficLODCameraManaged>(entity);
                cameraManaged.Camera = camera;
                entityManager.SetComponentData(entity, cameraManaged);
            }
            
            query.Dispose();
        }
        
        /// <summary>
        /// Gets the current LOD configuration.
        /// </summary>
        /// <param name="world">ECS world containing the LOD system</param>
        /// <returns>Current LOD config, or default if not found</returns>
        public static TrafficLODConfig GetConfig(World world)
        {
            var entityManager = world.EntityManager;
            var query = entityManager.CreateEntityQuery(typeof(TrafficLODConfig));
            
            if (query.CalculateEntityCount() == 0)
            {
                query.Dispose();
                return TrafficLODConfig.Default;
            }
            
            var config = query.GetSingleton<TrafficLODConfig>();
            query.Dispose();
            return config;
        }
        
        /// <summary>
        /// Sets the LOD configuration.
        /// </summary>
        /// <param name="world">ECS world containing the LOD system</param>
        /// <param name="config">New LOD configuration</param>
        public static void SetConfig(World world, TrafficLODConfig config)
        {
            var entityManager = world.EntityManager;
            var query = entityManager.CreateEntityQuery(typeof(TrafficLODConfig));
            
            if (query.CalculateEntityCount() > 0)
            {
                query.SetSingleton(config);
            }
            
            query.Dispose();
        }
        
        /// <summary>
        /// Updates LOD distance thresholds at runtime.
        /// </summary>
        /// <param name="world">ECS world containing the LOD system</param>
        /// <param name="highDistance">High LOD distance in meters</param>
        /// <param name="mediumDistance">Medium LOD distance in meters</param>
        /// <param name="lowDistance">Low LOD distance in meters</param>
        /// <param name="cullDistance">Cull distance in meters</param>
        public static void SetDistanceThresholds(World world, float highDistance, float mediumDistance, 
            float lowDistance, float cullDistance)
        {
            var config = GetConfig(world);
            config.HighDistanceSq = highDistance * highDistance;
            config.MediumDistanceSq = mediumDistance * mediumDistance;
            SetConfig(world, config);
        }
        
        /// <summary>
        /// Enables or disables the entire LOD system.
        /// </summary>
        /// <param name="world">ECS world containing the LOD system</param>
        /// <param name="enabled">Whether to enable the LOD system</param>
        public static void SetEnabled(World world, bool enabled)
        {
            var config = GetConfig(world);
            config.Enabled = enabled;
            SetConfig(world, config);
        }
        
        /// <summary>
        /// Enables or disables frustum culling.
        /// </summary>
        /// <param name="world">ECS world containing the LOD system</param>
        /// <param name="enabled">Whether to enable frustum culling</param>
        public static void SetFrustumCulling(World world, bool enabled)
        {
            var config = GetConfig(world);
            config.EnableFrustumCulling = enabled;
            SetConfig(world, config);
        }
        
        /// <summary>
        /// Sets the global LOD bias multiplier.
        /// </summary>
        /// <param name="world">ECS world containing the LOD system</param>
        /// <param name="bias">Global bias (0.5 = aggressive, 1.0 = normal, 2.0 = quality)</param>
        /// <remarks>
        /// Affects all distance thresholds. Lower values = more aggressive LOD (better performance).
        /// Higher values = higher quality (worse performance).
        /// </remarks>
        public static void SetGlobalBias(World world, float bias)
        {
            var config = GetConfig(world);
            config.GlobalLODBias = math.max(0.1f, bias); // Clamp to reasonable range
            SetConfig(world, config);
        }
        
        /// <summary>
        /// Manually forces an entity to a specific LOD level.
        /// </summary>
        /// <param name="entityManager">Entity manager</param>
        /// <param name="entity">Entity to control</param>
        /// <param name="level">LOD level to force</param>
        /// <remarks>
        /// Sets the ForceLevel flag and enables appropriate LOD tag.
        /// Entity will maintain this level until ForceLevel flag is cleared.
        /// </remarks>
        public static void ForceEntityLODLevel(EntityManager entityManager, Entity entity, LODLevel level)
        {
            if (!entityManager.HasComponent<TrafficLODData>(entity))
                return;
            
            // Enable appropriate tag
            bool hasHighTag = entityManager.HasComponent<TrafficHighLODTag>(entity);
            bool hasMediumTag = entityManager.HasComponent<TrafficMediumLODTag>(entity);
            bool hasLowTag = entityManager.HasComponent<TrafficLowLODTag>(entity);
            
            if (hasHighTag)
                entityManager.SetComponentEnabled<TrafficHighLODTag>(entity, level == LODLevel.High);
            if (hasMediumTag)
                entityManager.SetComponentEnabled<TrafficMediumLODTag>(entity, level == LODLevel.Medium);
            if (hasLowTag)
                entityManager.SetComponentEnabled<TrafficLowLODTag>(entity, level == LODLevel.Low);
            
            // Set force flag
            var lod = entityManager.GetComponentData<TrafficLODData>(entity);
            lod.Flags |= TrafficLODFlags.ForceLevel;
            entityManager.SetComponentData(entity, lod);
        }
        
        /// <summary>
        /// Clears forced LOD level, allowing automatic LOD calculation to resume.
        /// </summary>
        /// <param name="entityManager">Entity manager</param>
        /// <param name="entity">Entity to release</param>
        public static void ClearForcedLODLevel(EntityManager entityManager, Entity entity)
        {
            if (!entityManager.HasComponent<TrafficLODData>(entity))
                return;
            
            var lod = entityManager.GetComponentData<TrafficLODData>(entity);
            lod.Flags &= ~TrafficLODFlags.ForceLevel;
            entityManager.SetComponentData(entity, lod);
        }
        
        /// <summary>
        /// Sets an entity's importance bias.
        /// </summary>
        /// <param name="entityManager">Entity manager</param>
        /// <param name="entity">Entity to modify</param>
        /// <param name="bias">Importance multiplier (1.0 = normal, 2.0 = keep higher LOD)</param>
        /// <remarks>
        /// Higher bias values make the entity maintain higher LOD levels at greater distances.
        /// Useful for player vehicles or important NPCs.
        /// </remarks>
        public static void SetEntityImportanceBias(EntityManager entityManager, Entity entity, float bias)
        {
            if (!entityManager.HasComponent<TrafficLODData>(entity))
                return;
            
            var lod = entityManager.GetComponentData<TrafficLODData>(entity);
            lod.ImportanceBias = math.max(0.1f, bias);
            entityManager.SetComponentData(entity, lod);
        }
        
        /// <summary>
        /// Gets the current LOD level of an entity by checking enabled tags.
        /// </summary>
        /// <param name="entityManager">Entity manager</param>
        /// <param name="entity">Entity to query</param>
        /// <returns>Current LOD level, or Culled if no tags enabled</returns>
        public static LODLevel GetEntityLODLevel(EntityManager entityManager, Entity entity)
        {
            if (!entityManager.HasComponent<TrafficLODData>(entity))
                return LODLevel.Culled;
            
            if (entityManager.HasComponent<TrafficHighLODTag>(entity) && 
                entityManager.IsComponentEnabled<TrafficHighLODTag>(entity))
                return LODLevel.High;
            
            if (entityManager.HasComponent<TrafficMediumLODTag>(entity) && 
                entityManager.IsComponentEnabled<TrafficMediumLODTag>(entity))
                return LODLevel.Medium;
            
            if (entityManager.HasComponent<TrafficLowLODTag>(entity) && 
                entityManager.IsComponentEnabled<TrafficLowLODTag>(entity))
                return LODLevel.Low;
            
            return LODLevel.Culled;
        }
    }
}