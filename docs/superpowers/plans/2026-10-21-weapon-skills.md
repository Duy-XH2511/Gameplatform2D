# Weapon Skills Implementation Plan

> **For agentic workers:** Execute inline using executing-plans. The user explicitly requested code after approving the design.

**Goal:** Give each weapon two independently configured skills with a shared casting lock and nearest-enemy summoned attacks.

**Architecture:** Serializable skill settings live on Weapon. Weapon's existing cast state owns windup and release; Player routes two inputs and enforces the player-wide lock. A standalone area-effect component handles telegraph, falling visual and one impact.

**Tech Stack:** Unity 6000.3.24f1, C#, Input System, existing PowerShell integration runner.

**Spec:** ../specs/2026-10-21-weapon-skills-design.md

## Global Constraints

- No new dependencies; preserve user changes to the scene and chest assets.
- Two skills per weapon; separate cooldowns; only one cast per player.
- No target consumes no cooldown. Cancel unreleased effects on interruption.

## Review Focus

- Same-frame primary/secondary input cannot double-cast or queue a surprise attack.
- Cooldown expiration during a long cast does not unlock another cast.
- Weapon swaps and death cannot leave delayed damage or a stale casting lock.
- Multi-collider enemies take one area hit, and moving out of the warning ring dodges.
- Melee-only weapons remain eligible for pickup and chest rewards.

### Task 1: Regression coverage

- [x] Add Tests/Unity/WeaponSkillsVerification.cs and include it in Run-CombatVerification.ps1 / CombatIntegrationVerification.cs.
- [x] Add standalone skill-timer checks and observe RED: `Two weapon skills need independent cooldowns and one casting lock.`
- [ ] Observe Unity runtime assertions: Editor startup/import has not reached Play Mode in the automated runs.

### Task 2: Skill execution and integration

- [x] Add WeaponSkill.cs settings and SkillAreaEffect.cs visuals/impact.
- [x] Extend Weapon and WeaponCastState to execute either slot with independent cooldowns and cancellation.
- [x] Route Player / PlayerCombatState through TryUseSkill(int), retaining primary public entry points.
- [x] Make WeaponLootTable validate usable skills rather than require a projectile for every weapon.
- [x] Add SecondaryAttack to Player.inputactions and its event to SampleScene; configure both books and the default wand.
- [x] Update old integration checks only where their private-field assumptions change.

### Task 3: Verify and document

- [x] Run dotnet run --project Tests/CombatTests/CombatTests.csproj. All standalone checks pass, including independent cooldowns, same-frame zero-duration lock and cancellation.
- [ ] Run Tests/Unity/Run-CombatVerification.ps1. Expected: all legacy and skill integration checks pass.
- [x] Compile all runtime, Editor and verification C# against the installed Unity assemblies: `dotnet build Temp/SkillCompile/Compile.csproj --nologo -v quiet -p:NoWarn=0649`; 0 warnings, 0 errors.
- [x] Review diff for unintended scene edits, input conflicts, interrupt/cooldown behavior and missing Unity metadata.
- [x] Document controls and prefab configuration in docs/weapon-skills.md.

## Execution notes

Implementation is authorized by the user's explicit request. Work stays in the current checkout to preserve their local scene and chest work; no commit or external publication is requested.

Independent review found cast completion could precede release because the start frame's full deltaTime was subtracted. Cast completion now uses the same absolute clock as release; boundary coverage was added. Review also requested real during-cast input and disable/released-effect lifecycle coverage, now included in the Unity integration suite.

Verification limitation: Unity batch startup initially stalled in licensing, then stalled during the initial AssetDatabase refresh/package registration. A run reached its 300-second timeout before producing any Play Mode results. Compilation and standalone checks are confirmed; runtime integration is not yet confirmed.
