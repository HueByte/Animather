# 09 — Economy

BCores are the currency. You earn them from tiles and (half of your
spawn cost back via) salvage. You spend them on spawning. You pay
upkeep every 10 ticks. If your wallet drops below upkeep, agents die.

## The wallet

[`Player.WalletBalance`](../src/server/Animather.Domain/Entities/Player.cs)
is a **`double`**. Fractional income like 0.1 BCores/tile/tick accumulates
so small territories still get paid over time. When the game checks
"can I afford X", it uses `floor(WalletBalance)`. When it spends, it
subtracts the integer cost, leaving fractional remainder.

## Income — `ApplyIncome`

Every tick, for each player:

```
income = (owns base tile ? BaseTileIncomePerTick : 0)
       + OwnedTileCount * OwnedTileIncomePerTick
```

| Constant | Value |
|---|---|
| `BaseTileIncomePerTick` | 5.0 |
| `OwnedTileIncomePerTick` | 0.1 |

"Owns base tile" means you still own `Tile(BaseX, BaseY)` — the center
of your zone. Because base-zone tiles are locked, you always own the
base unless... you actually don't, by design this is impossible outside
of a future "base capture" mechanic. So in practice every alive player
gets the +5/tick base income.

Plus 0.1 BCores per owned tile. Own 100 tiles → 10 BCores/tick on top of
the 5.

`IncomePerTick` is stored on `Player` and surfaced in `/api/me` so bots
can read their own burn rate.

## Upkeep — `ApplyUpkeep`

Runs only when `tickNumber > 0 && tickNumber % UpkeepIntervalTicks == 0`
(every 10 ticks). For each player:

```
cost = aliveAgentCount * UpkeepCostPerAgent    // 1
```

| Constant | Value |
|---|---|
| `UpkeepIntervalTicks` | 10 |
| `UpkeepCostPerAgent` | 1 |

If `floor(WalletBalance) < cost`:

- Kill agents **oldest-first** (FIFO by `SpawnTick`) until the remaining
  roster can be paid for.
- Starved agents die the normal way (see [08 — Combat & salvage](08-combat-and-salvage.md)):
  salvage drops, inventory lands on the tile, status flips to Dead.
- Then deduct the (possibly smaller) cost from the wallet.

If you can pay, the full cost comes out and no one dies.

### Economic implications

- 10 agents cost 10 BCores per upkeep cycle.
- With 100 owned tiles at 0.1/tile/tick, you earn 10 BCores per tick ×
  10 ticks = 100 income per cycle. More than enough to pay for 10 agents.
- With only 20 owned tiles, you earn 2 BCores/tick × 10 = 20 per cycle —
  you can sustain 10 agents but barely, and one upkeep-skip ruins you.
- The base bonus (50 per cycle) is the true survival income — without
  it, most small armies would starve.

## Spawn cost — the ramp

```
cost = SpawnCostMultiplier * aliveAgentCount       // multiplier = 10
```

| Alive agents | Cost of next spawn |
|---|---|
| 0 | 0 |
| 1 | 10 |
| 2 | 20 |
| 3 | 30 |
| … | 10 × n |

So your 5th agent costs 40. Your 10th costs 90. Your 20th costs 190.
Combined with the slot cap (5 + OwnedTileCount/50) you cannot actually
afford a giant roster without a large empire backing it.

## Salvage refunds

When an agent dies, half its `SpawnCost` becomes a `SalvageMarker` on
its tile. Anyone (including enemies) who steps on it within 30 ticks
banks that many BCores to their own wallet. See [08](08-combat-and-salvage.md).

## Scoring

`UpdateScores` runs after income and upkeep:

```
player.Score = strengthSum + floor(WalletBalance)
```

`strengthSum` is the sum of `Tile.Strength` across owned tiles (see
[07 — Territory](07-territory.md)). `floor(WalletBalance)` folds
economic strength into the ranking, so hoarding without expanding
still counts for something.

## Observing your economy

`GET /api/me` returns a `PlayerStateDto` with:

- `WalletBalance` (current).
- `IncomePerTick` (next tick's earnings, pre-upkeep).
- `SpawnCooldownRemainingTicks`.
- `AliveAgentCount` / `SlotCap`.

The feature-test bot prints this every few ticks. The swarm runner prints
it in its status table so you can watch wallets grow as territories expand.
