# 14 — Client rendering

The spectator client is `src/client/` — React + Vite + Three.js via
`@react-three/fiber` and `@react-three/drei`. One canvas, orthographic
top-down, instanced meshes for everything.

## Entry points

- [`App.tsx`](../src/client/src/App.tsx) — root component. Owns the
  SignalR lifecycle, tick handler, leaderboard polling, and passes a
  handle into `MapRenderer`.
- [`MapRenderer.tsx`](../src/client/src/components/MapRenderer.tsx) —
  the canvas and everything inside it.
- [`services/gameConnection.ts`](../src/client/src/services/gameConnection.ts) —
  SignalR connection + callbacks.
- [`utils/colors.ts`](../src/client/src/utils/colors.ts) — terrain and
  per-player colour logic.

## How data flows in

1. On mount, `App.tsx` calls `connect()` (SignalR) and
   `fetchWorldState()` (HTTP `GET /api/world`).
2. The world state seeds `tilesRef` via `MapRenderer.applyWorldState`.
3. Tick deltas arrive as `"TickResult"` events → `applyTick`:
   - Each tile in `ChangedTiles` updates the tile InstancedMesh.
   - `agentsRef.current = tick.agents` — full swap.
   - `updateSecondaryLayers` rebuilds the structure and loot lists.
4. Every few seconds `fetchLeaderboard()` fires; the sidebar re-renders.

All state lives in **refs, not React state**, except for a handful of
counters that exist solely to re-trigger `useEffect` recomputation. This
is deliberate — React reconciling 40 000 tiles on every tick would be
catastrophic.

## The render layers

Each layer is an `<InstancedMesh>` sized to its maximum. Per-tick the
layer writes matrices / colours into the reserved slots.

| Layer | Geometry | Max instances | Constant |
|---|---|---|---|
| Tiles | `BoxGeometry(1, 1, 1)` | 40 000 | `TOTAL_TILES` |
| Agent particles | `BoxGeometry(1, 1, 1)` | 512 × 10 = 5120 | `MAX_PARTICLES` |
| Agent cores | `BoxGeometry(1, 1, 1)` | 512 | `MAX_AGENTS` |
| Structures | `CylinderGeometry(0.5, 0.5, 1, 6)` | 1024 | `MAX_STRUCTURES` |
| Loot | `OctahedronGeometry(1, 0)` | 2048 | `MAX_LOOT` |

### Tiles (`TileLayerDirect`)

Built once when the initial world arrives (`worldReady` flag). Subsequent
tile changes overwrite a single slot per changed tile — `applyTick`
walks `ChangedTiles` and calls `mesh.setMatrixAt(idx, ...)` +
`mesh.setColorAt(idx, ...)`. Heights vary by terrain (see
`getTerrainHeight`): mountains 0.9, forests 0.35, resource nodes 0.25,
plains 0.08 — this is what gives the map its silhouette.

### Agents — two layers

- **`AgentCoreLayer`** — one glowing box per agent, pulsing and slowly
  rotating. Coloured with the player's colour.
- **`AgentLayer`** — 10 small orbiting particles per agent, also
  coloured per player. Positions are `sin`/`cos` of an angular
  phase + wobble, per-particle seeds cached in a `Float32Array`.

Both update in `useFrame` (every rendered frame, ~60 Hz).

### Agent labels

`AgentLabelLayer` uses drei's `<Html>` billboard to render a small DOM
badge above each agent — player-coloured dot, agent name, rounded
corners. Capped at 64 labels to keep the DOM lean. Throttled to ~10 Hz
via `useFrame` so labels follow moving agents without burning frames.

Notable: `distanceFactor` *must not* be set with an orthographic
camera — it would rescale labels weirdly at different zooms. The
default screen-space mode is what we want.

### Loot

Gold octahedron gems. They bob (`sin(t*2.5 + i*0.9)`) and spin on Y so
they're visible even from directly overhead.

## Per-player colours

Golden-angle assignment in
[`utils/colors.ts`](../src/client/src/utils/colors.ts):

```
hue = (N × 137.508°) mod 360     // N = order-of-first-sight
```

Hashing by player ID (what we started with) produces near-identical hues
for player IDs with a shared prefix. Golden-angle stepping guarantees
any small set of players gets maximally-separated hues.

The `getPlayerColorHex` helper returns the same colour as a CSS string
for HTML overlays (labels, sidebar).

## Performance gotchas

- **Don't `setState` per tick** with huge payloads — use refs. If you
  need to re-render, add a tick-version counter and bump it.
- **Instanced colours require `mesh.instanceColor.needsUpdate = true`**
  after writes. Easy to forget.
- **`frustumCulled={false}`** on every instanced mesh because instance
  bounds aren't computed — without it the mesh pops out when the
  centroid leaves the camera.
- Antialiasing is off (`gl={{ antialias: false }}`) for performance.
  Fog + emissive materials carry the visual weight instead.

## Things that are *not* reactive to the tick

- **Camera** — fixed at `(MAP/2, 150, MAP/2+10)` looking down; pan/zoom
  via `MapControls`, no rotation.
- **Lighting** — static hemisphere + two directional lights.
- **Ground halo** — an oversized dark-blue plane behind the map so
  tiles don't float against pure background colour.

These are set up in `SceneContent` once and never touched again.
