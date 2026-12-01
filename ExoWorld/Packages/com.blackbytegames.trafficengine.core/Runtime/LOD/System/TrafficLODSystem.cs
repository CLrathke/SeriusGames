// Copyright © Blackbyte Games
// TrafficEngine - DOTS Traffic Simulation System
// All rights reserved.

using System.Runtime.CompilerServices;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace TrafficEngine
{
    /// <summary>
    /// Main LOD calculation system - determines LOD levels based on distance and visibility.
    /// </summary>
    /// <remarks>
    /// Runs after camera system to ensure camera data is updated.
    /// Uses parallel job to efficiently process potentially thousands of entities.
    /// Implements temporal distribution to spread LOD updates across multiple frames.
    /// Enables/disables LOD tag components based on calculated LOD level.
    /// </remarks>
    [BurstCompile]
    [UpdateInGroup(typeof(TrafficLODSystemGroup))]
    [UpdateAfter(typeof(TrafficLODCameraSystem))]
    public partial struct TrafficLODSystem : ISystem
    {
        private uint _frameCounter;
        
        // Enableable component lookups
        private ComponentLookup<TrafficHighLODTag> _highLODTypeHandle;
        private ComponentLookup<TrafficMediumLODTag> _mediumLODTypeHandle;
        private ComponentLookup<TrafficLowLODTag> _lowLODTypeHandle;
        
        /// <summary>
        /// Initializes system requirements.
        /// </summary>
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<TrafficLODConfig>();
            state.RequireForUpdate<TrafficLODData>();
            
            // Initialize enableable component lookups for LOD state management
            _highLODTypeHandle = state.GetComponentLookup<TrafficHighLODTag>();
            _mediumLODTypeHandle = state.GetComponentLookup<TrafficMediumLODTag>();
            _lowLODTypeHandle = state.GetComponentLookup<TrafficLowLODTag>();
        }
        
        /// <summary>
        /// Updates LOD levels for all entities with TrafficLODComponent.
        /// </summary>
        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var config = SystemAPI.GetSingleton<TrafficLODConfig>();
            
            // Skip if LOD system is disabled
            if (!config.Enabled)
                return;
            
            // Skip if no valid camera
            if (!config.HasValidCamera)
                return;
            
            _frameCounter++;
            
            // Update component lookups each frame for safety checks
            _highLODTypeHandle.Update(ref state);
            _mediumLODTypeHandle.Update(ref state);
            _lowLODTypeHandle.Update(ref state);
            
            var job = new TrafficLODCalculationJob
            {
                Config = config,
                CurrentFrame = _frameCounter,
                HighLODLookup = _highLODTypeHandle,
                MediumLODLookup = _mediumLODTypeHandle,
                LowLODLookup = _lowLODTypeHandle,
            };
            
            state.Dependency = job.ScheduleParallel(state.Dependency);
        }
    }

    /// <summary>
    /// Job that calculates LOD level for each entity based on distance and visibility.
    /// Enables/disables appropriate LOD tag components.
    /// </summary>
    [BurstCompile]
    partial struct TrafficLODCalculationJob : IJobEntity
    {
        [ReadOnly] public TrafficLODConfig Config;
        [ReadOnly] public uint CurrentFrame;
        
        [NativeDisableParallelForRestriction] public ComponentLookup<TrafficHighLODTag> HighLODLookup;
        [NativeDisableParallelForRestriction] public ComponentLookup<TrafficMediumLODTag> MediumLODLookup;
        [NativeDisableParallelForRestriction] public ComponentLookup<TrafficLowLODTag> LowLODLookup;
        
        /// <summary>
        /// Executes LOD calculation for a single entity.
        /// </summary>
        /// <param name="entity">Entity being processed</param>
        /// <param name="lod">LOD component to update</param>
        /// <param name="transform">Entity world transform</param>
        private void Execute(Entity entity, ref TrafficLODData lod, in LocalToWorld transform)
        {
            // Skip if not auto-updating
            if ((lod.Flags & TrafficLODFlags.AutoUpdate) == 0)
                return;
            
            // Skip if forced level
            if ((lod.Flags & TrafficLODFlags.ForceLevel) != 0)
                return;
            
            // Check if time to update (temporal distribution)
            if (!ShouldUpdateThisFrame(lod, CurrentFrame))
                return;
            
            // Get current LOD level from enabled tags
            var currentLevel = GetCurrentLODLevel(entity);
            
            // Step 1: Frustum culling (cheapest, do first)
            if (Config.EnableFrustumCulling)
            {
                float radius = (lod.Flags & TrafficLODFlags.UseBoundingRadius) != 0 
                    ? lod.BoundingRadius 
                    : 1.0f;
                
                if (!IsInFrustum(transform.Position, radius))
                {
                    // Culled - disable all LOD tags
                    SetLODLevel(entity, LODLevel.Culled);
                    lod.Flags &= ~TrafficLODFlags.IsVisible;
                    return;
                }
                
                lod.Flags |= TrafficLODFlags.IsVisible;
            }
            
            // Step 2: Calculate distance
            float distanceSq = math.distancesq(Config.CameraPosition, transform.Position);
            lod.DistanceSquared = distanceSq;
            
            // Apply importance bias and global bias
            float biasedDistanceSq = distanceSq / (lod.ImportanceBias * lod.ImportanceBias * 
                                                    Config.GlobalLODBias * Config.GlobalLODBias);
            
            // Step 3: Select LOD level based on distance
            LODLevel newLevel = SelectLODFromDistance(biasedDistanceSq, currentLevel);
            
            // Apply LOD change
            if (newLevel != currentLevel)
            {
                SetLODLevel(entity, newLevel);
                lod.UpdateFrequency = GetUpdateFrequency(newLevel);
                AssignFrameOffset(ref lod, entity);
            }
        }
        
        /// <summary>
        /// Gets current LOD level by checking which tag is enabled.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private LODLevel GetCurrentLODLevel(Entity entity)
        {
            if (HighLODLookup.IsComponentEnabled(entity))
                return LODLevel.High;
            if (MediumLODLookup.IsComponentEnabled(entity))
                return LODLevel.Medium;
            if (LowLODLookup.IsComponentEnabled(entity))
                return LODLevel.Low;
            return LODLevel.Culled;
        }
        
        /// <summary>
        /// Enables the appropriate LOD tag and disables others.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void SetLODLevel(Entity entity, LODLevel level)
        {
            HighLODLookup.SetComponentEnabled(entity, level == LODLevel.High);
            MediumLODLookup.SetComponentEnabled(entity, level == LODLevel.Medium);
            LowLODLookup.SetComponentEnabled(entity, level == LODLevel.Low);
        }
        
        /// <summary>
        /// Checks if entity should update LOD this frame based on temporal distribution.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool ShouldUpdateThisFrame(in TrafficLODData lod, uint frame)
        {
            if (lod.UpdateFrequency == 0)
                return false;
            
            return (frame + lod.FrameOffset) % lod.UpdateFrequency == 0;
        }
        
        /// <summary>
        /// Tests if a point is inside the camera frustum.
        /// </summary>
        /// <param name="position">World position to test</param>
        /// <param name="radius">Bounding radius for boundary expansion</param>
        /// <returns>True if point is inside frustum</returns>
        /// <remarks>
        /// Unrolled plane tests provide better performance than loop iteration.
        /// Each test checks if the point is on the positive side of the plane.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool IsInFrustum(float3 position, float radius)
        {
            // Test all six frustum planes - point must be inside all
            return math.dot(Config.FrustumPlane0.xyz, position) + Config.FrustumPlane0.w >= -radius &&
                   math.dot(Config.FrustumPlane1.xyz, position) + Config.FrustumPlane1.w >= -radius &&
                   math.dot(Config.FrustumPlane2.xyz, position) + Config.FrustumPlane2.w >= -radius &&
                   math.dot(Config.FrustumPlane3.xyz, position) + Config.FrustumPlane3.w >= -radius &&
                   math.dot(Config.FrustumPlane4.xyz, position) + Config.FrustumPlane4.w >= -radius &&
                   math.dot(Config.FrustumPlane5.xyz, position) + Config.FrustumPlane5.w >= -radius;
        }
        
        /// <summary>
        /// Selects LOD level based on distance with optional hysteresis.
        /// </summary>
        /// <param name="distanceSq">Distance squared to camera (with bias applied)</param>
        /// <param name="currentLevel">Current LOD level</param>
        /// <returns>New LOD level</returns>
        /// <remarks>
        /// Hysteresis prevents rapid flickering when entities are near LOD boundaries.
        /// The threshold is adjusted based on the current level to create a buffer zone.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private LODLevel SelectLODFromDistance(float distanceSq, LODLevel currentLevel)
        {
            if (!Config.EnableHysteresis)
            {
                // No hysteresis - simple threshold check
                if (distanceSq <= Config.HighDistanceSq)
                    return LODLevel.High;
                if (distanceSq <= Config.MediumDistanceSq)
                    return LODLevel.Medium;

                return LODLevel.Low;
            }
            
            // With hysteresis - prevent flickering at boundaries
            float h = Config.HysteresisMultiplier;
            float hSq = h * h;
            
            // Adjust thresholds based on current level and transition direction
            float highThreshold = Config.HighDistanceSq;
            float mediumThreshold = Config.MediumDistanceSq;
            
            // Apply hysteresis buffer based on current level
            // Makes it harder to downgrade, easier to upgrade
            if (currentLevel == LODLevel.High)
            {
                // Need to be further to downgrade
                highThreshold *= hSq;
            }
            else if (currentLevel == LODLevel.Medium)
            {
                // Easier to upgrade, harder to downgrade
                highThreshold /= hSq;
                mediumThreshold *= hSq;
            }
            else if (currentLevel == LODLevel.Low)
            {
                // Easier to upgrade
                mediumThreshold /= hSq;
            }
            
            // Apply thresholds with hysteresis
            if (distanceSq <= highThreshold)
                return LODLevel.High;
            if (distanceSq <= mediumThreshold)
                return LODLevel.Medium;

            return LODLevel.Culled;
        }
        
        /// <summary>
        /// Gets update frequency based on LOD level.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private byte GetUpdateFrequency(LODLevel level)
        {
            return level switch
            {
                LODLevel.High => Config.HighUpdateFrequency,
                LODLevel.Medium => Config.MediumUpdateFrequency,
                LODLevel.Low => Config.LowUpdateFrequency,
                _ => 0, // Culled entities don't update
            };
        }
        
        /// <summary>
        /// Assigns deterministic frame offset for temporal distribution.
        /// </summary>
        /// <param name="lod">LOD component to update</param>
        /// <param name="entity">Entity for deterministic offset calculation</param>
        /// <remarks>
        /// Spreads entity updates across multiple frames to prevent spikes.
        /// Uses entity index for deterministic, stable offset assignment.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void AssignFrameOffset(ref TrafficLODData lod, Entity entity)
        {
            if (lod.UpdateFrequency <= 1)
            {
                lod.FrameOffset = 0;
                return;
            }
            
            // Deterministic offset based on entity index
            uint hash = (uint)entity.Index;
            lod.FrameOffset = (byte)(hash % lod.UpdateFrequency);
        }
    }
}