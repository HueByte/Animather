import { Color } from 'three';
import { TerrainType } from '../types/game';

const TERRAIN_COLORS: Record<TerrainType, string> = {
  [TerrainType.Plains]: '#6fcf4d',
  [TerrainType.Forest]: '#1f7a4d',
  [TerrainType.Mountain]: '#8b7fb0',
  [TerrainType.ResourceNode]: '#ffb72e',
};

const playerColorCache = new Map<string, Color>();
const playerHexCache = new Map<string, string>();
const GOLDEN_ANGLE = 137.50776405003785;
let assignedCount = 0;

/**
 * Assign each player a colour on first sight, stepping the hue by the
 * golden angle so any N players get maximally-separated hues. This beats
 * ID-hashing when a few players have similar IDs (first characters identical
 * → near-identical hues).
 */
export function getPlayerColor(playerId: string): Color {
  const cached = playerColorCache.get(playerId);
  if (cached) return cached;

  const hue = ((assignedCount * GOLDEN_ANGLE) % 360) / 360;
  assignedCount++;
  const color = new Color();
  color.setHSL(hue, 0.82, 0.58);
  playerColorCache.set(playerId, color);
  playerHexCache.set(playerId, `#${color.getHexString()}`);
  return color;
}

/** Hex string of the player's colour, for HTML/CSS use (labels, sidebar). */
export function getPlayerColorHex(playerId: string): string {
  if (!playerHexCache.has(playerId)) getPlayerColor(playerId);
  return playerHexCache.get(playerId) ?? '#ffffff';
}

const terrainColorCache = new Map<string, Color>();

/** Deterministic per-tile hash → [-1, 1] used for subtle colour variance. */
function tileNoise(x: number, y: number): number {
  const n = Math.sin(x * 12.9898 + y * 78.233) * 43758.5453;
  return (n - Math.floor(n)) * 2 - 1;
}

/** Get the final display color for a tile, blending terrain + owner tint + per-tile variance. */
export function getTileColor(terrain: TerrainType, ownerId: string | null, x = 0, y = 0): Color {
  const key = `${terrain}-${ownerId ?? 'none'}-${x},${y}`;
  const cached = terrainColorCache.get(key);
  if (cached) return cached;

  const base = new Color(TERRAIN_COLORS[terrain]);

  const jitter = tileNoise(x, y) * 0.08;
  base.offsetHSL(0, 0, jitter);

  if (ownerId) {
    const ownerColor = getPlayerColor(ownerId);
    base.lerp(ownerColor, 0.35);
  }

  terrainColorCache.set(key, base);
  return base;
}

export function getTerrainHeight(terrain: TerrainType): number {
  switch (terrain) {
    case TerrainType.Mountain:
      return 0.9;
    case TerrainType.Forest:
      return 0.35;
    case TerrainType.ResourceNode:
      return 0.25;
    default:
      return 0.08;
  }
}
