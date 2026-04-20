"""
Animather - Multi-Player Swarm Runner (v1 rules)
================================================
Spins up N independent players, each with K agents, all driving themselves
concurrently against each other. Targets the v1 rulebook:

  * players are registered and the server picks each one a base zone,
  * agents are spawned via POST /api/agents { name } — the server places them,
  * spawn is gated by BCores wallet / slot cap / spawn cooldown; rejections
    are handled by retrying on the next tick,
  * friendly-fire is server-side blocked, so bots only pursue enemy ownerIds.

Useful for:

  * watching the spectator renderer with real multi-player combat,
  * verifying territory capture (tile strength), BCore income, upkeep,
    spawn protection, salvage, and the friendly-fire guard,
  * smoke-testing the whole tick loop under load.

Usage:
    pip install -r requirements.txt
    python swarm_runner.py [--players 4] [--agents-per-player 5] [--tick 1.1]

Controls:
    Ctrl+C         stop all swarms cleanly
"""

import argparse
import random
import signal
import sys
import threading
import time
from dataclasses import dataclass
from typing import Optional

import requests


BASE_URL = "http://localhost:5000/api"
HTTP_TIMEOUT = 5.0
MAP_SIZE = 200
DIRECTIONS = ["north", "south", "east", "west"]

PALETTE = [
    "\x1b[31m", "\x1b[32m", "\x1b[33m", "\x1b[34m",
    "\x1b[35m", "\x1b[36m", "\x1b[91m", "\x1b[95m",
]
RESET = "\x1b[0m"
DIM = "\x1b[2m"
BOLD = "\x1b[1m"


def log(color: str, tag: str, message: str) -> None:
    print(f"{color}[{tag}]{RESET} {message}", flush=True)


# ---------------------------------------------------------------------------
# Per-agent state
# ---------------------------------------------------------------------------

@dataclass
class AgentState:
    id: str
    name: str
    role: str
    x: int = 0
    y: int = 0
    hp: int = 0
    status: str = "Active"


class PlayerBot:
    def __init__(self, name: str, desired_agents: int, tick_interval: float, color: str):
        self.name = name
        self.desired_agents = desired_agents
        self.tick_interval = tick_interval
        self.color = color
        self.player_id: Optional[str] = None
        self.api_key: Optional[str] = None
        self.base: tuple[int, int] = (MAP_SIZE // 2, MAP_SIZE // 2)
        self.agents: list[AgentState] = []
        self.deaths = 0
        self.spawn_rejections = 0
        self._stop = threading.Event()

    def log(self, message: str) -> None:
        log(self.color, self.name, message)

    def _headers(self) -> dict:
        return {"X-API-Key": self.api_key} if self.api_key else {}

    # -- Setup ---------------------------------------------------------------

    def register(self) -> None:
        resp = requests.post(
            f"{BASE_URL}/register",
            json={"name": self.name},
            timeout=HTTP_TIMEOUT,
        )
        resp.raise_for_status()
        data = resp.json()
        self.player_id = data["id"]
        self.api_key = data["apiKey"]
        # Server may have returned base coords directly; if not, ask /api/me.
        bx = data.get("baseX")
        by = data.get("baseY")
        if bx is None or by is None:
            self._refresh_me()
        else:
            self.base = (bx, by)
        self.log(f"registered ({self.player_id[:8]}) base={self.base}")

    def _refresh_me(self) -> Optional[dict]:
        try:
            resp = requests.get(
                f"{BASE_URL}/me",
                headers=self._headers(),
                timeout=HTTP_TIMEOUT,
            )
            if resp.status_code != 200:
                return None
            data = resp.json()
            bx = data.get("baseX")
            by = data.get("baseY")
            if bx is not None and by is not None:
                self.base = (bx, by)
            return data
        except requests.RequestException:
            return None

    def _try_spawn(self) -> bool:
        """Spawn one agent. Returns True on success, False if rejected."""
        idx = len(self.agents) + 1
        role = ["Fighter", "Gatherer", "Scout"][idx % 3]
        body = {"name": f"{self.name}-{role[0]}{idx}"}
        try:
            resp = requests.post(
                f"{BASE_URL}/agents",
                json=body,
                headers=self._headers(),
                timeout=HTTP_TIMEOUT,
            )
        except requests.RequestException as e:
            self.log(f"spawn http error: {e}")
            return False
        if resp.status_code != 200:
            self.spawn_rejections += 1
            return False
        data = resp.json()
        self.agents.append(AgentState(
            id=data["id"],
            name=body["name"],
            role=role,
            x=data.get("x", self.base[0]),
            y=data.get("y", self.base[1]),
            hp=data.get("hp", 100),
        ))
        self.log(f"spawned {role:<8} at ({self.agents[-1].x},{self.agents[-1].y})")
        return True

    # -- Main loop -----------------------------------------------------------

    def stop(self) -> None:
        self._stop.set()

    def run(self) -> None:
        while not self._stop.is_set():
            # Top up the roster — spawn is gated by wallet/cooldown/slot cap,
            # so we just try and move on if the server refuses.
            alive = [a for a in self.agents if a.status != "Dead"]
            if len(alive) < self.desired_agents:
                self._try_spawn()

            for agent in list(self.agents):
                if self._stop.is_set():
                    return
                try:
                    self._step(agent)
                except requests.RequestException as e:
                    self.log(f"http error on {agent.name}: {e}")

            self._stop.wait(self.tick_interval)

    def _step(self, agent: AgentState) -> None:
        view = self._view(agent)
        if view is None:
            return

        a = view.get("agent") or {}
        prev_status = agent.status
        agent.x = a.get("x", agent.x)
        agent.y = a.get("y", agent.y)
        agent.hp = a.get("hp", agent.hp)
        agent.status = a.get("status", agent.status)

        if agent.status == "Dead":
            if prev_status != "Dead":
                self.deaths += 1
                self.log(f"{agent.name} died at ({agent.x},{agent.y})")
            self._try_deploy(agent)
            return

        action = self._decide(agent, view)
        if action is not None:
            self._act(agent, action)

    def _try_deploy(self, agent: AgentState) -> None:
        try:
            requests.post(
                f"{BASE_URL}/agents/{agent.id}/deploy",
                json={"version": "swarm-v1"},
                headers=self._headers(),
                timeout=HTTP_TIMEOUT,
            )
        except requests.RequestException:
            pass  # will retry next tick

    # -- HTTP ----------------------------------------------------------------

    def _view(self, agent: AgentState) -> Optional[dict]:
        resp = requests.get(
            f"{BASE_URL}/agents/{agent.id}/view",
            headers=self._headers(),
            timeout=HTTP_TIMEOUT,
        )
        if resp.status_code != 200:
            return None
        return resp.json()

    def _act(self, agent: AgentState, action: dict) -> None:
        requests.post(
            f"{BASE_URL}/agents/{agent.id}/action",
            json=action,
            headers=self._headers(),
            timeout=HTTP_TIMEOUT,
        )

    # -- Decision logic ------------------------------------------------------

    def _decide(self, agent: AgentState, view: dict) -> Optional[dict]:
        ax, ay = agent.x, agent.y

        current = _tile_at(view, ax, ay)
        if current and current.get("loot"):
            return {"type": "pickup"}

        # Only attack agents with a different ownerId. The server's
        # friendly-fire guard silently drops same-owner attacks, but filtering
        # here saves a wasted tick.
        for enemy in view.get("agents", []):
            if enemy.get("ownerId") == self.player_id:
                continue
            if enemy.get("status") != "Active":
                continue
            if abs(enemy["x"] - ax) + abs(enemy["y"] - ay) == 1:
                return {"type": "attack", "targetAgentId": enemy["id"]}

        if agent.role == "Fighter":
            return self._fighter_move(view, ax, ay)
        if agent.role == "Gatherer":
            return self._gatherer_move(view, ax, ay)
        return self._scout_move(ax, ay)

    def _fighter_move(self, view: dict, ax: int, ay: int) -> dict:
        enemies = [
            e for e in view.get("agents", [])
            if e.get("ownerId") != self.player_id and e.get("status") == "Active"
        ]
        if enemies:
            target = min(enemies, key=lambda e: abs(e["x"] - ax) + abs(e["y"] - ay))
            return {"type": "move", "direction": _toward(ax, ay, target["x"], target["y"])}
        return {"type": "move", "direction": _wander(ax, ay)}

    def _gatherer_move(self, view: dict, ax: int, ay: int) -> dict:
        loot_tiles = [t for t in view.get("tiles", []) if t.get("loot")]
        if loot_tiles:
            target = min(loot_tiles, key=lambda t: abs(t["x"] - ax) + abs(t["y"] - ay))
            return {"type": "move", "direction": _toward(ax, ay, target["x"], target["y"])}

        # terrain == 3 is ResourceNode on the view endpoint.
        nodes = [t for t in view.get("tiles", []) if t.get("terrain") == 3]
        if nodes:
            target = min(nodes, key=lambda t: abs(t["x"] - ax) + abs(t["y"] - ay))
            if (target["x"], target["y"]) != (ax, ay):
                return {"type": "move", "direction": _toward(ax, ay, target["x"], target["y"])}

        return {"type": "move", "direction": _wander(ax, ay)}

    def _scout_move(self, ax: int, ay: int) -> dict:
        bx, by = self.base
        if random.random() < 0.7 and (ax, ay) != (bx, by):
            return {"type": "move", "direction": _away(ax, ay, bx, by)}
        return {"type": "move", "direction": _wander(ax, ay)}


# ---------------------------------------------------------------------------
# Helpers
# ---------------------------------------------------------------------------

def _tile_at(view: dict, x: int, y: int) -> Optional[dict]:
    for t in view.get("tiles", []):
        if t["x"] == x and t["y"] == y:
            return t
    return None


def _toward(fx: int, fy: int, tx: int, ty: int) -> str:
    dx, dy = tx - fx, ty - fy
    if abs(dx) >= abs(dy) and dx != 0:
        return "east" if dx > 0 else "west"
    if dy != 0:
        return "south" if dy > 0 else "north"
    return random.choice(DIRECTIONS)


def _away(fx: int, fy: int, tx: int, ty: int) -> str:
    dx, dy = fx - tx, fy - ty
    if abs(dx) >= abs(dy) and dx != 0:
        return "east" if dx > 0 else "west"
    if dy != 0:
        return "south" if dy > 0 else "north"
    return random.choice(DIRECTIONS)


def _wander(ax: int, ay: int) -> str:
    if ax < 4:
        return "east"
    if ax > MAP_SIZE - 5:
        return "west"
    if ay < 4:
        return "south"
    if ay > MAP_SIZE - 5:
        return "north"
    return random.choice(DIRECTIONS)


# ---------------------------------------------------------------------------
# Live status printer — leaderboard + per-bot wallet and roster sizes
# ---------------------------------------------------------------------------

def status_loop(bots: list[PlayerBot], stop: threading.Event, interval: float) -> None:
    while not stop.is_set():
        try:
            resp = requests.get(f"{BASE_URL}/leaderboard", timeout=HTTP_TIMEOUT)
            rows = resp.json() if resp.status_code == 200 else []
        except requests.RequestException:
            rows = []

        by_id = {b.player_id: b for b in bots}
        print(f"\n{BOLD}── Status @ {time.strftime('%H:%M:%S')} ──{RESET}")
        if rows:
            for row in rows[:12]:
                bot = by_id.get(row["playerId"])
                color = bot.color if bot else DIM
                me = bot._refresh_me() if bot else None
                wallet = me.get("walletBalance") if me else None
                alive = me.get("aliveAgentCount") if me else None
                slot = me.get("slotCap") if me else None
                wallet_s = f"{wallet:.0f}" if wallet is not None else "?"
                roster = f"{alive}/{slot}" if alive is not None and slot is not None else "?"
                extra = ""
                if bot:
                    extra = (
                        f" {DIM}deaths={bot.deaths} "
                        f"spawnRejects={bot.spawn_rejections}{RESET}"
                    )
                print(
                    f"  {color}{row['playerName']:<24}{RESET} "
                    f"score={row['score']:<5} wallet={wallet_s:<5} roster={roster:<5}{extra}"
                )
        else:
            print(f"  {DIM}(leaderboard unavailable){RESET}")
        print()
        stop.wait(interval)


# ---------------------------------------------------------------------------
# Main
# ---------------------------------------------------------------------------

def main() -> None:
    parser = argparse.ArgumentParser(
        description="Run a multi-player swarm against a local Animather server."
    )
    parser.add_argument("--players", type=int, default=4,
                        help="Number of independent players (default: 4)")
    parser.add_argument("--agents-per-player", type=int, default=5,
                        help="Agents each player aims to keep alive (default: 5)")
    parser.add_argument("--tick", type=float, default=1.1,
                        help="Seconds between bot decision cycles (default: 1.1)")
    parser.add_argument("--status-interval", type=float, default=8.0,
                        help="Seconds between status prints (default: 8)")
    parser.add_argument("--prefix", default=None,
                        help="Player name prefix (default: Swarm-NNN)")
    args = parser.parse_args()

    try:
        resp = requests.get(f"{BASE_URL}/health", timeout=HTTP_TIMEOUT)
        resp.raise_for_status()
    except requests.RequestException:
        print(f"FATAL: server unreachable at {BASE_URL} — is it running?", file=sys.stderr)
        sys.exit(1)

    prefix = args.prefix or f"Swarm-{random.randint(100, 999)}"
    log(BOLD, "BOOT",
        f"spinning up {args.players} players × {args.agents_per_player} agents, "
        f"tick={args.tick}s")

    bots: list[PlayerBot] = []
    for i in range(args.players):
        color = PALETTE[i % len(PALETTE)]
        bot = PlayerBot(
            name=f"{prefix}-P{i+1}",
            desired_agents=args.agents_per_player,
            tick_interval=args.tick,
            color=color,
        )
        try:
            bot.register()
            bots.append(bot)
        except requests.RequestException as e:
            print(f"skipping player {i}: {e}", file=sys.stderr)

    if not bots:
        print("no bots registered, aborting", file=sys.stderr)
        sys.exit(1)

    stop = threading.Event()

    def shutdown(signum=None, frame=None) -> None:
        log(BOLD, "STOP", "signal received, stopping swarms...")
        stop.set()
        for b in bots:
            b.stop()

    signal.signal(signal.SIGINT, shutdown)
    signal.signal(signal.SIGTERM, shutdown)

    threads = [threading.Thread(target=b.run, name=b.name, daemon=True) for b in bots]
    for t in threads:
        t.start()

    status_thread = threading.Thread(
        target=status_loop,
        args=(bots, stop, args.status_interval),
        daemon=True,
    )
    status_thread.start()

    try:
        while not stop.is_set():
            time.sleep(0.5)
    except KeyboardInterrupt:
        shutdown()

    for t in threads:
        t.join(timeout=3)
    log(BOLD, "DONE", "all swarms stopped")


if __name__ == "__main__":
    main()
