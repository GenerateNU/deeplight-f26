# Potions

Relevant files: AllPotions, Potion, PotionPickup, PotionVisual, PickupBobSpin, Stat, StatHandler, PotionDropper, TempDebugPotionSpawner (all in Assets/Scripts/Potions), HealthPickup (Assets/Scripts/Health)

Requirements: Player needs a Player tag, a StatHandler and a Rigidbody. Gameplay code reads a stat through `StatHandler.GetStat(Stat)` for its effect to apply.

## How Potions Reach the Player
- Potions only come from rooms. Each room prefab has `ItemSpawnPlaceholder` objects with a `SpawnPoint` set to **Item**.
- The first time the player walks into a room, `RoomSpawner` spawns 1–2 items at random item spawn points (set in `Assets/GameAssets/ProcGen Room Datafile`). Items spawn at the same time as the enemies.
- The item table is the potion pickup (weight 2) and the health vial (weight 1). Item prefabs must be tagged **Item**, or RoomData sets their weight to 0.
- Enemies do not drop potions.

## Current Potions
All potions use Multiply: a rolled value `v` multiplies the stat by `1 + v`. Ranges are per rarity, and rarity odds are 70 / 20 / 8 / 2 (Common / Rare / UltraRare / Mythic).

| Stat | Common | Rare | UltraRare | Mythic | Potion cap | Colour |
|---|---|---|---|---|---|---|
| AttackDamage | .06–.10 | .10–.15 | .15–.22 | .25–.35 | ×2.5 | Red |
| HeadshotMultiplier | .08–.12 | .12–.18 | .18–.25 | .30–.40 | ×2.0 | Purple |
| ProjectileSpeed | .06–.10 | .10–.15 | .15–.22 | .25–.35 | ×2.0 | Yellow |
| MovementSpeed | .04–.07 | .07–.10 | .10–.14 | .15–.20 | ×1.6 | Green |
| DashCooldown | −.05–−.08 | −.08–−.12 | −.12–−.16 | −.20–−.25 | ×0.4 floor | Blue |
| DamageTaken (defence) | −.04–−.06 | −.06–−.09 | −.09–−.12 | −.15–−.20 | ×0.5 floor | Silver |
| ParryWindow | .08–.12 | .12–.18 | .18–.25 | .30–.40 | ×2.0 | Orange |
| MaxHealth | .05–.08 | .08–.12 | .12–.16 | .20–.25 | ×2.0 | Pink |

What each stat does in game:
- **AttackDamage, ProjectileSpeed, HeadshotMultiplier**: read by `BaseProjectileBehavior` for player projectiles.
- **MovementSpeed**: read by `ThirdPersonController`.
- **DashCooldown**: multiplies `dashCooldown` (base 1.2s on the Player prefab, so potions earn back a faster dash).
- **ParryWindow**: multiplies `parryInvincibilityFrames` (15 physics ticks, about 0.3s).
- **DamageTaken**: read by `HealthComponent` when the player takes damage.
- **MaxHealth**: multiplies the player's starting max health. Any max health gained is also healed.

Stats with no potion: AttackRate, ProjectilePierce and ProjectileLifespan are read by code (tarot cards use Pierce), but no potion changes them.

## Stats and Caps (StatHandler)
- Each stat's final value is `(base + adds) × multiplier`. Potions are applied first, then tarot card modifiers.
- **Potion caps**: every StatEntry on the Player's StatHandler has `minPotionMultiplier` and `maxPotionMultiplier`. They clamp the combined potion multiplier only, so stacking potions stays fair. Tarot cards are never capped (e.g. Heal on Dash needs DamageTaken to reach 0).
- `StatHandler.OnStatChanged` fires when a stat's value changes. HealthComponent uses it for MaxHealth.
- **The Stat enum has pinned numbers.** Unity saves enums as numbers, so never renumber or reuse one; add new stats at the end. Numbers 6 (DashDistance) and 8 (DashInvincibilityTime) were removed. StatHandler drops saved entries for stats that no longer exist.

## Adding a Potion
1. If it's a new stat, add it to the end of the `Stat` enum with the next number, and read it in gameplay code with `GetStat`.
2. In `Assets/Resources/AllPotions`, add an element:
   - **Stat**: what stat the potion affects
   - **Ranges**: 4 entries, in order Common, Rare, UltraRare, Mythic. Use the same min and max for a fixed value.
   - **Operation**: Add adds the rolled value to the base. Multiply applies `1 + value`, so 0.1 is +10% and −0.1 is −10%.
   - **RngStreamsConfig**: the RngStreams asset in Assets/GameAssets/RngStreams
3. Add a colour for it on `PotionPickup.prefab` → PotionVisual → Stat Colors. Without one it uses the fallback colour (white).
4. Optionally set a potion cap on the Player prefab's StatHandler entry for that stat.

New potions show up in room spawns automatically. Every AllPotions entry is equally likely; rarity weights are on the AllPotions asset.

## The Pickup Prefab
`Assets/Prefabs/Pick-ups/PotionPickups/PotionPickup.prefab` is the round flask, tagged Item, with a trigger collider and three scripts:
- **PotionPickup**: with **Randomize On Spawn** on (default) it rolls a random potion and rarity from AllPotions when it spawns. Turn it off to hand-place a specific potion; its Stat/Rarity/Operation must match an AllPotions entry. It plays the potion pickup sound and is granted once only.
- **PotionVisual**: colours the liquid, the point light and the particles by stat. Rarer potions glow brighter (Emission / Light Intensity By Rarity). It finds the liquid by **Liquid Material** (RarityMat), falling back to a child named Liquid. Colours are set per pickup, so the shared material is never changed.
- **PickupBobSpin**: hovers above the spawn point, spins and bobs. On spawn, dust gathers where the item will be (the same `DoorPoofEffect` as doors locking), then the item pops in. Its colliders and lights stay off until then. Turn this off with **Appear With Dust**.

## Health Vial
`Assets/Prefabs/Pick-ups/HealthPickups/HealPickUp.prefab` heals 20 and is tagged Item, so rooms spawn it too. It uses PickupBobSpin like potions. If the player is at full health the vial stays where it is.

## Sounds
Pickup sounds go through `AudioManager` (`PlayPotionPickup`, `PlayHealthPickup`), so they aren't cut off when the pickup is destroyed. Set the clips on `Assets/Resources/AudioManager.prefab` under Pickup SFX. Both currently use Health Pickup A; swap in a dedicated potion sound when there is one.

## For Testing
- `TempDebugPotionSpawner` spawns a random potion near the player when Q is pressed. Add an empty GameObject with `PotionDropper` (assign PotionPickup.prefab and the RngStreams asset), and an empty GameObject with `TempDebugPotionSpawner` pointing at that dropper and the player.
- `PotionDropper.OnDeath()` rolls `chanceOfDrop` (15%) before dropping; `Drop()` always drops. It isn't used by the game loop, only for testing.
