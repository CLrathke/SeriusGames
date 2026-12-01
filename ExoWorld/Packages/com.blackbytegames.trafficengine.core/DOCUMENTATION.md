# Traffic Engine - Core — Developer Documentation

**Blackbyte Games** | Shared Foundation for the Traffic Engine Suite  
© Blackbyte Games. All rights reserved.

---

## Table of Contents

1. [Overview](#overview)
2. [Prerequisites & Dependencies](#prerequisites--dependencies)
3. [Initial Setup](#initial-setup)
4. [LaneGraph ECS Integration](#lanegraph-ecs-integration)
5. [LOD System](#lod-system)
6. [Public API Reference](#public-api-reference)
7. [Architecture Notes](#architecture-notes)
8. [Important Notes & Best Practices](#important-notes--best-practices)

---

## Overview

Traffic Engine - Core is the foundation of the Traffic Engine suite. It provides two key runtime systems that are consumed by Traffic Engine - Vehicle and Traffic Engine - Crowd plugin built on top of the Traffic Engine infrastructure:

- **LaneGraph ECS Integration** — bridges LaneGraph runtime data into ECS blob assets, making lane spline geometry, connection topology, lane tags, and live traffic signal states available to Burst-compiled simulation jobs with zero managed overhead
- **Four-Tier LOD System** — classifies all LOD-eligible entities by camera distance, frustum visibility, per-entity importance bias, and optional forced overrides; designed to be consumed by any simulation system that needs to vary processing frequency or detail by distance

Both systems live under the `TrafficEngine` namespace. They are designed to remain stable and backward-compatible so downstream plugins can rely on them as a versioned contract.

---

## Prerequisites & Dependencies

### Required Packages

| Package                                         | Notes                                            |
|-------------------------------------------------|--------------------------------------------------|
| `com.unity.entities`                            | DOTS framework — ECS, jobs, Burst                |
| `com.unity.entities.graphics`                   | DOTS rendering                                   |
| `com.unity.burst`                               | Burst compiler                                   |
| `com.unity.collections`                         | Native collections                               |
| `com.unity.mathematics`                         | High-performance math                            |
| `com.blackbytegames.lanegraph` **(Lane Graph)** | Unity Asset Store — lane graph & lane navigation |

### Supported Unity Versions

Unity 6000.0 or higher.

### Import Order

To avoid compilation errors, import packages in the following order:

1. Lane Graph (Asset Store)
2. `com.unity.entities`
3. `com.unity.entities.graphics`
4. `com.unity.burst`
5. Traffic Engine - Core

---

## Initial Setup

Traffic Engine - Core is infrastructure-only — it has no authoring components or prefabs of its own. Once the package is installed and its dependencies are satisfied, the `TrafficLaneGraphSingletonSystem` and `TrafficLODSystem` activate automatically through the default world bootstrapping. No additional scene setup is required for Core itself.

If you are using Traffic Engine - Vehicle, refer to the Vehicle documentation for the combined setup flow. If you are building your own plugin on top of Core, the sections below describe exactly what each system provides and how to consume it.

---

## LaneGraph ECS Integration

### Overview

`TrafficLaneGraphSingletonSystem` runs in `TrafficEngineInitializationSystemGroup` (a group inside `InitializationSystemGroup`). On its first update it reads the LaneGraph runtime data and bakes two blob assets into ECS singletons that are safe to access from Burst-compiled jobs:

| Singleton | Contents | Rebuild trigger |
|---|---|---|
| `TrafficLaneGraphData` | Lane spline points, connection indices, lane tags, intersection flags, lane count | LaneGraph reload |
| `TrafficLaneGraphStateData` | Per-lane traffic signal and stop-sign states, signal phase timers | Signal state change |

The geometry and state blobs are kept separate so that high-frequency signal updates do not force a full geometry rebuild.

### Accessing Lane Data From a System

```csharp
// In OnCreate — registers the requirement so OnUpdate is gated
state.RequireForUpdate<TrafficLaneGraphData>();

// In OnUpdate
var laneGraph = SystemAPI.GetSingleton<TrafficLaneGraphData>();
ref var geometry = ref laneGraph.Geometry.Value;

// Iterate lane spline points
for (int i = 0; i < geometry.LaneCount; i++)
{
    ref var points = ref geometry.Lanes[i].SplinePoints;
    // ...
}
```

### Accessing Lane State From a System

```csharp
state.RequireForUpdate<TrafficLaneGraphStateData>();

var laneState = SystemAPI.GetSingleton<TrafficLaneGraphStateData>();
ref var states = ref laneState.States.Value;
bool isOpen = states.LaneStates[laneIndex].IsOpen;
```

### `TrafficLaneGraphUtility`

A set of Burst-compatible static helpers used internally by Vehicle simulation systems and available to any consumer:

```csharp
// Project a world position onto a lane spline, returning the nearest point and distance along the spline
TrafficLaneGraphUtility.ProjectOntoLane(ref geometry, laneIndex, worldPos, out float3 nearest, out float distAlongLane);

// Sample a world position at a given distance along a lane spline
TrafficLaneGraphUtility.SampleLanePosition(ref geometry, laneIndex, distAlongLane, out float3 worldPos, out quaternion rotation);

// Get the connection count for a lane
int count = TrafficLaneGraphUtility.GetOutgoingConnectionCount(ref geometry, laneIndex);
```

---

## LOD System

The LOD system runs in `TrafficLODSystemGroup`, an `OrderFirst` group inside `SimulationSystemGroup`. It always executes before any consumer simulation group.

### Four LOD Tiers

| Tag | Level | Default distance |
|---|---|---|
| `TrafficHighLODTag` enabled | High | 0 – 50 m |
| `TrafficMediumLODTag` enabled | Medium | 50 – 120 m |
| `TrafficLowLODTag` enabled | Low | > 120 m |
| All tags disabled | Culled / Off | Outside frustum or beyond cull distance |

The Off/Culled state uses `WithNone<TrafficHighLODTag, TrafficMediumLODTag, TrafficLowLODTag>` — no additional tag is added when transitioning to this state, keeping the archetype unchanged and avoiding structural changes on cull.

### LOD Configuration — `TrafficLODConfig`

`TrafficLODCameraSystem` updates this singleton each frame before `TrafficLODSystem` runs:

| Field | Description |
|---|---|
| `CameraPosition` | World-space camera position used for distance-squared comparisons |
| `HighDistanceSq` | Squared distance threshold for High→Medium transition |
| `MediumDistanceSq` | Squared distance threshold for Medium→Low transition |
| `EnableFrustumCulling` | When true, entities outside the frustum are pushed to a lower tier |
| `GlobalLODBias` | Multiplier applied to all thresholds — 0.5 = aggressive, 1.0 = default, 2.0 = quality |
| `Enabled` | Global on/off; when false the system skips all classification |

### Per-Entity LOD Components

| Component | Description |
|---|---|
| `TrafficLODData` | Per-entity LOD state — current tier, importance bias |
| `TrafficForcedLODLevel` | Optional; when present, overrides distance classification for this entity |

### Consuming LOD Tiers in a Simulation System

```csharp
// High LOD job — entities that are in full detail range
[BurstCompile]
partial struct HighLODJob : IJobEntity
{
    void Execute([WithAll(typeof(TrafficHighLODTag))] ...){ ... }
}

// Low LOD job — every 2 frames via FrameCounter modulo
[BurstCompile]
partial struct LowLODJob : IJobEntity
{
    public uint FrameCounter;
    void Execute([WithAll(typeof(TrafficLowLODTag))] ...)
    {
        if (FrameCounter % 2 != 0) return;
        // ...
    }
}
```

---

## Public API Reference

Both API classes are in the `TrafficEngine` namespace.

### `TrafficEngineLaneGraphAPI`

Managed-only (the `BlobAssetReference` fields in `TrafficLaneGraphData` prevent class-level `[BurstCompile]`). Use for event-driven or setup-time queries — not per-frame hot paths.

#### Lane Metadata

```csharp
bool isIntersection = TrafficEngineLaneGraphAPI.IsIntersectionLane(world, laneIndex);
bool hasTag         = TrafficEngineLaneGraphAPI.TryGetLaneTags(world, laneIndex, out LaneTags tags);
int  laneCount      = TrafficEngineLaneGraphAPI.GetLaneCount(world);
```

#### Connection Queries

```csharp
TrafficEngineLaneGraphAPI.TryGetLaneConnections(world, laneIndex, resultList);
```

#### Dynamic Lane State

```csharp
TrafficEngineLaneGraphAPI.TryGetLaneState(world, laneIndex, out LaneState laneState);
```

#### Spatial Query

```csharp
bool found = TrafficEngineLaneGraphAPI.TryGetNearestLane(
    world, worldPosition, LaneTags.Default, out int laneIndex, out float distanceMeters);
```

> **Performance note:** `TryGetNearestLane` is an O(n × p) search across all lane spline points. Use for setup, one-off queries, or infrequent event-driven lookups — never on a per-frame hot path.

---

### `TrafficEngineLODAPI`

Burst-compatible. All methods that accept `World` perform `GetSingleton` internally. Per-entity overloads accept `EntityManager` directly.

#### Camera

```csharp
TrafficEngineLODAPI.SetCamera(World world, Camera camera);
```

#### Distance Thresholds

```csharp
TrafficEngineLODAPI.SetDistanceThresholds(world, highDist, mediumDist, lowDist, cullDist);
```

#### Global Bias

```csharp
// 0.5 = aggressive culling, 1.0 = default, 2.0 = quality
TrafficEngineLODAPI.SetGlobalBias(world, float bias);
```

#### Frustum Culling

```csharp
TrafficEngineLODAPI.SetFrustumCulling(world, bool enabled);
```

#### Global Enable / Disable

```csharp
TrafficEngineLODAPI.SetEnabled(world, bool enabled);
```

#### Per-Entity Control

```csharp
// Force a specific tier regardless of distance
TrafficEngineLODAPI.ForceEntityLODLevel(entityManager, entity, LODLevel.High);
TrafficEngineLODAPI.ClearForcedLODLevel(entityManager, entity);

// Bias — >1.0 keeps the entity at a higher tier at greater distances
TrafficEngineLODAPI.SetEntityImportanceBias(entityManager, entity, float bias);

// Query
LODLevel current = TrafficEngineLODAPI.GetEntityLODLevel(entityManager, entity);
```

`SetEntityImportanceBias` is useful for entities that should maintain higher-quality simulation at distances beyond the default threshold — for example, a player-adjacent escort vehicle.

---

## Architecture Notes

### System Group Order

```
// InitializationSystemGroup
  TrafficEngineInitializationSystemGroup
    TrafficLaneGraphSingletonSystem

// SimulationSystemGroup
  TrafficLODSystemGroup               (OrderFirst)
    TrafficLODCameraSystem
    TrafficLODSystem
```

### Blob Asset Lifecycle

The geometry blob is created once on initialization and disposed only if `TrafficLaneGraphSingletonSystem` detects a full graph reload. The state blob is disposed and recreated on every signal phase change. Consumer systems should never cache blob references across frames — always read from the singleton each `OnUpdate`.

### Namespace

All Core types live in the `TrafficEngine` namespace. Types belonging to Traffic Engine - Vehicle live in `TrafficEngine.Vehicle`. There is no cross-namespace dependency from Core into Vehicle.

---

## Important Notes & Best Practices

### Gate Systems on `TrafficLaneGraphData`

Any system that reads lane data should call `state.RequireForUpdate<TrafficLaneGraphData>()` in `OnCreate`. The singleton is not present until `TrafficLaneGraphSingletonSystem` completes its first update, which requires LaneGraph to be initialized. Systems that skip this guard and call `GetSingleton` before the singleton exists will throw in the Editor.

### Never Cache Blob References Across Frames

`TrafficLaneGraphStateData` is recreated on signal changes. Caching `ref` to internal blob arrays beyond a single `OnUpdate` will result in reads from disposed memory. Always re-fetch the singleton.

### `TryGetNearestLane` Is Not Suitable for Hot Paths

This method creates and disposes an `EntityQuery` internally each call. For per-frame spatial lookups inside systems, access `TrafficLaneGraphData` directly via `SystemAPI.GetSingleton` and walk the spline point arrays manually.

### LOD API Calls Are Main-Thread Only

`TrafficEngineLODAPI` methods that accept `World` route through `GetSingleton`, which requires the main thread or a system's `OnUpdate` context. Do not call them from worker threads or Burst jobs.
