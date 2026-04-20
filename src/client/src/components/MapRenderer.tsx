import { useRef, useEffect, useMemo, useCallback, useState, memo } from 'react';
import { Canvas, useThree, useFrame } from '@react-three/fiber';
import { MapControls, Html } from '@react-three/drei';
import {
  InstancedMesh,
  BoxGeometry,
  MeshStandardMaterial,
  MeshBasicMaterial,
  CylinderGeometry,
  OctahedronGeometry,
  Object3D,
  Color,
} from 'three';
import type { Tile, Agent, TickResult, WorldState } from '../types/game';
import { TerrainType } from '../types/game';
import { getTileColor, getTerrainHeight, getPlayerColor, getPlayerColorHex } from '../utils/colors';

const MAP_SIZE = 200;
const TOTAL_TILES = MAP_SIZE * MAP_SIZE;
const MAX_AGENTS = 512;
const MAX_STRUCTURES = 1024;
const MAX_LOOT = 2048;
const PARTICLES_PER_AGENT = 10;
const MAX_PARTICLES = MAX_AGENTS * PARTICLES_PER_AGENT;

const _dummy = new Object3D();
const _color = new Color();
const _tmpColor = new Color();

function tileIndex(x: number, y: number): number {
  return y * MAP_SIZE + x;
}

interface AgentLayerProps {
  agentsRef: React.MutableRefObject<Agent[]>;
  agentCount: number;
}

function AgentLayer({ agentsRef, agentCount }: AgentLayerProps) {
  const meshRef = useRef<InstancedMesh>(null);

  const particleSeeds = useMemo(() => {
    const seeds = new Float32Array(PARTICLES_PER_AGENT * 4);
    for (let p = 0; p < PARTICLES_PER_AGENT; p++) {
      seeds[p * 4 + 0] = Math.random() * Math.PI * 2;      // phase
      seeds[p * 4 + 1] = 0.55 + Math.random() * 0.55;      // orbit radius
      seeds[p * 4 + 2] = 1.5 + Math.random() * 1.5;        // angular speed
      seeds[p * 4 + 3] = 0.25 + Math.random() * 0.45;      // vertical offset
    }
    return seeds;
  }, []);

  useFrame(({ clock }) => {
    if (!meshRef.current) return;
    const mesh = meshRef.current;
    const agents = agentsRef.current;
    const t = clock.elapsedTime;

    const visible = agents.length * PARTICLES_PER_AGENT;
    mesh.count = visible;

    for (let i = 0; i < agents.length; i++) {
      const agent = agents[i];
      const base = getPlayerColor(agent.ownerId);
      const agentSeed = i * 0.37;

      for (let p = 0; p < PARTICLES_PER_AGENT; p++) {
        const s = p * 4;
        const phase = particleSeeds[s] + agentSeed;
        const radius = particleSeeds[s + 1];
        const speed = particleSeeds[s + 2];
        const yBase = particleSeeds[s + 3];

        const angle = t * speed + phase;
        const wobble = Math.sin(t * 2.3 + phase) * 0.2;
        const ox = Math.cos(angle) * (radius + wobble);
        const oz = Math.sin(angle) * (radius + wobble);
        const oy = yBase + 0.35 + Math.sin(t * 3.1 + phase) * 0.28;

        // Scale pulses per-particle so the cloud "breathes".
        const scale = 0.14 + Math.sin(t * 4 + phase) * 0.04;

        _dummy.position.set(agent.x + ox, oy, agent.y + oz);
        _dummy.rotation.set(angle, angle * 0.7, 0);
        _dummy.scale.set(scale, scale, scale);
        _dummy.updateMatrix();
        mesh.setMatrixAt(i * PARTICLES_PER_AGENT + p, _dummy.matrix);

        // Outer particles get a brighter highlight; inner ones closer to base.
        _tmpColor.copy(base);
        const boost = 0.15 + (p / PARTICLES_PER_AGENT) * 0.55;
        _tmpColor.offsetHSL(0, 0.05, boost * 0.15);
        mesh.setColorAt(i * PARTICLES_PER_AGENT + p, _tmpColor);
      }
    }

    mesh.instanceMatrix.needsUpdate = true;
    if (mesh.instanceColor) mesh.instanceColor.needsUpdate = true;
  });

  useEffect(() => {}, [agentCount]);

  const geometry = useMemo(() => new BoxGeometry(1, 1, 1), []);
  const material = useMemo(
    () =>
      new MeshStandardMaterial({
        emissive: new Color('#ffffff'),
        emissiveIntensity: 0.9,
        roughness: 0.4,
        metalness: 0.1,
        toneMapped: false,
      }),
    []
  );

  return (
    <instancedMesh
      ref={meshRef}
      args={[geometry, material, MAX_PARTICLES]}
      frustumCulled={false}
    />
  );
}

interface AgentCoreLayerProps {
  agentsRef: React.MutableRefObject<Agent[]>;
  agentCount: number;
}

/** A glowing core cube at each agent's position — the "body" inside the particle cloud. */
function AgentCoreLayer({ agentsRef, agentCount }: AgentCoreLayerProps) {
  const meshRef = useRef<InstancedMesh>(null);

  useFrame(({ clock }) => {
    if (!meshRef.current) return;
    const mesh = meshRef.current;
    const agents = agentsRef.current;
    mesh.count = agents.length;
    const t = clock.elapsedTime;

    for (let i = 0; i < agents.length; i++) {
      const agent = agents[i];
      const pulse = 0.42 + Math.sin(t * 3 + i * 0.6) * 0.06;
      _dummy.position.set(agent.x, 0.55, agent.y);
      _dummy.rotation.set(t * 0.8 + i, t * 0.6 + i * 0.5, 0);
      _dummy.scale.set(pulse, pulse, pulse);
      _dummy.updateMatrix();
      mesh.setMatrixAt(i, _dummy.matrix);

      _tmpColor.copy(getPlayerColor(agent.ownerId));
      _tmpColor.offsetHSL(0, 0, 0.15);
      mesh.setColorAt(i, _tmpColor);
    }

    mesh.instanceMatrix.needsUpdate = true;
    if (mesh.instanceColor) mesh.instanceColor.needsUpdate = true;
  });

  useEffect(() => {}, [agentCount]);

  const geometry = useMemo(() => new BoxGeometry(1, 1, 1), []);
  const material = useMemo(
    () =>
      new MeshStandardMaterial({
        emissive: new Color('#ffffff'),
        emissiveIntensity: 1.1,
        roughness: 0.25,
        toneMapped: false,
      }),
    []
  );

  return (
    <instancedMesh
      ref={meshRef}
      args={[geometry, material, MAX_AGENTS]}
      frustumCulled={false}
    />
  );
}

interface AgentLabelLayerProps {
  agentCount: number;
  agentsRef: React.MutableRefObject<Agent[]>;
}

const MAX_LABELS = 64;

/** Floating name badge above each agent. Uses drei's <Html> billboards, so
 *  the text stays screen-aligned regardless of zoom. Capped to keep the DOM
 *  lean — large swarms degrade gracefully (label-less agents still render). */
function AgentLabelLayer({ agentCount, agentsRef }: AgentLabelLayerProps) {
  void agentCount;
  // React-driven re-render to pull fresh positions out of agentsRef. Tick at
  // ~10Hz — labels are for orientation, not for frame-perfect motion, and the
  // DOM churn of each Html update is the expensive part.
  const [, setTick] = useState(0);
  const lastRef = useRef(0);
  useFrame(({ clock }) => {
    if (clock.elapsedTime - lastRef.current > 0.1) {
      lastRef.current = clock.elapsedTime;
      setTick((v) => (v + 1) & 0xffff);
    }
  });

  const visible = agentsRef.current.slice(0, MAX_LABELS);

  return (
    <group>
      {visible.map((agent) => {
        const color = getPlayerColorHex(agent.ownerId);
        return (
          <Html
            key={agent.id}
            position={[agent.x, 1.8, agent.y]}
            center
            zIndexRange={[100, 0]}
            style={{ pointerEvents: 'none', transform: 'translate(-50%, -100%)' }}
          >
            <div
              style={{
                fontFamily: 'ui-monospace, SFMono-Regular, Menlo, monospace',
                fontSize: '10px',
                lineHeight: 1,
                padding: '2px 5px',
                borderRadius: '3px',
                background: 'rgba(10, 14, 30, 0.82)',
                color: '#fff',
                border: `1px solid ${color}`,
                boxShadow: `0 0 4px ${color}80`,
                whiteSpace: 'nowrap',
                textShadow: '0 1px 2px rgba(0,0,0,0.9)',
                userSelect: 'none',
              }}
            >
              <span style={{ color, marginRight: 3 }}>●</span>
              {agent.name || agent.id.slice(0, 6)}
            </div>
          </Html>
        );
      })}
    </group>
  );
}

interface StructureData {
  x: number;
  y: number;
  type: string;
  ownerId: string;
}

interface StructureLayerProps {
  structuresRef: React.MutableRefObject<StructureData[]>;
  structureCount: number;
}

function StructureLayer({ structuresRef, structureCount }: StructureLayerProps) {
  const meshRef = useRef<InstancedMesh>(null);

  useFrame(() => {
    if (!meshRef.current) return;
    const mesh = meshRef.current;
    const structures = structuresRef.current;
    mesh.count = structures.length;

    for (let i = 0; i < structures.length; i++) {
      const s = structures[i];
      switch (s.type.toLowerCase()) {
        case 'beacon':
          _dummy.position.set(s.x, 1.0, s.y);
          _dummy.scale.set(0.15, 2.0, 0.15);
          break;
        case 'depot':
          _dummy.position.set(s.x, 0.3, s.y);
          _dummy.scale.set(0.6, 0.6, 0.6);
          break;
        default:
          _dummy.position.set(s.x, 0.35, s.y);
          _dummy.scale.set(0.8, 0.7, 0.8);
          break;
      }
      _dummy.updateMatrix();
      mesh.setMatrixAt(i, _dummy.matrix);

      const c = getPlayerColor(s.ownerId);
      _color.copy(c);
      mesh.setColorAt(i, _color);
    }

    mesh.instanceMatrix.needsUpdate = true;
    if (mesh.instanceColor) mesh.instanceColor.needsUpdate = true;
  });

  useEffect(() => {}, [structureCount]);

  const geometry = useMemo(() => new CylinderGeometry(0.5, 0.5, 1, 6), []);
  const material = useMemo(
    () =>
      new MeshStandardMaterial({
        emissive: new Color('#88aaff'),
        emissiveIntensity: 0.3,
        toneMapped: false,
      }),
    []
  );

  return (
    <instancedMesh
      ref={meshRef}
      args={[geometry, material, MAX_STRUCTURES]}
      frustumCulled={false}
    />
  );
}

interface LootMarker {
  x: number;
  y: number;
}

interface LootLayerProps {
  lootRef: React.MutableRefObject<LootMarker[]>;
  lootCount: number;
}

function LootLayer({ lootRef, lootCount }: LootLayerProps) {
  const meshRef = useRef<InstancedMesh>(null);

  useFrame(({ clock }) => {
    if (!meshRef.current) return;
    const mesh = meshRef.current;
    const loot = lootRef.current;
    const t = clock.elapsedTime;
    mesh.count = loot.length;

    for (let i = 0; i < loot.length; i++) {
      const l = loot[i];
      const bob = 0.35 + Math.sin(t * 2.5 + i * 0.9) * 0.12;
      _dummy.position.set(l.x, bob, l.y);
      _dummy.rotation.set(0, t * 2 + i, 0);
      _dummy.scale.set(0.28, 0.28, 0.28);
      _dummy.updateMatrix();
      mesh.setMatrixAt(i, _dummy.matrix);
    }

    mesh.instanceMatrix.needsUpdate = true;
  });

  useEffect(() => {}, [lootCount]);

  const geometry = useMemo(() => new OctahedronGeometry(1, 0), []);
  const material = useMemo(
    () =>
      new MeshStandardMaterial({
        color: '#ffd54a',
        emissive: new Color('#ffb02e'),
        emissiveIntensity: 0.9,
        toneMapped: false,
      }),
    []
  );

  return (
    <instancedMesh
      ref={meshRef}
      args={[geometry, material, MAX_LOOT]}
      frustumCulled={false}
    />
  );
}

/** Soft ground halo beneath the map so tiles don't float on pure black. */
function GroundHalo() {
  const geometry = useMemo(() => new BoxGeometry(MAP_SIZE + 40, 0.1, MAP_SIZE + 40), []);
  const material = useMemo(
    () =>
      new MeshBasicMaterial({
        color: '#12192e',
        transparent: true,
        opacity: 0.85,
      }),
    []
  );
  return (
    <mesh
      geometry={geometry}
      material={material}
      position={[MAP_SIZE / 2 - 0.5, -0.2, MAP_SIZE / 2 - 0.5]}
    />
  );
}

function CameraSetup() {
  const { camera } = useThree();

  useEffect(() => {
    camera.position.set(MAP_SIZE / 2, 150, MAP_SIZE / 2 + 10);
    camera.lookAt(MAP_SIZE / 2, 0, MAP_SIZE / 2);
  }, [camera]);

  return null;
}

export interface MapRendererHandle {
  applyWorldState: (world: WorldState) => void;
  applyTick: (tick: TickResult) => void;
}

interface MapRendererProps {
  handleRef: React.MutableRefObject<MapRendererHandle | null>;
  onReady?: () => void;
}

function SceneContent({ handleRef, onReady }: MapRendererProps) {
  const tilesRef = useRef<Map<number, Tile>>(new Map());
  const agentsRef = useRef<Agent[]>([]);
  const structuresRef = useRef<StructureData[]>([]);
  const lootRef = useRef<LootMarker[]>([]);

  const tilesMeshRef = useRef<InstancedMesh>(null);

  const [worldReady, setWorldReady] = useState(false);
  const [agentCount, setAgentCount] = useState(0);
  const [structureCount, setStructureCount] = useState(0);
  const [lootCount, setLootCount] = useState(0);

  const updateSecondaryLayers = useCallback((tiles: Iterable<Tile>) => {
    const structs: StructureData[] = [];
    const loots: LootMarker[] = [];

    for (const t of tiles) {
      if (t.structure) {
        structs.push({ x: t.x, y: t.y, type: t.structure.type, ownerId: t.structure.ownerId });
      }
      if (t.loot && t.loot.length > 0) {
        loots.push({ x: t.x, y: t.y });
      }
    }

    structuresRef.current = structs;
    lootRef.current = loots;
    setStructureCount(structs.length);
    setLootCount(loots.length);
  }, []);

  useEffect(() => {
    const handle: MapRendererHandle = {
      applyWorldState(world: WorldState) {
        const map = new Map<number, Tile>();
        for (const tile of world.tiles) {
          map.set(tileIndex(tile.x, tile.y), tile);
        }
        tilesRef.current = map;
        setWorldReady(true);
        updateSecondaryLayers(world.tiles);
      },

      applyTick(tick: TickResult) {
        const mesh = tilesMeshRef.current;
        for (const tile of tick.changedTiles) {
          const idx = tileIndex(tile.x, tile.y);
          tilesRef.current.set(idx, tile);

          if (mesh) {
            const h = getTerrainHeight(tile.terrain);
            _dummy.position.set(tile.x, h / 2, tile.y);
            _dummy.scale.set(1, h, 1);
            _dummy.updateMatrix();
            mesh.setMatrixAt(idx, _dummy.matrix);

            const color = getTileColor(tile.terrain, tile.ownerId, tile.x, tile.y);
            mesh.setColorAt(idx, color);
          }
        }

        if (mesh && tick.changedTiles.length > 0) {
          mesh.instanceMatrix.needsUpdate = true;
          if (mesh.instanceColor) mesh.instanceColor.needsUpdate = true;
        }

        agentsRef.current = tick.agents;
        setAgentCount(tick.agents.length);

        updateSecondaryLayers(tilesRef.current.values());
      },
    };

    handleRef.current = handle;
    onReady?.();
  }, [handleRef, updateSecondaryLayers, onReady]);

  return (
    <>
      <CameraSetup />
      <ambientLight intensity={0.55} color="#cfd8ff" />
      <hemisphereLight args={['#c8e5ff', '#20253a', 0.6]} />
      <directionalLight
        position={[120, 200, 80]}
        intensity={1.05}
        color="#fff4de"
      />
      <directionalLight
        position={[-80, 140, -60]}
        intensity={0.35}
        color="#8fa7ff"
      />

      <GroundHalo />

      <TileLayerDirect
        tilesRef={tilesRef}
        worldReady={worldReady}
        meshRef={tilesMeshRef}
      />

      <AgentCoreLayer agentsRef={agentsRef} agentCount={agentCount} />
      <AgentLayer agentsRef={agentsRef} agentCount={agentCount} />
      <AgentLabelLayer agentCount={agentCount} agentsRef={agentsRef} />
      <StructureLayer structuresRef={structuresRef} structureCount={structureCount} />
      <LootLayer lootRef={lootRef} lootCount={lootCount} />

      <MapControls
        enableRotate={false}
        enableDamping
        dampingFactor={0.15}
        minZoom={0.5}
        maxZoom={10}
        screenSpacePanning={false}
      />
    </>
  );
}

interface TileLayerDirectProps {
  tilesRef: React.MutableRefObject<Map<number, Tile>>;
  worldReady: boolean;
  meshRef: React.MutableRefObject<InstancedMesh | null>;
}

function TileLayerDirectInner({ tilesRef, worldReady, meshRef }: TileLayerDirectProps) {
  const innerRef = useRef<InstancedMesh>(null);

  useEffect(() => {
    meshRef.current = innerRef.current;
  }, [meshRef]);

  useEffect(() => {
    if (!worldReady || !innerRef.current) return;
    const mesh = innerRef.current;
    const tiles = tilesRef.current;

    for (let i = 0; i < TOTAL_TILES; i++) {
      const tile = tiles.get(i);
      const x = i % MAP_SIZE;
      const y = Math.floor(i / MAP_SIZE);
      const terrain = tile?.terrain ?? TerrainType.Plains;
      const h = getTerrainHeight(terrain);

      _dummy.position.set(x, h / 2, y);
      _dummy.scale.set(1, h, 1);
      _dummy.updateMatrix();
      mesh.setMatrixAt(i, _dummy.matrix);

      const color = tile
        ? getTileColor(tile.terrain, tile.ownerId, x, y)
        : getTileColor(TerrainType.Plains, null, x, y);
      mesh.setColorAt(i, color);
    }

    mesh.instanceMatrix.needsUpdate = true;
    if (mesh.instanceColor) mesh.instanceColor.needsUpdate = true;
  }, [worldReady, tilesRef]);

  const geometry = useMemo(() => new BoxGeometry(1, 1, 1), []);
  const material = useMemo(
    () => new MeshStandardMaterial({ toneMapped: false }),
    []
  );

  return (
    <instancedMesh
      ref={innerRef}
      args={[geometry, material, TOTAL_TILES]}
      frustumCulled={false}
    />
  );
}

const TileLayerDirect = memo(TileLayerDirectInner);

export default function MapRenderer({ handleRef, onReady }: MapRendererProps) {
  return (
    <Canvas
      orthographic
      camera={{ zoom: 5, near: 0.1, far: 1000 }}
      style={{ position: 'absolute', top: 0, left: 0, width: '100%', height: '100%' }}
      gl={{ antialias: false, powerPreference: 'high-performance' }}
    >
      <color attach="background" args={['#0c1024']} />
      <fog attach="fog" args={['#0c1024', 180, 340]} />
      <SceneContent handleRef={handleRef} onReady={onReady} />
    </Canvas>
  );
}
