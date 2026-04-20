"""
Animather - Simple Bot Example
==============================
A basic autonomous agent demonstrating the Animather API.

This bot:
1. Registers a player account
2. Spawns an agent
3. Runs a simple patrol + gather loop

Usage:
    pip install -r requirements.txt
    python simple_bot.py [name] [spawn_x] [spawn_y]
"""

import random
import sys
import time
from typing import Optional

import requests

BASE_URL = "http://localhost:5000/api"
TICK_INTERVAL = 1.1  # slightly longer than server tick to avoid racing


class AnimatherBot:
    def __init__(self, name: str):
        self.name = name
        self.player_id: Optional[str] = None
        self.api_key: Optional[str] = None
        self.agent_id: Optional[str] = None
        self.agent: Optional[dict] = None
        self.nearby_tiles: list = []
        self.nearby_agents: list = []

    def register(self) -> None:
        resp = requests.post(f"{BASE_URL}/register", json={"name": self.name})
        resp.raise_for_status()
        data = resp.json()
        self.player_id = data["id"]
        self.api_key = data["apiKey"]
        print(f"[+] Registered as '{self.name}' (id: {self.player_id})")

    def spawn_agent(self, name: str, x: int, y: int) -> None:
        resp = requests.post(
            f"{BASE_URL}/agents",
            json={"name": name, "spawnX": x, "spawnY": y},
            headers=self._headers(),
        )
        resp.raise_for_status()
        data = resp.json()
        self.agent_id = data["id"]
        print(f"[+] Spawned agent '{name}' at ({x},{y}) (id: {self.agent_id})")

    def look(self) -> None:
        resp = requests.get(
            f"{BASE_URL}/agents/{self.agent_id}/view",
            headers=self._headers(),
        )
        resp.raise_for_status()
        data = resp.json()
        self.agent = data.get("agent")
        self.nearby_tiles = data.get("tiles", [])
        self.nearby_agents = data.get("agents", [])

    def act(self, action: dict) -> bool:
        resp = requests.post(
            f"{BASE_URL}/agents/{self.agent_id}/action",
            json=action,
            headers=self._headers(),
        )
        if resp.status_code == 200:
            return True
        print(f"[!] Action rejected: {resp.text}")
        return False

    def decide(self) -> dict:
        if not self.agent:
            return {"type": "move", "direction": random.choice(["north", "south", "east", "west"])}

        ax, ay = self.agent["x"], self.agent["y"]

        current_tile = self._tile_at(ax, ay)
        if current_tile and current_tile.get("loot") and len(current_tile["loot"]) > 0:
            print(f"  -> Picking up loot at ({ax},{ay})")
            return {"type": "pickup"}

        for agent in self.nearby_agents:
            if agent["ownerId"] != self.player_id and agent["status"] == "Active":
                dx = agent["x"] - ax
                dy = agent["y"] - ay
                if abs(dx) + abs(dy) == 1:
                    print(f"  -> Attacking enemy '{agent['name']}' at ({agent['x']},{agent['y']})")
                    return {"type": "attack", "targetId": agent["id"]}

        loot_tiles = [t for t in self.nearby_tiles if t.get("loot") and len(t["loot"]) > 0]
        if loot_tiles:
            target = min(loot_tiles, key=lambda t: abs(t["x"] - ax) + abs(t["y"] - ay))
            direction = self._direction_toward(ax, ay, target["x"], target["y"])
            if direction:
                print(f"  -> Moving {direction} toward loot at ({target['x']},{target['y']})")
                return {"type": "move", "direction": direction}

        direction = random.choice(["north", "south", "east", "west"])
        print(f"  -> Patrolling {direction}")
        return {"type": "move", "direction": direction}

    def run(self) -> None:
        print(f"\n[*] Starting bot loop (tick interval: {TICK_INTERVAL}s)")
        print("[*] Press Ctrl+C to stop\n")

        while True:
            try:
                self.look()
                if self.agent and self.agent.get("status") == "Dead":
                    print("[!] Agent is dead. Exiting.")
                    break

                action = self.decide()
                self.act(action)
                time.sleep(TICK_INTERVAL)

            except requests.ConnectionError:
                print("[!] Connection lost. Retrying in 3s...")
                time.sleep(3)
            except KeyboardInterrupt:
                print("\n[*] Bot stopped.")
                break

    def _headers(self) -> dict:
        return {"X-API-Key": self.api_key} if self.api_key else {}

    def _tile_at(self, x: int, y: int) -> Optional[dict]:
        for t in self.nearby_tiles:
            if t["x"] == x and t["y"] == y:
                return t
        return None

    def _direction_toward(self, fx: int, fy: int, tx: int, ty: int) -> Optional[str]:
        dx = tx - fx
        dy = ty - fy
        if abs(dx) >= abs(dy):
            return "east" if dx > 0 else "west"
        return "south" if dy > 0 else "north"


def main() -> None:
    name = sys.argv[1] if len(sys.argv) > 1 else f"Bot-{random.randint(1000, 9999)}"
    spawn_x = int(sys.argv[2]) if len(sys.argv) > 2 else random.randint(10, 190)
    spawn_y = int(sys.argv[3]) if len(sys.argv) > 3 else random.randint(10, 190)

    bot = AnimatherBot(name)
    bot.register()
    bot.spawn_agent(f"{name}-Scout", spawn_x, spawn_y)
    bot.run()


if __name__ == "__main__":
    main()
