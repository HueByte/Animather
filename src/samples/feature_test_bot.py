"""
Animather - Feature Test Bot (v1 rules)
=======================================
Verbose exploration bot that exercises and demonstrates the v1 rulebook
(BCores wallet, base zone, garrison strength, slot cap, salvage,
spawn cooldown, spawn protection, upkeep). Logs everything; does not
assert. Read the output to watch the rules in action.

Phase plan:

  1. Discover self          — GET /api/me; log base coords, wallet, slot cap, income.
  2. Spawn first agent      — POST /api/agents { name }; server picks coords.
  3. Walk a small square    — N E S W repeated; show strength growth on revisit.
  4. Spawn until slot cap   — keep spawning (with cooldown waits); log rejections.
  5. Watch wallet grow      — every 5 ticks, GET /api/me.
  6. Try to over-spawn      — one more spawn at cap or out of BCores; log error.
  7. Log salvage events     — any salvage seen in /view tiles is printed.
  8. Idle observation       — final 30 ticks, just /api/me.

Usage:
    pip install -r requirements.txt
    python feature_test_bot.py [name]
"""

import argparse
import json
import os
import random
import sys
import time
from datetime import datetime
from typing import Optional

import requests

BASE_URL = "http://localhost:5000/api"
TICK_INTERVAL = 1.1
HTTP_TIMEOUT = 5.0

# Must match Animather:Seeding:TestPlayer in src/server/Animather.Api/appsettings.Development.json
DEV_PLAYER_ID = "dev-test-player"
DEV_API_KEY = "dev-test-key-do-not-use-in-prod"

DIRECTIONS = ("north", "east", "south", "west")


def now() -> str:
    return datetime.now().strftime("%H:%M:%S.%f")[:-3]


def log(phase: str, message: str) -> None:
    print(f"[{now()}] [{phase:^10}] {message}", flush=True)


def log_request(phase: str, method: str, path: str, body: Optional[dict] = None) -> None:
    body_str = f"  body={json.dumps(body)}" if body else ""
    log(phase, f">>> {method} {path}{body_str}")


def log_response(phase: str, resp: requests.Response) -> None:
    try:
        payload = resp.json()
        summary = json.dumps(payload)
        if len(summary) > 240:
            summary = summary[:240] + "..."
    except Exception:
        summary = resp.text[:240]
    log(phase, f"<<< {resp.status_code}  {summary}")


class FeatureTestBot:
    def __init__(self, name: str, api_key: Optional[str], player_id: Optional[str]):
        self.name = name
        self.api_key = api_key
        self.player_id = player_id
        self.agent_ids: list[str] = []
        self.seen_salvage: set[tuple[int, int, int]] = set()  # (x, y, droppedAtTick)

    def _headers(self) -> dict:
        return {"X-API-Key": self.api_key} if self.api_key else {}

    # -- HTTP wrappers ---------------------------------------------------

    def get(self, phase: str, path: str) -> requests.Response:
        log_request(phase, "GET", path)
        resp = requests.get(f"{BASE_URL}{path}", headers=self._headers(), timeout=HTTP_TIMEOUT)
        log_response(phase, resp)
        return resp

    def post(self, phase: str, path: str, body: dict, auth: bool = True) -> requests.Response:
        log_request(phase, "POST", path, body)
        headers = self._headers() if auth else {}
        resp = requests.post(f"{BASE_URL}{path}", json=body, headers=headers, timeout=HTTP_TIMEOUT)
        log_response(phase, resp)
        return resp

    def _wait_tick(self, n: int = 1) -> None:
        time.sleep(TICK_INTERVAL * n)

    # -- Auth ------------------------------------------------------------

    def register(self) -> None:
        resp = self.post("REGISTER", "/register", {"name": self.name}, auth=False)
        resp.raise_for_status()
        data = resp.json()
        self.player_id = data["id"]
        self.api_key = data["apiKey"]
        log("REGISTER", f"player_id={self.player_id}  api_key={self.api_key[:8]}...")

    # -- /api/me ---------------------------------------------------------

    def me(self, phase: str = "ME") -> Optional[dict]:
        resp = self.get(phase, "/me")
        if resp.status_code != 200:
            return None
        data = resp.json()
        log(phase, (
            f"     wallet={data.get('walletBalance'):.2f}  score={data.get('score')}  "
            f"base=({data.get('baseX')},{data.get('baseY')})  "
            f"owned={data.get('ownedTileCount')}  alive={data.get('aliveAgentCount')}/"
            f"{data.get('slotCap')}  income/t={data.get('incomePerTick'):.2f}  "
            f"spawnCD={data.get('spawnCooldownRemainingTicks')}t"
        ))
        return data

    # -- Agents ----------------------------------------------------------

    def spawn(self, phase: str = "SPAWN") -> Optional[dict]:
        body = {"name": f"{self.name}-A{len(self.agent_ids) + 1}"}
        resp = self.post(phase, "/agents", body)
        if resp.status_code != 200:
            log(phase, f"     spawn rejected — server says: {resp.text[:200]}")
            return None
        data = resp.json()
        self.agent_ids.append(data["id"])
        log(phase, (
            f"     agent_id={data['id']}  placed=({data['x']},{data['y']})  "
            f"hp={data['hp']}  spawnCost={data.get('spawnCost')}  "
            f"protectedUntilTick={data.get('spawnProtectionEndsAtTick')}"
        ))
        return data

    def view(self, agent_id: str, phase: str = "VIEW") -> Optional[dict]:
        resp = self.get(phase, f"/agents/{agent_id}/view")
        if resp.status_code != 200:
            return None
        data = resp.json()
        agent = data.get("agent") or {}
        tiles = data.get("tiles") or []
        agents = data.get("agents") or []
        log(phase, (
            f"     pos=({agent.get('x')},{agent.get('y')})  hp={agent.get('hp')}  "
            f"status={agent.get('status')}  tiles={len(tiles)}  others={len(agents)}"
        ))
        # Log the tile under the agent (terrain, owner, strength).
        under = self._tile_at(tiles, agent.get("x"), agent.get("y"))
        if under is not None:
            log(phase, (
                f"     under: terrain={under.get('terrain')}  owner={under.get('ownerId')}  "
                f"strength={under.get('strength')}  baseLocked={under.get('isBaseLocked')}"
            ))
        # Log salvage events visible in this view (dedup on coords + droppedAtTick).
        for t in tiles:
            sal = t.get("salvage")
            if not sal:
                continue
            key = (t["x"], t["y"], sal.get("droppedAtTick"))
            if key in self.seen_salvage:
                continue
            self.seen_salvage.add(key)
            log("SALVAGE", (
                f"     at ({t['x']},{t['y']}): {sal.get('bCoreValue')} BCores  "
                f"dropped@tick={sal.get('droppedAtTick')}  evapAt={sal.get('evaporatesAtTick')}"
            ))
        return data

    def act(self, agent_id: str, phase: str, action: dict) -> bool:
        resp = self.post(phase, f"/agents/{agent_id}/action", action)
        return resp.status_code == 200

    @staticmethod
    def _tile_at(tiles: list, x, y) -> Optional[dict]:
        if x is None or y is None:
            return None
        for t in tiles:
            if t.get("x") == x and t.get("y") == y:
                return t
        return None

    # -- Phases ----------------------------------------------------------

    def phase_discover(self) -> Optional[dict]:
        log("---", "PHASE 1 - Discover self")
        return self.me("ME-1")

    def phase_first_spawn(self) -> Optional[dict]:
        log("---", "PHASE 2 - Spawn first agent (server picks coords)")
        info = self.spawn("SPAWN-1")
        if info is not None:
            self._wait_tick()
            self.view(info["id"], "POST-SPN")
        return info

    def phase_walk_square(self, agent_id: str) -> None:
        log("---", "PHASE 3 - Walk a small square (~15 ticks); watch strength on revisit")
        # Loop NESW four times = 16 moves. Tile under agent should grow strength
        # each time we step back onto a tile we already own.
        for i in range(16):
            direction = DIRECTIONS[i % 4]
            self.act(agent_id, "MOVE", {"type": "move", "direction": direction})
            self._wait_tick()
            if i % 2 == 0:
                self.view(agent_id, f"VIEW-W{i}")

    def phase_fill_slots(self, initial_state: Optional[dict]) -> None:
        log("---", "PHASE 4 - Spawn agents until cap or BCores run out")
        slot_cap = (initial_state or {}).get("slotCap") or 5
        # Try up to slot_cap+1 spawns; the last one (or earlier) should be rejected.
        for i in range(slot_cap + 1):
            state = self.me(f"ME-PRE{i}")
            if state is None:
                return
            cd = state.get("spawnCooldownRemainingTicks") or 0
            if cd > 0:
                log("WAIT", f"spawn cooldown {cd} ticks — sleeping")
                self._wait_tick(cd)
            self.spawn(f"SPAWN-{i + 2}")
            self._wait_tick()

    def phase_watch_wallet(self) -> None:
        log("---", "PHASE 5 - Watch wallet/score grow over 20 ticks")
        for i in range(4):
            self._wait_tick(5)
            self.me(f"ME-W{i}")

    def phase_overspawn(self) -> None:
        log("---", "PHASE 6 - Try to over-spawn (expect rejection)")
        # If we are at cap (or close to broke), this should be rejected.
        # Wait out cooldown first so we test the cap path, not the cooldown path.
        state = self.me("ME-OVER")
        if state is not None:
            cd = state.get("spawnCooldownRemainingTicks") or 0
            if cd > 0:
                log("WAIT", f"cooldown {cd}t — waiting before overspawn attempt")
                self._wait_tick(cd)
        self.spawn("OVER-SPN")

    def phase_idle(self) -> None:
        log("---", "PHASE 7/8 - Idle observation, 30 ticks")
        for i in range(6):
            self._wait_tick(5)
            self.me(f"ME-IDLE{i}")
            # Also peek at the first surviving agent's view to surface salvage.
            for aid in self.agent_ids:
                v = self.view(aid, f"V-IDLE{i}")
                if v is not None:
                    break

    def run(self) -> None:
        if self.api_key is None:
            self.register()
        state = self.phase_discover()
        first = self.phase_first_spawn()
        if first is not None:
            self.phase_walk_square(first["id"])
        self.phase_fill_slots(state)
        self.phase_watch_wallet()
        self.phase_overspawn()
        self.phase_idle()
        log("DONE", "feature test sequence complete")


def main() -> None:
    parser = argparse.ArgumentParser(description="Animather v1 feature exploration bot.")
    parser.add_argument("name", nargs="?", default=None,
                        help="Display name (default: FeatureTest-NNN)")
    parser.add_argument("--register", action="store_true",
                        help="Register a fresh player instead of using the dev-seeded key.")
    parser.add_argument("--key", default=os.environ.get("ANIMATHER_API_KEY"),
                        help="Override API key (env: ANIMATHER_API_KEY).")
    parser.add_argument("--player-id", default=os.environ.get("ANIMATHER_PLAYER_ID"),
                        help="Override player ID (env: ANIMATHER_PLAYER_ID).")
    args = parser.parse_args()

    name = args.name or f"FeatureTest-{random.randint(100, 999)}"

    if args.register:
        api_key = None
        player_id = None
        auth_mode = "register fresh"
    elif args.key:
        api_key = args.key
        player_id = args.player_id
        auth_mode = f"explicit key ({api_key[:8]}...)"
    else:
        api_key = DEV_API_KEY
        player_id = DEV_PLAYER_ID
        auth_mode = "dev-seeded key"

    log("BOOT", f"name='{name}'  auth={auth_mode}  server={BASE_URL}")
    bot = FeatureTestBot(name, api_key=api_key, player_id=player_id)
    try:
        bot.run()
    except requests.ConnectionError:
        log("FATAL", "could not reach the server — is it running on http://localhost:5000?")
        sys.exit(1)
    except requests.HTTPError as e:
        log("FATAL", f"HTTP error: {e}")
        if e.response is not None and e.response.status_code == 401:
            log("HINT", "401 — your key is invalid. Either start the server in Development "
                       "(default) so the dev player is seeded, or pass --register to make a fresh one.")
        sys.exit(1)
    except KeyboardInterrupt:
        log("DONE", "stopped by user")


if __name__ == "__main__":
    main()
