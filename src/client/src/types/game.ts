export enum TerrainType {
  Plains = 0,
  Forest = 1,
  Mountain = 2,
  ResourceNode = 3,
}

export interface Tile {
  x: number;
  y: number;
  terrain: TerrainType;
  ownerId: string | null;
  agentId: string | null;
  loot: LootItem[];
  structure: Structure | null;
}

export interface LootItem {
  id: string;
  name: string;
  value: number;
}

export interface Structure {
  type: string;
  ownerId: string;
  hp: number;
}

export interface Agent {
  id: string;
  ownerId: string;
  name: string;
  x: number;
  y: number;
  hp: number;
  version: string;
  status: string;
}

export interface Player {
  id: string;
  name: string;
  score: number;
}

export interface TickResult {
  tickNumber: number;
  changedTiles: Tile[];
  agents: Agent[];
  events: string[];
}

export interface WorldState {
  width: number;
  height: number;
  tiles: Tile[];
}

export interface LeaderboardEntry {
  playerId: string;
  playerName: string;
  score: number;
}
