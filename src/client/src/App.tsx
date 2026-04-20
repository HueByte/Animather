import { useEffect, useRef, useState, useCallback } from 'react';
import MapRenderer from './components/MapRenderer';
import type { MapRendererHandle } from './components/MapRenderer';
import Sidebar from './components/Sidebar';
import ConnectionStatus from './components/ConnectionStatus';
import type { LeaderboardEntry, WorldState } from './types/game';
import {
  connect,
  disconnect,
  onTickResult,
  onConnectionStateChange,
  fetchWorldState,
  fetchLeaderboard,
} from './services/gameConnection';

const MAX_EVENTS = 50;

export default function App() {
  const mapHandleRef = useRef<MapRendererHandle | null>(null);
  const pendingWorldRef = useRef<WorldState | null>(null);
  const [connected, setConnected] = useState(false);
  const [tickNumber, setTickNumber] = useState(0);
  const [leaderboard, setLeaderboard] = useState<LeaderboardEntry[]>([]);
  const [events, setEvents] = useState<string[]>([]);

  const addEvents = useCallback((newEvents: string[]) => {
    setEvents((prev) => {
      const combined = [...prev, ...newEvents];
      return combined.slice(-MAX_EVENTS);
    });
  }, []);

  const onMapReady = useCallback(() => {
    if (pendingWorldRef.current && mapHandleRef.current) {
      mapHandleRef.current.applyWorldState(pendingWorldRef.current);
      pendingWorldRef.current = null;
    }
  }, []);

  useEffect(() => {
    let cancelled = false;

    onConnectionStateChange((isConnected) => {
      if (!cancelled) setConnected(isConnected);
    });

    onTickResult((tick) => {
      if (cancelled) return;
      setTickNumber(tick.tickNumber);
      if (tick.events.length > 0) {
        addEvents(tick.events);
      }
      mapHandleRef.current?.applyTick(tick);
    });

    const init = async () => {
      try {
        await connect();
        if (cancelled) { disconnect(); return; }

        const world = await fetchWorldState();
        if (cancelled) return;

        if (mapHandleRef.current) {
          mapHandleRef.current.applyWorldState(world);
        } else {
          pendingWorldRef.current = world;
        }

        const lb = await fetchLeaderboard();
        if (!cancelled) setLeaderboard(lb);
      } catch (err) {
        if (cancelled) return;
        console.error('Initialization failed:', err);
        addEvents([`[System] Connection failed: ${err}`]);
      }
    };

    init();

    const lbInterval = setInterval(async () => {
      try {
        const lb = await fetchLeaderboard();
        if (!cancelled) setLeaderboard(lb);
      } catch {
        // Silently ignore leaderboard fetch errors
      }
    }, 5000);

    return () => {
      cancelled = true;
      clearInterval(lbInterval);
      disconnect();
    };
  }, [addEvents]);

  return (
    <div style={{ width: '100vw', height: '100vh', overflow: 'hidden', background: '#0a0a0a' }}>
      <MapRenderer handleRef={mapHandleRef} onReady={onMapReady} />
      <ConnectionStatus connected={connected} />
      <Sidebar tickNumber={tickNumber} leaderboard={leaderboard} events={events} />
    </div>
  );
}
