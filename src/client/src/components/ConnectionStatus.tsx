interface ConnectionStatusProps {
  connected: boolean;
}

const containerStyle: React.CSSProperties = {
  position: 'absolute',
  top: 16,
  left: 16,
  zIndex: 20,
  display: 'flex',
  flexDirection: 'column',
  gap: 8,
  userSelect: 'none',
};

const titleStyle: React.CSSProperties = {
  fontFamily: "'Consolas', 'Monaco', monospace",
  fontSize: 22,
  fontWeight: 700,
  letterSpacing: 6,
  color: '#00ff88',
  textShadow: '0 0 20px rgba(0, 255, 136, 0.3)',
};

const statusStyle: React.CSSProperties = {
  display: 'flex',
  alignItems: 'center',
  gap: 8,
  fontFamily: "'Consolas', 'Monaco', monospace",
  fontSize: 11,
  color: '#666',
};

export default function ConnectionStatus({ connected }: ConnectionStatusProps) {
  return (
    <div style={containerStyle}>
      <div style={titleStyle}>ANIMATHER</div>
      <div style={statusStyle}>
        <span
          style={{
            display: 'inline-block',
            width: 8,
            height: 8,
            borderRadius: '50%',
            background: connected ? '#00ff88' : '#ff4444',
            boxShadow: connected
              ? '0 0 8px rgba(0, 255, 136, 0.6)'
              : '0 0 8px rgba(255, 68, 68, 0.6)',
          }}
        />
        {connected ? 'CONNECTED' : 'DISCONNECTED'}
      </div>
    </div>
  );
}
