import * as signalR from '@microsoft/signalr';
import type { TickResult, WorldState, LeaderboardEntry } from '../types/game';

const HUB_URL = '/hubs/game';
const API_BASE = '/api';

type TickResultCallback = (result: TickResult) => void;
type ConnectionStateCallback = (connected: boolean) => void;

let connection: signalR.HubConnection | null = null;
let connectingPromise: Promise<void> | null = null;
let tickCallback: TickResultCallback | null = null;
let connectionStateCallback: ConnectionStateCallback | null = null;

function createConnection(): signalR.HubConnection {
  return new signalR.HubConnectionBuilder()
    .withUrl(HUB_URL)
    .withAutomaticReconnect([0, 1000, 2000, 5000, 10000, 30000])
    .configureLogging(signalR.LogLevel.Information)
    .build();
}

export function onTickResult(callback: TickResultCallback) {
  tickCallback = callback;
}

export function onConnectionStateChange(callback: ConnectionStateCallback) {
  connectionStateCallback = callback;
}

export async function connect(): Promise<void> {
  if (connectingPromise) return connectingPromise;
  if (connection?.state === signalR.HubConnectionState.Connected) return;

  if (connection) {
    try { await connection.stop(); } catch { /* ignore */ }
    connection = null;
  }

  connection = createConnection();

  connection.on('TickResult', (result: TickResult) => {
    tickCallback?.(result);
  });

  connection.onreconnecting(() => {
    connectionStateCallback?.(false);
  });

  connection.onreconnected(async () => {
    connectionStateCallback?.(true);
    try {
      await connection?.invoke('JoinSpectators');
    } catch (e) {
      console.error('Failed to rejoin spectators:', e);
    }
  });

  connection.onclose(() => {
    connectionStateCallback?.(false);
  });

  connectingPromise = (async () => {
    try {
      await connection!.start();
      connectionStateCallback?.(true);
      await connection!.invoke('JoinSpectators');
      console.log('Connected to game hub and joined spectators');
    } catch (err) {
      console.error('Failed to connect to game hub:', err);
      connectionStateCallback?.(false);
      throw err;
    } finally {
      connectingPromise = null;
    }
  })();

  return connectingPromise;
}

export async function disconnect(): Promise<void> {
  const conn = connection;
  connection = null;
  connectingPromise = null;
  if (!conn) return;
  try {
    await conn.stop();
  } catch { /* ignore */ }
  connectionStateCallback?.(false);
}

export async function fetchWorldState(): Promise<WorldState> {
  const response = await fetch(`${API_BASE}/world`);
  if (!response.ok) throw new Error(`Failed to fetch world state: ${response.status}`);
  return response.json();
}

export async function fetchLeaderboard(): Promise<LeaderboardEntry[]> {
  const response = await fetch(`${API_BASE}/leaderboard`);
  if (!response.ok) throw new Error(`Failed to fetch leaderboard: ${response.status}`);
  return response.json();
}

export async function fetchChunk(x: number, y: number): Promise<WorldState> {
  const response = await fetch(`${API_BASE}/world/chunk/${x}/${y}`);
  if (!response.ok) throw new Error(`Failed to fetch chunk: ${response.status}`);
  return response.json();
}
