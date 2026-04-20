"""
Animather - Swarm Bot Example
=============================
Deploys multiple agents with coordinated roles:
- 1 Scout (explores, finds loot)
- 2 Fighters (attack enemies, claim territory)
- 1 Gatherer (collects loot from resource nodes)

Usage:
    pip install -r requirements.txt
    python swarm_bot.py [player-name] [center_x] [center_y]
"""

import random
import sys
import time
from typing import Optional

import requests

BASE_URL = "http://localhost:5000/api"
TICK_INTERVAL = 1.1


class Agent:
    def __init__(self, agent_data: dict, role: str):
        self.id = agent_data["id"]
        self.name = agent_data.get("name", "unknown")
        self.role = role
        self.x = agent_data.get("spawnX", 0)
        self.y = agent_data.get("spawnY", 0)
        self.nearby_tiles: list = []
        self.nearby_agents: list = []
        self.agent_data = agent_data


class SwarmBot:
    def __init__(self, name: str):
        self.name = name
        self.player_id: Optional[str] = None
        self.api_key: Optional[str] = None
        self.agents: list[Agent] = []

    def register(self) -> None:
        resp = requests.post(f"{BASE_URL}/register", json={"name": self.name})
        resp.raise_for_status()
        data = resp.json()
        self.player_id = data["id"]
        self.api_key = data["apiKey"]
        print(f"[+] Registered swarm '{self.name}' (id: {self.player_id})")

    def spawn_swarm(self, center_x: int, center_y: int) -> None:
        roles = [
            ("Scout", center_x, center_y),
            ("Fighter-1", center_x + 2, center_y),
            ("Fighter-2", center_x, center_y + 2),
            ("Gatherer", center_x - 2, center_y),
        ]
        for role_name, x, y in roles:
            full_name = f"{self.name}-{role_name}"
            resp = requests.post(
                f"{BASE_URL}/agents",
                json={"name": full_name, "spawnX": x, "spawnY": y},
                headers={"X-API-Key": self.api_key},
            )
            resp.raise_for_status()
            data = resp.json()
            role = role_name.split("-")[0]
            self.agents.append(Agent(data, role))
            print(f"  [+] Spawned {full_name} ({role}) at ({x},{y})")

    def look(self, agent: Agent) -> None:
        resp = requests.get(
            f"{BASE_URL}/agents/{agent.id}/view",
            headers={"X-API-Key": self.api_key},
        )
        if resp.status_code != 200:
            return
        data = resp.json()
        agent.agent_data = data.get("agent", agent.agent_data)
        agent.x = agent.agent_data.get("x", agent.x)
        agent.y = agent.agent_data.get("y", agent.y)
        agent.nearby_tiles = data.get("tiles", [])
        agent.nearby_agents = data.get("agents", [])

    def act(self, agent: Agent, action: dict) -> None:
        requests.post(
            f"{BASE_URL}/agents/{agent.id}/action",
            json=action,
            headers={"X-API-Key": self.api_key},
        )

    def decide_scout(self, agent: Agent) -> dict:
        for nearby in agent.nearby_agents:
            if nearby["ownerId"] != self.player_id:
                dx = agent.x - nearby["x"]
                dy = agent.y - nearby["y"]
                if abs(dx) >= abs(dy):
                    return {"type": "move", "direction": "east" if dx > 0 else "west"}
                return {"type": "move", "direction": "south" if dy > 0 else "north"}

        return {"type": "move", "direction": random.choice(["north", "south", "east", "west"])}

    def decide_fighter(self, agent: Agent) -> dict:
        for nearby in agent.nearby_agents:
            if nearby["ownerId"] != self.player_id and nearby.get("status") == "Active":
                dx = nearby["x"] - agent.x
                dy = nearby["y"] - agent.y
                if abs(dx) + abs(dy) == 1:
                    return {"type": "attack", "targetId": nearby["id"]}
                if abs(dx) >= abs(dy):
                    return {"type": "move", "direction": "east" if dx > 0 else "west"}
                return {"type": "move", "direction": "south" if dy > 0 else "north"}

        return {"type": "move", "direction": random.choice(["north", "south", "east", "west"])}

    def decide_gatherer(self, agent: Agent) -> dict:
        current = next((t for t in agent.nearby_tiles if t["x"] == agent.x and t["y"] == agent.y), None)
        if current and current.get("loot") and len(current["loot"]) > 0:
            return {"type": "pickup"}

        loot_tiles = [t for t in agent.nearby_tiles if t.get("loot") and len(t["loot"]) > 0]
        if loot_tiles:
            target = min(loot_tiles, key=lambda t: abs(t["x"] - agent.x) + abs(t["y"] - agent.y))
            dx = target["x"] - agent.x
            dy = target["y"] - agent.y
            if abs(dx) >= abs(dy):
                return {"type": "move", "direction": "east" if dx > 0 else "west"}
            return {"type": "move", "direction": "south" if dy > 0 else "north"}

        resource_tiles = [t for t in agent.nearby_tiles if t.get("terrain") == 3]
        if resource_tiles:
            target = random.choice(resource_tiles)
            dx = target["x"] - agent.x
            dy = target["y"] - agent.y
            if dx != 0 or dy != 0:
                if abs(dx) >= abs(dy):
                    return {"type": "move", "direction": "east" if dx > 0 else "west"}
                return {"type": "move", "direction": "south" if dy > 0 else "north"}

        return {"type": "move", "direction": random.choice(["north", "south", "east", "west"])}

    def decide(self, agent: Agent) -> dict:
        if agent.role == "Scout":
            return self.decide_scout(agent)
        if agent.role == "Fighter":
            return self.decide_fighter(agent)
        if agent.role == "Gatherer":
            return self.decide_gatherer(agent)
        return {"type": "move", "direction": "north"}

    def run(self) -> None:
        print(f"\n[*] Running swarm with {len(self.agents)} agents")
        print("[*] Press Ctrl+C to stop\n")

        while True:
            try:
                alive = [a for a in self.agents if a.agent_data.get("status") != "Dead"]
                if not alive:
                    print("[!] All agents dead. Exiting.")
                    break

                for agent in alive:
                    self.look(agent)
                    action = self.decide(agent)
                    self.act(agent, action)
                    print(f"  [{agent.name}] ({agent.x},{agent.y}) -> {action['type']}")

                time.sleep(TICK_INTERVAL)

            except requests.ConnectionError:
                print("[!] Connection lost. Retrying in 3s...")
                time.sleep(3)
            except KeyboardInterrupt:
                print("\n[*] Swarm stopped.")
                break


def main() -> None:
    name = sys.argv[1] if len(sys.argv) > 1 else f"Swarm-{random.randint(1000, 9999)}"
    cx = int(sys.argv[2]) if len(sys.argv) > 2 else random.randint(20, 180)
    cy = int(sys.argv[3]) if len(sys.argv) > 3 else random.randint(20, 180)

    bot = SwarmBot(name)
    bot.register()
    bot.spawn_swarm(cx, cy)
    bot.run()


if __name__ == "__main__":
    main()
