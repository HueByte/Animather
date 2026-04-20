import { useEffect, useRef } from 'react';
import type { LeaderboardEntry } from '../types/game';

interface SidebarProps {
  tickNumber: number;
  leaderboard: LeaderboardEntry[];
  events: string[];
}

const sidebarStyle: React.CSSProperties = {
  position: 'absolute',
  top: 0,
  right: 0,
  width: 300,
  height: '100vh',
  background: 'rgba(10, 10, 10, 0.85)',
  borderLeft: '1px solid #1a1a1a',
  color: '#ccc',
  fontFamily: "'Consolas', 'Monaco', monospace",
  fontSize: 13,
  display: 'flex',
  flexDirection: 'column',
  overflow: 'hidden',
  zIndex: 10,
  userSelect: 'none',
};

const headerStyle: React.CSSProperties = {
  padding: '16px 16px 12px',
  borderBottom: '1px solid #1f1f1f',
  flexShrink: 0,
};

const tickStyle: React.CSSProperties = {
  fontSize: 11,
  color: '#666',
  textTransform: 'uppercase',
  letterSpacing: 1,
  marginBottom: 4,
};

const tickNumberStyle: React.CSSProperties = {
  fontSize: 28,
  fontWeight: 700,
  color: '#00ff88',
  fontVariantNumeric: 'tabular-nums',
};

const sectionTitleStyle: React.CSSProperties = {
  fontSize: 10,
  color: '#555',
  textTransform: 'uppercase',
  letterSpacing: 2,
  padding: '12px 16px 6px',
  flexShrink: 0,
};

const leaderboardStyle: React.CSSProperties = {
  padding: '0 16px 8px',
  flexShrink: 0,
};

const rowStyle: React.CSSProperties = {
  display: 'flex',
  justifyContent: 'space-between',
  padding: '3px 0',
  borderBottom: '1px solid #151515',
};

const eventsContainerStyle: React.CSSProperties = {
  flex: 1,
  overflowY: 'auto',
  padding: '4px 16px',
  scrollbarWidth: 'thin',
  scrollbarColor: '#333 transparent',
};

const eventStyle: React.CSSProperties = {
  padding: '3px 0',
  borderBottom: '1px solid #111',
  fontSize: 11,
  color: '#888',
  wordBreak: 'break-word',
};

export default function Sidebar({ tickNumber, leaderboard, events }: SidebarProps) {
  const eventsEndRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    eventsEndRef.current?.scrollIntoView({ behavior: 'smooth' });
  }, [events.length]);

  return (
    <div style={sidebarStyle}>
      <div style={headerStyle}>
        <div style={tickStyle}>Tick</div>
        <div style={tickNumberStyle}>{tickNumber.toLocaleString()}</div>
      </div>

      <div style={sectionTitleStyle}>Leaderboard</div>
      <div style={leaderboardStyle}>
        {leaderboard.slice(0, 10).map((entry, i) => (
          <div key={entry.playerId} style={rowStyle}>
            <span>
              <span style={{ color: '#555', marginRight: 8 }}>{i + 1}.</span>
              <span style={{ color: '#ddd' }}>{entry.playerName}</span>
            </span>
            <span style={{ color: '#00ff88' }}>{entry.score.toLocaleString()}</span>
          </div>
        ))}
        {leaderboard.length === 0 && (
          <div style={{ color: '#444', fontStyle: 'italic' }}>Waiting for data...</div>
        )}
      </div>

      <div style={sectionTitleStyle}>Event Log</div>
      <div style={eventsContainerStyle}>
        {events.map((evt, i) => (
          <div key={i} style={eventStyle}>{evt}</div>
        ))}
        <div ref={eventsEndRef} />
      </div>
    </div>
  );
}
