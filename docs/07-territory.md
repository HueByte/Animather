# 07 — Territory & tile strength

Ownership isn't boolean. Every owned tile has a **strength** (1–10) that
acts as a buffer — enemies have to visit the tile multiple times to flip
it, and friendly visits reinforce it.

## The key numbers

All in [`WorldConfig.cs`](../src/server/Animather.Domain/Configuration/WorldConfig.cs):

| Constant | Value |
|---|---|
| `MinTileStrength` | 1 |
| `MaxTileStrength` | 10 |
| `BaseLockedStrength` | 10 |
| `TileDecayWindowTicks` | 100 |

## Flipping rules (inside `ProcessMove`)

When an agent moves onto a tile, the tile reacts based on who owns it:

```
┌───────────────────────────┬───────────────────────────────────────────┐
│ Previous state            │ Effect of agent stepping on it             │
├───────────────────────────┼───────────────────────────────────────────┤
│ Neutral (OwnerId == null) │ Claimed. OwnerId = agent.Owner, Str = 1.  │
├───────────────────────────┼───────────────────────────────────────────┤
│ Friendly, not base-locked │ Str += 1 up to MaxTileStrength (10).      │
├───────────────────────────┼───────────────────────────────────────────┤
│ Friendly, base-locked     │ Nothing (already locked at 10).           │
├───────────────────────────┼───────────────────────────────────────────┤
│ Enemy, not base-locked    │ Str -= 1.                                 │
│                           │   If Str ≤ 0:                              │
│                           │     OwnerId = attacker, Str = 1.          │
├───────────────────────────┼───────────────────────────────────────────┤
│ Enemy, base-locked        │ Nothing. Base zones are untouchable.      │
└───────────────────────────┴───────────────────────────────────────────┘
```

So to conquer a fully-defended (strength-10) enemy tile, **you need 11
moves onto it** — one to drop it to 0, one to claim it.

And `IsBaseLocked` tiles (the 9 around every player's base) are
*permanently* at strength 10 and can never be flipped. That's your
guaranteed respawn ground.

## Friendly visit tracking

Every move onto a tile the agent owns updates
`Tile.LastFriendlyVisitTick = tickNumber`. This is read by `DecayTiles`
to decide which tiles are being actively garrisoned vs which are abandoned.

## Decay

`DecayTiles` runs once per tick after the action phases. For every tile:

- Skip if `OwnerId` is null, or `IsBaseLocked`, or `Strength == MinTileStrength`.
- Skip if a friendly agent visited recently (`tick - LastFriendlyVisitTick < 100`).
- Otherwise: `Strength -= 1` and refresh `LastFriendlyVisitTick = tick`.

Effect: a tile you haven't revisited for 100 ticks loses one strength.
After strength hits 1 it stays there (no further decay because of the
`Strength > MinTileStrength` guard) — but a single enemy visit flips it,
since 1 → 0 and the check at move-time flips the owner.

So unowned but empty doesn't really happen through decay; abandoned tiles
*become brittle*, waiting to be flipped.

## What counts toward your score?

In `ComputeOwnershipStats`, for each player:

- `OwnedTileCount` = `Σ 1` over tiles they own.
- `StrengthSum` = `Σ Strength` over those tiles.

Then `UpdateScores` sets `player.Score = StrengthSum + floor(WalletBalance)`.

So score is *not* tile count. A sparse, well-garrisoned empire at
strength 10 outscores a sprawling strength-1 one. See [09 — Economy](09-economy.md)
for how the wallet component is fed.

## A worked example

Player A owns a tile at strength 5. Player B pushes a fighter onto it
every tick:

- Tick 1: Str 5 → 4 (B visits; A still owns)
- Tick 2: Str 4 → 3
- …
- Tick 5: Str 1 → 0 → flipped, A's tile is now B's, Str resets to 1.

If A had instead walked a friendly agent onto the tile between B's
visits, the strength would have ticked *up* (or been capped at 10),
resetting the attacker's progress.

This is the core territory-competition loop — it's why having a
front-line Fighter role is meaningful and why Scouts that keep moving
are effective at claiming new ground but bad at holding it.
