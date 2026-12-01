// Copyright © Blackbyte Games
// TrafficEngine - DOTS Traffic Simulation System
// All rights reserved.

using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace TrafficEngine
{
    /// <summary>
    /// Updates camera position and frustum planes for LOD calculations.
    /// </summary>
    /// <remarks>
    /// Runs first in TrafficLODSystemGroup to ensure camera data is available
    /// before LOD calculations occur. Extracts frustum planes once per frame
    /// for efficient culling across all entities.
    /// </remarks>
    [UpdateInGroup(typeof(TrafficLODSystemGroup), OrderFirst = true)]
    internal partial class TrafficLODCameraSystem : SystemBase
    {
        private Camera _camera;
        private bool _cameraFound;

        /// <summary>
        /// Initializes system requirements.
        /// </summary>
        protected override void OnCreate()
        {
            RequireForUpdate<TrafficLODConfig>();
        }

        /// <summary>
        /// Updates camera data in LOD config singleton.
        /// </summary>
        protected override void OnUpdate()
        {
            // Find camera on first update or if lost
            if (!_cameraFound || _camera == null)
            {
                FindCamera();
                _cameraFound = _camera != null;
            }

            var config = SystemAPI.GetSingletonRW<TrafficLODConfig>();
            
            if (_camera != null && _camera.isActiveAndEnabled)
            {
                // Update camera position
                config.ValueRW.CameraPosition = _camera.transform.position;
                config.ValueRW.HasValidCamera = true;
                
                // Extract frustum planes for culling
                ExtractFrustumPlanes(_camera, ref config.ValueRW);
            }
            else
            {
                config.ValueRW.HasValidCamera = false;
            }
        }

        /// <summary>
        /// Finds camera from managed component or falls back to Camera.main.
        /// </summary>
        private void FindCamera()
        {
            // Try to get camera from managed component first (for API control)
            if (SystemAPI.ManagedAPI.TryGetSingleton<TrafficLODCameraManaged>(out var cameraManaged) && 
                cameraManaged.Camera != null)
            {
                _camera = cameraManaged.Camera;
                return;
            }
            
            // Fall back to main camera
            _camera = Camera.main;
        }
        
        /// <summary>
        /// Extracts frustum planes from camera for efficient culling.
        /// </summary>
        /// <param name="camera">Source camera to extract planes from</param>
        /// <param name="config">LOD config to store planes in</param>
        /// <remarks>
        /// Frustum planes are pre-computed once per frame and stored in the config singleton.
        /// This avoids recalculating planes for every entity during LOD calculations.
        /// Each plane is normalized for accurate distance testing.
        /// </remarks>
        private void ExtractFrustumPlanes(Camera camera, ref TrafficLODConfig config)
        {
            // Get camera's view-projection matrix
            Matrix4x4 viewProjectionMatrix = camera.projectionMatrix * camera.worldToCameraMatrix;
            
            // Extract the 6 frustum planes from the view-projection matrix
            // Each plane is stored as float4: (normal.x, normal.y, normal.z, distance)
            
            // Left plane: row4 + row1
            config.FrustumPlane0 = ExtractPlane(viewProjectionMatrix, 3, 0);
            
            // Right plane: row4 - row1  
            config.FrustumPlane1 = ExtractPlane(viewProjectionMatrix, 3, 0, true);
            
            // Bottom plane: row4 + row2
            config.FrustumPlane2 = ExtractPlane(viewProjectionMatrix, 3, 1);
            
            // Top plane: row4 - row2
            config.FrustumPlane3 = ExtractPlane(viewProjectionMatrix, 3, 1, true);
            
            // Near plane: row4 + row3
            config.FrustumPlane4 = ExtractPlane(viewProjectionMatrix, 3, 2);
            
            // Far plane: row4 - row3
            config.FrustumPlane5 = ExtractPlane(viewProjectionMatrix, 3, 2, true);
        }
        
        /// <summary>
        /// Extracts and normalizes a frustum plane from view-projection matrix.
        /// </summary>
        /// <param name="matrix">View-projection matrix</param>
        /// <param name="row1">First row index (usually 3 for w component)</param>
        /// <param name="row2">Second row index (0=x, 1=y, 2=z)</param>
        /// <param name="subtract">Whether to subtract instead of add</param>
        /// <returns>Normalized plane as float4</returns>
        private float4 ExtractPlane(Matrix4x4 matrix, int row1, int row2, bool subtract = false)
        {
            float4 plane;
            
            if (subtract)
            {
                plane.x = matrix[row1, 0] - matrix[row2, 0];
                plane.y = matrix[row1, 1] - matrix[row2, 1]; 
                plane.z = matrix[row1, 2] - matrix[row2, 2];
                plane.w = matrix[row1, 3] - matrix[row2, 3];
            }
            else
            {
                plane.x = matrix[row1, 0] + matrix[row2, 0];
                plane.y = matrix[row1, 1] + matrix[row2, 1];
                plane.z = matrix[row1, 2] + matrix[row2, 2]; 
                plane.w = matrix[row1, 3] + matrix[row2, 3];
            }
            
            // Normalize the plane
            float length = math.sqrt(plane.x * plane.x + plane.y * plane.y + plane.z * plane.z);
            if (length > 0.0001f)
            {
                plane /= length;
            }
            
            return plane;
        }
    }
}