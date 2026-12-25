# Two skills per weapon

Approved in conversation; the user subsequently requested implementation.

- Every weapon has primary and secondary skills configured on its prefab. Left mouse uses primary; right mouse uses secondary through Input Actions and PlayerInput events.
- Each skill has its own cooldown, cast duration, animation and attack settings. Cooldowns belong to the weapon instance and survive dropping/re-equipping.
- A player can perform only one cast at a time, including zero-cooldown skills and weapon swaps. Inputs during casting are ignored, not queued. Swapping/dropping cancels an unfinished cast.
- Supported attacks: existing projectile, melee area in front of the player, and summoned area strike. Existing books retain their projectile and gain distinct summoned strikes.
- Summons choose the nearest living enemy within range, snapshot its world position, show a warning ring, then drop a visible effect from above and damage each enemy in the area once. No target means no cast and no cooldown. Enemies can escape the marked area.
- Death, disable and unequip cancel unreleased attacks and their markers. Already released effects finish independently.
- Retain existing pickup, chest, movement and projectile behavior. Use existing sprites and Unity drawing primitives, with no new dependencies or scene replacement.

Verification: standalone combat checks plus Unity integration checks for actual input routing, per-skill cooldown, mutual exclusion, targeting, delayed impact, area deduplication, melee without projectiles, interrupted casts and chest eligibility.
