---
title: Seamless Coop
---

# Seamless Coop v78 for UCU 2.4.10-5B

**Campaign and Career co-op for up to four players in [BATTLETECH UCU](https://github.com/BATTLETECH-Unofficial-Community-Update/BattleTech-UCU)**, on UCU's own multiplayer and the game's own saves. The host loads a save, up to three friends join from Steam, each controls the lance slots the host gives them, and the team stays together through every load, mission and trip to the main menu. Skirmish is left exactly as UCU has it.

[Download (dist)](https://github.com/mindattic/Mods.BattletechUCU.SeamlessCoop/tree/main/dist) · [README](https://github.com/mindattic/Mods.BattletechUCU.SeamlessCoop#readme) · [Versions](https://github.com/mindattic/Mods.BattletechUCU.SeamlessCoop#versions) · [MIT license](https://github.com/mindattic/Mods.BattletechUCU.SeamlessCoop/blob/main/LICENSE)

## Install

1. BATTLETECH UCU 2.4.10-5B with **Mod support** ticked (ModTek). On the launcher's **Mod pack** step choose **No mod pack: play UCU as it is**; nothing there needs setting for this mod.
2. Delete the old `Mods\Mods.BattletechUCU.SeamlessCoop` folder (and any old CampaignCoop, CareerCoop or SkirmishCoop folder), then unzip `Mods.BattletechUCU.SeamlessCoop.v<build>.zip` (the one in `dist/`) into the game's `Mods` folder: it holds the folder `Mods.BattletechUCU.SeamlessCoop`, whose `version.csv` names the build and the UCU 2.x and 3.x releases.
3. **Every player has the same Mods folder**: the same mods at the same version, and the same mods that add Mechs, gear or hardpoints (such as the CAB model packs). Otherwise UCU refuses the join with "WRONG GAME VERSION OR CONTENT".

## Play

1. **Host:** load a Campaign or Career save. Hosting starts by itself on the ship or in a mission.
2. **Invite:** in Steam, right-click a friend > Invite to Game, or click the mod's button in the upper-right corner, open PARTY and press **STEAM INVITE** (**YOUR ADDRESS** copies the Steam id a friend types into UCU's CAMPAIGN > MULTIPLAYER > DIRECT ADDRESS). Friends are let in by themselves, even mid-battle.
3. **Who controls which Mech:** the lance slots M1-M4 are dealt by how many are playing (two players: P1 M1-M2, P2 M3-M4; three: P1 M1-M2, P2 M3, P3 M4; four: one each). The host drags a slot onto a player in PARTY, or uses UCU's OWNER button on the lance screen.
4. **The mission:** each friend with a slot presses READY; the host's button becomes DEPLOY. Afterwards every Mech, its damage, MechWarrior and salvage come home to the host's company.
5. **On the ship** everyone has every screen; only the host answers conversations. Anyone may save into their own folder; saves stay the game's own.
6. **The team stays together:** when the host loads a save, finishes a mission, leaves a battle by loading a ship save or goes to the main menu, everyone follows. A friend who drops out rejoins by themselves.

## On screen

- **Upper right**, always visible: one button with the mod's icon (a hexagon ring with four diamond pips), left of the game's own corner buttons. It opens SEAMLESS COOP, a window laid out like the game's Settings, with tabs **PARTY** (players, slots, invite), **OPTIONS**, **MANUAL** and **CHEATS** (host only).
- **The MANUAL** (a tab of SEAMLESS COOP) explains it all.

## Cheats (host)

REPAIR ALL on the ship; in battle KILL ON HIT, WIN MISSION and RESTOCK ALL AMMO. Every player's game follows.

## Versions

Builds are numbered by commit (v68 is the 68th); `version.csv` in the zip also names the UCU releases. The full history is in the [README](https://github.com/mindattic/Mods.BattletechUCU.SeamlessCoop#versions).

| UCU release | Builds | Date |
|---|---|---|
| 2.4.10-5B | v78 | 2026-12-16 |
| 2.4.8-5B | v66-v77 | 2026-12-13 to 2026-12-15 |
| 2.4.7-5B | v50-v65 | 2026-12-11 to 2026-12-13 |
| 2.4.6-5B | 16 | 2026-12-11 |
| 2.4.5-5B | 17 | 2026-12-10 |

Open source under the [MIT license](https://github.com/mindattic/Mods.BattletechUCU.SeamlessCoop/blob/main/LICENSE), © 2026 MindAttic LLC. A fan-made mod, not affiliated with Harebrained Schemes, Paradox Interactive or the UCU team.
