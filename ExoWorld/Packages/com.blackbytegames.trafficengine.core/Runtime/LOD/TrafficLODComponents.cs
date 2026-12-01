// Copyright © Blackbyte Games
// TrafficEngine - DOTS Traffic Simulation System
// All rights reserved.

using System;
using Unity.Entities;
using Unity.Mathematics;

namespace TrafficEngine
{
    #region System Group
    
    /// <summary>
    /// System group for traffic LOD calculations.
    /// Runs before TrafficVehicleSystemGroup or TrafficCrowdSystemGroup to ensure LOD levels are determined
    /// before vehicle systems consume them.
    /// </summary>
    [UpdateInGroup(typeof(SimulationSystemGroup), OrderFirst = true)]
    public partial class TrafficLODSystemGroup : ComponentSystemGroup { }
    
    /// <summary>
    /// System group for traffic initialization systems.
    /// </summary>
    [UpdateInGroup(typeof(InitializationSystemGroup))]
    public partial class TrafficEngineInitializationSystemGroup : ComponentSystemGroup { }
    
    #endregion
    
    #region Singleton Components
    
    /// <summary>
    /// Managed component holding camera reference for LOD calculations.
    /// </summary>
    /// <remarks>
    /// Allows external code to set custom camera for LOD distance calculations.
    /// Falls back to Camera.main if not set.
    /// </remarks>
    public class TrafficLODCameraManaged : IComponentData
    {
        public UnityEngine.Camera Camera;
    }
    
    /// <summary>
    /// Singleton configuration for traffic LOD system.
    /// </summary>
    /// <remarks>
    /// Contains camera data, distance thresholds, frustum planes, and culling settings.
    /// Updated each frame by TrafficLODCameraSystem.
    /// </remarks>
    public struct TrafficLODConfig : IComponentData
    {
        // =============================================================================
        // CAMERA DATA
        // =============================================================================
        
        /// <summary>
        /// Camera world position for distance calculations.
        /// </summary>
        public float3 CameraPosition;
        
        /// <summary>
        /// Whether a valid camera is currently set.
        /// </summary>
        public bool HasValidCamera;
        
        // =============================================================================
        // FRUSTUM PLANES (for frustum culling)
        // =============================================================================
        
        /// <summary>
        /// Pre-computed frustum planes for efficient culling.
        /// Plane format: float4(normal.x, normal.y, normal.z, distance)
        /// </summary>
        public float4 FrustumPlane0; // Left
        public float4 FrustumPlane1; // Right
        public float4 FrustumPlane2; // Bottom
        public float4 FrustumPlane3; // Top
        public float4 FrustumPlane4; // Near
        public float4 FrustumPlane5; // Far
        
        // =============================================================================
        // CULLING METHOD CONTROLS
        // =============================================================================
        
        /// <summary>
        /// Enable/disable frustum culling (recommended: always true).
        /// </summary>
        public bool EnableFrustumCulling;
        
        // =============================================================================
        // LOD DISTANCE THRESHOLDS (squared for performance)
        // =============================================================================
        
        /// <summary>
        /// Distance threshold squared for high-detail LOD (e.g., 225 = 15m²).
        /// </summary>
        public float HighDistanceSq;
        
        /// <summary>
        /// Distance threshold squared for medium-detail LOD (e.g., 1600 = 40m²).
        /// </summary>
        public float MediumDistanceSq;
        
        // =============================================================================
        // HYSTERESIS (prevents flickering at LOD boundaries)
        // =============================================================================
        
        /// <summary>
        /// Hysteresis multiplier for LOD transitions (e.g., 1.15 = 15% buffer).
        /// Prevents rapid flickering when entities are near LOD boundaries.
        /// </summary>
        public float HysteresisMultiplier;
        
        /// <summary>
        /// Enable/disable hysteresis (recommended: true).
        /// </summary>
        public bool EnableHysteresis;
        
        // =============================================================================
        // UPDATE FREQUENCIES (frame-based)
        // =============================================================================
        
        /// <summary>
        /// Update frequency for high-detail entities (1 = every frame).
        /// </summary>
        public byte HighUpdateFrequency;
        
        /// <summary>
        /// Update frequency for medium-detail entities (2 = every 2 frames).
        /// </summary>
        public byte MediumUpdateFrequency;
        
        /// <summary>
        /// Update frequency for low-detail entities (4 = every 4 frames).
        /// </summary>
        public byte LowUpdateFrequency;
        
        // =============================================================================
        // GLOBAL CONTROL
        // =============================================================================
        
        /// <summary>
        /// Enable/disable entire LOD system.
        /// </summary>
        public bool Enabled;
        
        /// <summary>
        /// Global LOD bias multiplier for quality adjustment (0.5 = aggressive, 2.0 = quality).
        /// Applied to all distance thresholds.
        /// </summary>
        public float GlobalLODBias;
        
        // =============================================================================
        // DEFAULT CONFIGURATION
        // =============================================================================
        
        /// <summary>
        /// Creates default LOD configuration with reasonable values.
        /// </summary>
        public static TrafficLODConfig Default => new TrafficLODConfig
        {
            // Camera (will be updated by camera system)
            CameraPosition = float3.zero,
            HasValidCamera = false,
            
            // Frustum planes (will be updated by camera system)
            FrustumPlane0 = float4.zero,
            FrustumPlane1 = float4.zero,
            FrustumPlane2 = float4.zero,
            FrustumPlane3 = float4.zero,
            FrustumPlane4 = float4.zero,
            FrustumPlane5 = float4.zero,
            
            // Culling
            EnableFrustumCulling = true,
            
            // Distance thresholds (squared)
            HighDistanceSq = 50f * 50f,      // 50m
            MediumDistanceSq = 120f * 120f,    // 120m
            
            // Hysteresis
            HysteresisMultiplier = 1.15f,
            EnableHysteresis = true,
            
            // Update frequencies
            HighUpdateFrequency = 1,
            MediumUpdateFrequency = 2,
            LowUpdateFrequency = 4,
            
            // Global control
            Enabled = true,
            GlobalLODBias = 1.0f,
        };
    }
    
    #endregion
    
    #region Per-Entity Components
    
    /// <summary>
    /// Per-entity LOD state and control.
    /// </summary>
    /// <remarks>
    /// Attached to entities that need LOD management (vehicles, crowds, etc.).
    /// Updated by TrafficLODSystem each frame based on distance and visibility.
    /// The actual LOD level is determined by which enableable tag is active.
    /// </remarks>
    public struct TrafficLODData : IComponentData
    {
        /// <summary>
        /// Cached distance squared to camera (for debugging/profiling).
        /// </summary>
        public float DistanceSquared;
        
        // =============================================================================
        // UPDATE DISTRIBUTION (temporal spreading)
        // =============================================================================
        
        /// <summary>
        /// Current update frequency in frames (1 = every frame, 2 = every 2 frames, etc.).
        /// Set automatically based on LOD level.
        /// </summary>
        public byte UpdateFrequency;
        
        /// <summary>
        /// Frame offset for temporal distribution (prevents all entities updating same frame).
        /// Deterministically assigned based on entity index.
        /// </summary>
        public byte FrameOffset;
        
        // =============================================================================
        // PER-ENTITY OVERRIDES
        // =============================================================================
        
        /// <summary>
        /// Bounding radius for frustum culling (in meters).
        /// Only used if UseBoundingRadius flag is set.
        /// </summary>
        public float BoundingRadius;
        
        /// <summary>
        /// Importance bias multiplier (1.0 = normal, 2.0 = keep higher LOD).
        /// Allows certain entities (e.g., player vehicle) to maintain higher quality.
        /// </summary>
        public float ImportanceBias;
        
        // =============================================================================
        // CONTROL FLAGS
        // =============================================================================
        
        /// <summary>
        /// Control flags for LOD behavior.
        /// </summary>
        public TrafficLODFlags Flags;
        
        // =============================================================================
        // DEFAULT VALUES
        // =============================================================================
        
        /// <summary>
        /// Creates default LOD component with auto-update enabled.
        /// </summary>
        public static TrafficLODData Default => new TrafficLODData
        {
            DistanceSquared = 0f,
            UpdateFrequency = 1,
            FrameOffset = 0,
            BoundingRadius = 1.0f,
            ImportanceBias = 1.0f,
            Flags = TrafficLODFlags.AutoUpdate,
        };
    }
    
    /// <summary>
    /// Enableable tag component for high-detail LOD entities.
    /// </summary>
    /// <remarks>
    /// Entities with this component enabled will receive full simulation processing.
    /// Use in entity queries with [WithAll(typeof(TrafficHighLODTag))] to filter high-detail systems.
    /// </remarks>
    public struct TrafficHighLODTag : IComponentData, IEnableableComponent { }
    
    /// <summary>
    /// Enableable tag component for medium-detail LOD entities.
    /// </summary>
    /// <remarks>
    /// Entities with this component enabled will receive reduced-frequency processing.
    /// Use in entity queries with [WithAll(typeof(TrafficMediumLODTag))] to filter medium-detail systems.
    /// </remarks>
    public struct TrafficMediumLODTag : IComponentData, IEnableableComponent { }
    
    /// <summary>
    /// Enableable tag component for low-detail LOD entities.
    /// </summary>
    /// <remarks>
    /// Entities with this component enabled will receive minimal processing updates.
    /// Use in entity queries with [WithAll(typeof(TrafficLowLODTag))] to filter low-detail systems.
    /// </remarks>
    public struct TrafficLowLODTag : IComponentData, IEnableableComponent { }
    
    /// <summary>
    /// Per-entity LOD control flags.
    /// </summary>
    [Flags]
    public enum TrafficLODFlags : byte
    {
        None = 0,
        
        /// <summary>
        /// Enable automatic LOD calculation based on distance and visibility.
        /// </summary>
        AutoUpdate = 1 << 0,
        
        /// <summary>
        /// Use custom bounding radius for frustum culling (instead of default 1.0).
        /// </summary>
        UseBoundingRadius = 1 << 1,
        
        /// <summary>
        /// Force specific LOD level, ignore automatic calculation.
        /// </summary>
        ForceLevel = 1 << 2,
        
        /// <summary>
        /// Entity is currently visible (passed frustum culling).
        /// </summary>
        IsVisible = 1 << 3,
    }
    
    #endregion
    
    #region Enums
    
    /// <summary>
    /// LOD level enumeration for external API.
    /// </summary>
    public enum LODLevel : byte
    {
        High,
        Medium,
        Low,
        Culled
    }
    
    #endregion
}