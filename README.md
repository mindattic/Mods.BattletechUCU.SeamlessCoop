# Mods.BattletechUCU.SeamlessCoop

**v124** for UCU **2.4.10-5B** and UCU **3.0.5-1B** (Unity 7), one zip for both · [Download](https://github.com/mindattic/Mods.BattletechUCU.SeamlessCoop/releases/latest) · [Release notes](https://github.com/mindattic/Mods.BattletechUCU.SeamlessCoop/releases) · [Web page](https://mindattic.github.io/Mods.BattletechUCU.SeamlessCoop/) · [Versions](#versions) · [MIT license](LICENSE)

**Campaign and Career co-op for up to four players** in [BATTLETECH UCU](https://github.com/BATTLETECH-Unofficial-Community-Update/BattleTech-UCU), played with the game's own saves. The host starts the game, up to three friends join from Steam, each player controls the lance slots the host gives them, and **the team stays together** through every load, mission and trip to the main menu.

Part of the **BattletechUCU** mods. SeamlessCoop is all of the co-op in one mod: **Campaign** and **Career** co-op (it replaces CampaignCoop, CareerCoop and SkirmishCoop). **Skirmish is left exactly as UCU has it.** UCU's own chat stays the party's chat. The co-op code is this repo's (`src\Coop`); [BattletechUCU Shared](https://github.com/mindattic/Mods.BattletechUCU.Shared) supplies the build and the common code every BattletechUCU mod compiles in.

Requires BATTLETECH UCU installed with **Mod support** ticked (ModTek). On the launcher's **Mod pack** step choose **No mod pack: play UCU as it is**: nothing there needs setting for this mod. **Every player has the same Mods folder**, the same mods at the same version: anything that adds game data (Mechs, gear, hardpoints, such as the CAB model packs) must match, or UCU refuses the join with "WRONG GAME VERSION OR CONTENT" (see [Problems](#problems)).

## Install

**Download the release:** the zip on the [latest GitHub release](https://github.com/mindattic/Mods.BattletechUCU.SeamlessCoop/releases/latest) (its notes list everything that changed, the bug fixes and the tests), or the one zip in [`dist/`](dist/), named `Mods.BattletechUCU.SeamlessCoop.v<build>.zip` (for example `Mods.BattletechUCU.SeamlessCoop.v124.zip`). The same zip runs on **UCU 2.x** (`BATTLETECH-UCU`) and **UCU 3.x** (Unity 7, `BATTLETECH-UCU-U7`). It holds one folder, `Mods.BattletechUCU.SeamlessCoop` (the mod's full name, as its DLL), with a `version.csv`: a header row `SeamlessCoop,UCU2.x,UCU3.x` and one row, the build and the UCU 2.x and 3.x releases it was checked against:

```
SeamlessCoop,UCU2.x,UCU3.x
v124,2.4.10-5B,3.0.5-1B
```

Delete your old `Mods\Mods.BattletechUCU.SeamlessCoop` folder (keep its `modstate.json` and `imported\` if you like), then unzip into the game's `Mods\` folder (`BATTLETECH-UCU\Mods\`, or `BATTLETECH-UCU-U7\Mods\` for UCU 3.x), so you have:

```
BATTLETECH-UCU\Mods\Mods.BattletechUCU.SeamlessCoop\Mods.BattletechUCU.SeamlessCoop.dll
BATTLETECH-UCU\Mods\Mods.BattletechUCU.SeamlessCoop\mod.json
```

Also remove any older `Mods\Mods.BattletechUCU.SeamlessCoop.<release>` or `Mods\SeamlessCoop` folder, or the game loads the mod twice.

Remove the CampaignCoop, CareerCoop and SkirmishCoop folders if you had them (`Mods.BattletechUCU.CampaignCoop` and so on; building with `build.ps1` does that for you): SeamlessCoop replaces all four, and they must not be installed with it.

**Or build it** (Windows, PowerShell, game closed): clone this repo and run `build.ps1` (`-GameDir "<your BATTLETECH-UCU folder>"` for another path). It clones BattletechUCU Shared beside this folder if it isn't there, builds against your UCU, writes `dist\`, and installs into `Mods\Mods.BattletechUCU.SeamlessCoop` (`tools\deploy.ps1`: the old folders removed, the zip unzipped), in UCU 3.x's folder too (`-Game3Dir`, default `BATTLETECH-UCU-U7`) when it is installed. `test.ps1` also runs the tests.

Check it loaded: start UCU, then open `Mods\Mods.BattletechUCU.SeamlessCoop\Mods.BattletechUCU.SeamlessCoop.log`. It should say `patches applied`, after a start-up line naming the UCU line (2.x or 3.x) and release it found.

## The team stays together

Invite your friends once, even from the main menu, and they stay in your game:
- **Load any save** (Campaign or Career, on the Argo/Leopard or mid-battle): everyone follows. A save from another campaign, or a switch from Campaign to Career, is loaded fresh on their games.
- **Finish a mission:** everyone sees the same after-action screens and comes back to the ship with you. Every Mech of the lance, with its damage, MechWarrior and salvage, comes home to your company, whoever played it.
- **Go back to the main menu:** the session stays open; NEW or LOAD brings everyone along.
- **Someone drops out:** their game rejoins by itself; in battle their Mechs wait for them. They keep their player number and colour.

Players are numbered by when they first joined: **P1 is the host (blue), then P2 (orange), P3 (purple) and P4 (green)**. A 5th player can't join a full session. **Nothing is put in the save:** saves are the game's own, written exactly as always.

## On screen

One always-visible button sits in the upper-right corner: on the ship, in missions and at the main menu (so a party can form there; the rest of the main menu is the game's own). It is a copy of the game's smallest corner button (in battle the retreat and menu buttons, on the ship the menu button), placed just left of that row, same size, transparency and hover look, with the mod's own icon: a hexagon ring with four diamond pips, a lance of four. Where the game has no button in the corner (main menu) it is drawn in the corner itself. It is never drawn over a loading screen.

It opens **SEAMLESS COOP**, one window in the middle of the screen laid out like the game's Settings: title and CLOSE on top, tabs down the left. The button, CLOSE or ESC closes it.

- **PARTY:** the players in their colours with their Steam ids, and who is rejoining. **On the ship**, where each one is: "Mech Lab: Blackjack BJ-1", "Barracks: Hawke", "Store". **In battle**, under each player, the lance slots **M1-M4** they control: the host drags a slot onto a player to hand the Mech over (a line in their colour shows where it lands). **STEAM INVITE** and **YOUR ADDRESS** (copies your Steam id for a friend's Direct Address); the host can KICK a friend and STOP WAITING.
- **OPTIONS:** TEXT SIZE, YOUR COLOUR (one of twenty, never one another player has) and SKIP INTROS.
- **MANUAL:** how co-op works, one section a page; BACK and NEXT page through it, and it starts at page 1 each time the tab is picked. Under every page: "Seamless Coop v" and the UCU release running (for example "Seamless Coop v2.4.10-5B").
- **CHEATS** (host only): **REPAIR ALL** on the ship; in battle **KILL ON HIT** (a switch: while on, every enemy a players' Mech hits loses its head and its pilot), **WIN MISSION** and **RESTOCK ALL AMMO**. Every player's game follows; KILL ON HIT and RESTOCK ALL AMMO take effect between attacks.

**In battle, everyone sees what the others plan:**
- When a player picks an action for a Mech they control, the others see it above that Mech's pilot portrait, the action's whole name in the player's colour with a black outline: MOVE, SPRINT, JUMP, ATTACK, PRECISION STRIKE, VIGILANCE, BRACE, or an ability's own name. The label never grows wider than the portrait.
- While a player picks a spot to move to, the others see one of the game's movement dots there in that player's colour, gently pulsing.
- A player aiming at a combatant (Attack, Precision Strike, Sensor Lock, a single-target ability), or using an action on their own Mech (Brace, Vigilance, Coolant Vent), shows the others a pulsing marker on it in their colour.
- Each player's movement circles take their colour. A Mech that is done, or that is another player's, shows no plan.
- Someone joining mid-battle is named on a line at the top of the screen for everyone. UCU lets a joiner in when the turn passes to another team, so on the players' turn the host's lance braces (one Mech a second, the game's own DONE) to let them in.

**Conversations and videos:** everyone watches; the host answers. A friend's click on an answer is their pick: a small square in their colour beside it on every screen, gone when the question changes. A story video ends early only when everyone watching presses ESC: a line under it says who is ready and who it waits for. Alone, ESC skips as always.


## Play

1. **Host:** load any Campaign or Career save (ship or battle). Hosting starts by itself. Steam must be running.
2. **Invite:** STEAM INVITE in PARTY, or in Steam right-click a friend → **Invite to Game**: on the ship or in battle. They're let in automatically, at any time, even mid-battle. A Steam invite goes through Steam's relay: no port forwarding or VPN. A friend without a Steam invite uses UCU's own CAMPAIGN → MULTIPLAYER → Direct Address with the Steam id from YOUR ADDRESS.
3. **Who controls which Mech:** only the PARTY tab decides; who picked or fitted the Mechs doesn't matter. The lance has slots M1-M4, and whatever Mech is fielded in a slot is played by that slot's player. They're dealt by how many players the party has, again when a new player takes a seat (a drop and rejoin keeps everything as the host set it): alone you have all four; two players P1 M1-M2, P2 M3-M4; three P1 M1-M2, P2 M3, P3 M4; four one each (`SplitByPlayers`). The host changes it by dragging a slot in PARTY in battle; on the lance screen UCU's own OWNER button does the same. In battle a Mech changes hands between Mech turns. A player with no slots watches. Portrait borders show each Mech's player in their colour.
4. **The mission:** the host picks the contract and fills the lance. Each friend who controls a slot presses **READY** in their MISSION SETUP box (and can take it back); the host's button becomes **DEPLOY** once everyone is ready.
5. **On the ship your friends have every screen** you have: Mech Bay and Mech Lab, Store, Barracks, Engineering, Star Map, contracts and events, and the Captain's Quarters (spending level, alliances, heraldry): they're given it all when they connect (`GuestFullAccess`). Their changes go through your game, so everyone's stays the same. **Check-out and check-in:** a Mech open in someone's Mech Lab is theirs until they leave it (UCU's own lock: the second to open it sees it read-only), and every Mech Bay shows it with the game's repair overlay in their colour, "P2 EDITING". A MechWarrior whose Barracks page someone has open is theirs until they leave the page or pick another: anyone else's training, dismiss and customise are refused, and the roster shows "P2 EDITING". Storage parts in someone's build can't be sold (UCU) or scrapped (the mod), and the store's last item goes to the first buyer. When the host's game refuses something because of a check-out, the reason is in words ("Player 2 is editing this 'Mech. Repair waits until they leave the Mech Lab.").
6. **Save as usual,** host or guest, on the ship or in battle, into your own save folder (`GuestCanSave`). The slot plan lasts until the game closes and is dealt again after a restart.

### No keys to learn

Everything is done with the mouse (the game's own chat keeps its keys).

## Settings (`mod.json` → `Settings`)

| Setting | Default | What it does |
|---|---|---|
| `FixedLanceSplit` | `true` | The lance screen's owners follow the slot plan in PARTY (a slot planned for someone who isn't here is the host's) |
| `SplitByPlayers` | `true` | When a new player takes a seat, the slots are dealt by how many players the party has |
| `NewPlayersSpectate` | `true` | With `SplitByPlayers` off: a new player controls no slots until the host gives them one. `false`: the fixed split, host M1-M2 and friend M3-M4 |
| `GuestsAlwaysReady` | `false` | Off: each friend with a slot toggles READY and the host's button becomes DEPLOY once all are ready. On: friends count as ready |
| `MaxPlayers` | `4` | Players per session, the host included (2-4; UCU's limit is 4) |
| `MirrorCrewChats` | `true` | One-on-one crew chats on the host's ship reach every guest |
| `ShowPartnerChanges` | `true` | Ship toasts tell you what another player changed ("GunGreenEyes refit Blackjack.") |
| `WinTakesAllSalvage` | `true` | WIN MISSION first takes out every enemy pilot, so every enemy Mech is fully salvageable |
| `WinMissionMaxRewards` | `true` | WIN MISSION pays 100% C-Bills, salvage share and reputation |
| `BattleSavesAreCoop` | `true` | Any battle save reopens co-op when loaded |
| `GuestCanSave` | `true` | Saving works in co-op for everyone, into each player's own save folder |
| `ShowOwnerColors` | `true` | Colour portrait borders by the Mech's player (P1 blue, P2 orange, P3 purple, P4 green) |
| `ShowCoopHelp` | `true` | A short co-op note at the start of each co-op battle |
| `AutoHost` | `true` | Loading a save starts hosting, so Steam's Invite to Game works without the MULTIPLAYER panel |
| `HideMultiplayerButton` | `true` | Hide UCU's MULTIPLAYER button in the Esc menu (the main menu is left as it is) |
| `InviteFromMainMenu` | `true` | The party can form at the main menu: the corner button is there too, the Steam lobby opens already, and an accepted invite waits until the host loads a save |
| `AutoAcceptJoins` | `true` | Let in anyone who joins (banned players excepted) without approving them |
| `WaitForHostSeconds` | `300` | Guest: how long to keep trying a host who hasn't loaded a save yet, or who dropped |
| `AutoRejoin` | `true` | Guest: when the connection to a Steam host drops, rejoin by itself |
| `HostedBattlesAreCoop` | `true` | Every battle launched while hosting can be joined mid-battle, even launched alone |
| `GuestWatchesConversations` | `true` | Guests see conversations but only the host picks answers |
| `GuestFullAccess` | `true` | Friends get every ship screen when they connect. Off = UCU's MULTIPLAYER checkboxes decide |
| `ShowPlayersOverlay` | `true` | The corner button and the SEAMLESS COOP window |
| `SkipIntros` | `true` | Skip the boot logos and opening video (UCU's own SkipIntro) |

## Extending the mod

Read `NOTES.md` first (every UCU type, private field and method the mod touches, and how UCU's co-op works), then the class summary at the top of the file you change: each one says what the class is for, the owner's decision behind it, and how it is meant to grow.

### Where things are

| Place | What it holds |
|---|---|
| `src\Main.cs` | ModTek's entry point: `CoopCore.Start`. |
| `src\Coop\CoopCore.cs` | Start-up (Harmony, settings, the patches), `ModSettings` (every `mod.json` setting with its default), `CoopModes`. |
| `src\Coop\CoopRules.cs` | **Every decision and every text**, pure C# with no game types, so the tests can run it: the slot deal, seats, colours, the MANUAL (`InfoPages`, `ManualTitle`), the corner button's icon and placement (`CoopMarkCoverage`, `CornerRow`, `LeftOfRow`, `CornerFallback`) and the tabs (`MenuTabs`), the host-to-guest message formats (`Encode*` / `Decode*`). |
| `src\Coop\LanceSplit.cs` | The slot plan: which seat controls lance slots M1-M4. |
| `src\Coop\Patches\` | Harmony patches and the on-screen pieces. They only read and write game state and call `CoopRules`. |
| `tests\Coop\` | NUnit tests of the rules and texts. |
| `tests\Game\` | Tests against UCU's own DLL: every patch target, parameter and private member exists (`PatchTargetTests`); the invite chain; the package. |

On screen: `CornerButton` draws the one corner button; `SeamlessCoopScreen` is the one centred window with the tabs PARTY (`PlayersOverlay`), OPTIONS, MANUAL and CHEATS (`CoopSettingsPage.DrawOptions` / `DrawManual` / `DrawCheats`). Everything is drawn in the game's own look: `CoopLook` and Shared's `GameLook`, never `GUI.skin`.

### Rules every change keeps

- Decisions and texts go in `CoopRules` with a test; a patch only reads and writes game state.
- Anything that changes a battle must happen on **every** player's game: each game plays the battle's orders out itself. The host does it and sends a `ccoop|` message; each guest does the same (see `KillOnHit`, `RestockAmmo`).
- Nothing co-op goes into a save. State lives in memory (seats, slot plan) or in PlayerPrefs (window place, switches).
- Mouse only. Say "Mech", never "'Mech". Labels stay short.
- The main menu and the game's Settings stay the game's own; the mod's one control is the corner button.

### Recipes

**A cheat** (host only, in SEAMLESS COOP > CHEATS):
1. Write a static class in `src\Coop\Patches\` with `Run(CombatGameState)` (or a `Toggle` for a switch). Refuse unless `WinMission.Allowed(combat)` (co-op: host only).
2. If it changes the battle: send a `ccoop|<name>|v1|...` message to every guest (`CoopSync.Send` over `FixedLanceSplitPatch.Clients`), add a `Receive(string)` to `CoopSync.Receive` (`SyncPatch.cs`) and apply it on the next frame from a `Tick` called in `Invite.Tick` (`InvitePatch.cs`). `KillOnHit.cs` holds both kinds.
3. Add it to the `cheats` list in `CoopSettingsPage.DrawCheats`: it lays out three a row by itself. Name it in the MANUAL's SETTINGS AND CHEATS page and in this README.

**A setting** (`mod.json`): add a public field with its default to `ModSettings` (`CoopCore.cs`), the same key and value to `mod.json`'s `Settings`, and a row to the Settings table above. The package test fails if `mod.json` and the code disagree. A switch the player changes in game goes in SEAMLESS COOP instead: a `Check(...)` row in `CoopSettingsPage.DrawOptions`, kept in PlayerPrefs.

**A host-to-guest message:** an `Encode`/`Decode` pair in `CoopRules` starting with `CoopRules.SyncPrefix` and a version (`ccoop|plan|v1|...`), a round-trip test (`SyncMessageTests`), sending in `CoopSync`, receiving in `CoopSync.Receive`. A guest without the mod drops `ccoop|` messages, so they are always safe to send.

**A Harmony patch:** a class with `[HarmonyPatch(typeof(UcuType), "Method")]` in `src\Coop\Patches\`; wrap the body in try/catch and log, so a failure never stops the game. Add its name to `TheModHasTheExpectedPatches` (`tests\Game\PatchTargetTests.cs`); the other tests there check the target, its parameters and any private member reached by name against UCU's DLL. Note the UCU code it relies on in `NOTES.md`.

**A MANUAL page:** add `("TITLE", text)` to `CoopRules.InfoPages` in play order, bullets with `b + "...\n"`, under 800 characters (`ModRulesTests`). Every page is titled `ManualTitle` (Seamless Coop v + the UCU release).

**A button in PARTY:** in `PlayersOverlay.DrawTab`, a bool for when it shows beside `canInvite`/`canShare`, counted in `n`, drawn in the `inviteRow` block.

**A tab:** add its name to `CoopRules.MenuTabs`, draw it in `SeamlessCoopScreen`. Co-op notices go to the mod's log file only.

### When UCU updates

`TARGET_VERSION.txt` names the UCU release the mod was checked against: line 1 UCU 2.x (also `mod.json`'s Version), line 2 UCU 3.x. Shared's nightly watch bumps line 1 and `mod.json` when UCU 2.x releases, builds and runs the tests. If `tests\Game` fails, UCU changed something a patch relies on: `NOTES.md` says what each patch expects.

UCU 3.x isn't watched yet: when it updates, compare its DLLs with the last checked release (`NOTES.md`, "UCU 3.x", says how 3.0.3-1B and 3.0.5-1B were checked), then set line 2. Until then deploying warns that the game's UCU isn't the release the zip names, and `PatchTargetTests.TargetVersionNamesTheInstalledUcu` fails on that line. A patch that must differ between the lines gets one class per line marked `[ForUcu(2)]` / `[ForUcu(3)]`; `test.ps1` runs the game-code tests against both games.

## Test alone

Run a second copy of the game on the same PC and join yourself: `tools\second-player.ps1 -Launch` makes (or refreshes) the copy and starts it. Host in your own game, then in the copy open the main menu's CAMPAIGN → MULTIPLAYER and join your game under Local Network. Everything is real co-op. Steam must be running.

## Staying up to date with UCU

Every BattletechUCU mod is built for one UCU release at a time (`TARGET_VERSION.txt`); SeamlessCoop for one UCU 2.x and one UCU 3.x release. On the owner's PC a nightly job keeps all of them there and installed, with no one at the keyboard (BattletechUCU Shared, `tools\ucu-watch.ps1`): when UCU releases, it updates UCU, moves every mod to the new release, builds and tests them, and if nothing had to change commits the new `dist\` zips, pushes them and installs them in the game. When code has to change, Claude Code ports the mods on branch `auto/ucu-<release>` and opens pull requests; once merged, the next night installs them. Every build of this mod, the nightly one included, installs into both games (UCU 3.x's when it is installed). The watch follows UCU 2.x releases only; a UCU 3.x update is caught by the deploy warning and the tests above. Details in Shared's README.

## Problems

**"WRONG GAME VERSION OR CONTENT ... Game data mismatch (def hash)"** when a friend joins: UCU's own check found that your two games load different game data. Compare both `BATTLETECH-UCU\Mods` folders and make them the same: the same UCU release, the same mods at the same version, no extra mod that adds Mechs, gear or hardpoints on one side only (the CAB model packs add hardpoint data, so both players need the same CAB folders or neither), no leftover CampaignCoop, CareerCoop, SkirmishCoop or BattleLog folder, and no mod pack linked in the launcher. Then restart both games and invite again.

**A friend can't connect** (DIRECT ADDRESS or a Steam invite that never arrives): put an empty file named `coop-network-log.txt` in the game's folder (beside `BattleTech.exe`) on both games, restart and try again: `Mods\.modtek\battletech_log.txt` then holds UCU's own connection steps (its `[R4]` lines: transport, Steam socket, probe, connect, and why it closed). Typing your own Steam id into DIRECT ADDRESS can't work: Steam doesn't connect an account to itself.

**Deploying warns "UCU here is X, but this build was checked against Y":** the game's UCU was updated after this build was checked. It usually still works; the next build checked against X fixes it.

Anything else: send `Mods.BattletechUCU.SeamlessCoop.log` (in the mod's folder), `Mods\.modtek\battletech_log.txt` and `Player.log` (`%USERPROFILE%\AppData\LocalLow\BTUCU\BattleTechUCU\Player.log`).

## Status

**v124**, for BATTLETECH UCU **2.4.10-5B** and UCU **3.0.5-1B** (Unity 7), up to four players. Released on GitHub as [v123](https://github.com/mindattic/Mods.BattletechUCU.SeamlessCoop/releases/tag/v123) (v124 changes only this README). One DLL: it finds the UCU line at start-up and logs it.

Tests (`.\test.ps1`, NUnit), all passing at v123: **367** against UCU 2.4.10-5B (the co-op rules, UCU's invite chain, every patch target in UCU's DLLs, the package) and **21** against UCU 3.0.5-1B (every patch target and the invite chain in 3.x's DLLs). They prove the rules and that every piece of UCU the mod reaches still exists; real network play and what is drawn on screen are checked by playing.

Played on one PC with two and three copies of the game (two Steam sessions of one account, `tools\second-player.ps1`), UCU 2.x:
- three players: the lance split P1 M1-M2, P2 M3, P3 M4 on every screen, READY and DEPLOY, the right owner on every Mech in battle;
- a friend dropping out mid-battle and rejoining with their Mechs; the host loading a battle save and a friend dropping in mid-mission with their slots;
- the host's game killed mid-battle: the guest retries for 5 minutes and gets their Mechs back in the reloaded battle; the host's KICK mid-battle; the host ending the session and the guest coming back by itself when the host hosts again (2 s after hosting starts);
- the host's LOAD GAME on the ship keeping the guest, the loaded campaign there in under a second;
- aim markers (P2 aiming at a turret shows the host a ring on it in P2's colour), conversation picks, the unanimous video skip (both games stopped within 25 ms), the Mech Lab check-out refusing the host's time and REPAIR in words, a killed game's check-out freed 22 s later, a guest negotiating a contract.

Every way in, out and across, and how each played: [`docs/coop-scenarios.md`](docs/coop-scenarios.md).

Built and tested, not yet played: the MechWarrior check-in when a battle starts (v108), the game-font lines (v109, v111), the crew-chat camera (v110), the bug-hunt fixes (v119-v121), anything with two players on UCU 3.x. Not tried yet: a whole mission played to its end with a friend who joined mid-mission, two players on separate PCs in the Mech Lab. A real Steam invite to a friend on another account has reached the host's game (UCU's content check then needs both Mods folders to match, see Problems).

## Versions

From v50 (owner, 2026-12-12) every build is numbered by its commit: v50 is the repo's 50th commit, and each commit after it is one more. The zip is `Mods.BattletechUCU.SeamlessCoop.v<build>.zip` with the folder `Mods.BattletechUCU.SeamlessCoop` in it, and its `version.csv` (the build, then the UCU 2.x and 3.x releases; `version.txt` before v123); the UCU release stays in `TARGET_VERSION.txt` and `mod.json` (MOD7-T48: no UCU release in the zip's name). Before v50 the version was the UCU release alone, and within one UCU release the builds were counted by the commits that changed `dist\`; the date is the commit's.

### 2.4.10-5B (UCU 3.x: 3.0.3-1B, then 3.0.5-1B)

The [v123 release](https://github.com/mindattic/Mods.BattletechUCU.SeamlessCoop/releases/tag/v123) lists every change since v66 by area, the bug fixes, the tests added and removed, and what was played.

- **v124** (2026-12-17): this README brought up to v123: status, install for both lines, what each player sees in battle, check-outs, conversations and videos, UCU updates, problems, and the builds missing below. Same code as v123.
- **v123** (2026-12-17): the zip's `version.txt` is `version.csv`, a header row and one row: `SeamlessCoop,UCU2.x,UCU3.x` / `v123,2.4.10-5B,3.0.5-1B`. Checked against UCU 3.0.5-1B. It stays in step with the games: deploying warns when a game's UCU (`BattleTech_Data\build-label.txt`) isn't the release the zip names for its line, and `PatchTargetTests.TargetVersionNamesTheInstalledUcu` fails until the mod is checked against it. Released on GitHub.
- **v122** (2026-12-17): UCU 3.0.5-1B checked against 3.0.3-1B: 17 types and 77 method bodies changed (graphics, URP, shader fallbacks, SQLite preload, AdvancedGraphicsSettings, DataManager.Update, DialogResult; Mech, Vehicle and Turret heat, stability and armour properties made virtual), none the mod patches or calls; ModTek still 5.0.13. The 3.x patch-target test finds HarmonyX in ModTek's `lib\coreclr10`; the split test follows the dropped-guest rule.
- **v121** (2026-12-17): KILL ON HIT and RESTOCK ALL AMMO take effect between attacks on every game; a late conversation pick waits for its own question instead of marking the next; change toasts name the right player of four; when the last guest drops, their slots go back to the host; a loading screen covers a contract start held while the host's session comes in; the old `NextSeat` and `PretendPlayerOf` are gone.
- **v120** (2026-12-17): bug hunt: KILL ON HIT kills again (stray shots credited to the Mech that fired); a held contract start survives a late session or a new game; UCU 3.x draws the move dots once a frame; connected guests stop waiting.
- **v119** (2026-12-16): bug hunt: battles started with nobody hosting can be joined; the version check tells two builds of one UCU release apart; deploying never leaves the game without the mod.
- **v118** (2026-12-16): one zip for both lines: `version.txt` names the UCU 2.x and 3.x releases, and deploying installs into both games' Mods folders. The MANUAL's footer shows the release that is running.
- **v117** (2026-12-16): one DLL for UCU 2.x and 3.x (Unity 7): the log names the line and release at start-up, and the others' planned move dots are drawn in 3.x's moved UI pass too.
- **v116** (2026-12-16): the MANUAL is a tab of SEAMLESS COOP (BACK and NEXT, page 1 again each time the tab is picked) instead of popups; SKIP MANUAL and OPEN MANUAL are gone, and nothing of the mod's opens by itself at the main menu.
- **v115** (2026-12-16): `NOTES.md` compares UCU 3.0.3-1B with 2.4.10-5B for every piece the mod touches: one change (the UI pass the move dots draw in) needed a patch of its own.
- **v114** (2026-12-16): built for UCU 2.4.10-5B. UCU 2.4.9-5B took in two of the mod's co-op fixes: friends load the host's other campaign fresh, and friends follow the host to the ship when the host loads a ship save in the middle of a battle. The mod's own versions of both are removed (UCU's run instead), with the `FollowHostAcrossSaves` setting; a test fails if UCU ever drops them. The tests left stale by v69-v77 (the LOG and PLAYERS that became PARTY) are brought up to date.

### 2.4.8-5B

- **v113** (2026-12-16): the `dist\` zip carries every commit up to the old-ticket cleanup; v112 closed or rejected the old tickets MOD7-T2 to MOD7-T61.
- **v111** (2026-12-16): the joining and video-skip lines draw with their font's own material (one copied from another label may carry a mask that hides the text).
- **v110** (2026-12-16): a guest keeps their own view while the host's crew chat replays: every line turned the camera to the speaker, and in a room that isn't drawn (the Leopard's) that left a white void behind the dialogue. Story conversations with a title card keep the game's rooms and cameras.
- **v109** (2026-12-16): the joining line in battle and the video-skip line are drawn in the game's own font (TextMeshPro, white with a black outline) instead of Unity's default font.
- **v108** (2026-12-16): the host frees every MechWarrior when a battle starts: a check-in sent just as the battle began was refused and left the MechWarrior checked out through the battle and after.
- **v106** (2026-12-16): a friend who joins sees the conversation playing now, never one that ended: UCU sent every joiner its last conversation, which replayed over whatever their screen showed.
- **v104** (2026-12-16): a guest whose host ended the session (MAIN MENU > END THE SESSION, UCU's CAMPAIGN CLOSED) rejoins by itself once the host hosts again; a kicked or banned guest still stays out. Played.
- **v100, v102, v103** (2026-12-16): the co-op scenario matrix played on: the host's LOAD GAME keeps the guest, the host's game killed mid-battle, the host's KICK mid-battle.
- **v98** (2026-12-16): a story video ends early only when everyone watching skips: in co-op ESC is a vote, a line under the video says who is ready and who it waits for; a dropped player or one whose game holds the video back doesn't hold the others up. Played.
- **v96** (2026-12-16): everyone takes part in conversations: a guest's click on an answer is their pick, a square in their colour beside it on every screen; one pick a player, gone when the question changes. Played.
- **v94, v95** (2026-12-16): UCU's refusals on the host's screen ('MECH IN USE, TIME CAN'T PASS, TRAVEL UNAVAILABLE) read as words instead of UCU's network form; `docs/coop-scenarios.md` started, the matrix of every way in, out and across.
- **v91, v92** (2026-12-16): portrait labels name the whole action (MOVE, SPRINT, ATTACK, PRECISION STRIKE, VIGILANCE) and never grow wider than the portrait; a pulsing aim marker in the player's colour on what they aim at, or on their own Mech for a self action, drawn through the battle's own camera; no reticle, label, dot or marker for a Mech that is done or another player's; move dots only from the focused game.
- **v88** (2026-12-16): a friend who joined by DIRECT ADDRESS or the Local Network list rejoins by themselves after a drop, as a Steam friend does.
- **v86** (2026-12-16): the mod's chat lines are signed "Co-op"; a mid-battle drop and rejoin played through.
- **v84** (2026-12-16): PARTY shows where each player is on the ship: the room, the Mech in their Mech Lab or the MechWarrior on their Barracks page.
- **v83** (2026-12-16): a kicked guest's game no longer starts hosting its copy of the host's campaign; who connected or left is a line in UCU's chat on the ship too, not a popup.
- **v81** (2026-12-16): MechWarriors are checked out in the Barracks: opening one's page takes them, leaving or picking another gives them back; anyone else's training, dismiss and customise are refused; the roster shows "P2 EDITING".
- **v80** (2026-12-16): the Mech Bay shows which Mech another player has open in the Mech Lab (the repair overlay in their colour, "P2 EDITING"); a stored part in someone's build can't be scrapped; a guest's Mech Lab no longer gets covered by the ship's panels or stuck on screen.
- **v78** (2026-12-16): `coop-network-log.txt` in the game folder turns UCU's connection log on; a player who types their own Steam id into DIRECT ADDRESS is told Steam can't connect an account to itself.
- **v76** (2026-12-15): others' planned spots show as one pulsing movement dot in the player's colour; OPTIONS > YOUR COLOUR picks one of twenty colours; an address that doesn't answer says why.
- **v75** (2026-12-15): portrait labels in the pilot name's font, the player's colour with a black outline; a mid-battle joiner no longer waits: the lance braces so the turn passes and UCU lets them in.
- **v74** (2026-12-15): the co-op button on every screen (third of retreat and menu in battle, left of FUNDS on the ship, left of the profile at the main menu); Local Network joins remember their host; joiners named on a top line; bug-hunt fixes.
- **v73** (2026-12-15): every player, not just the host, is told while a mid-battle join waits.
- **v72** (2026-12-15): in battle the others see what each player is preparing over their Mech's portrait, in their colour; each player's movement circles take their colour.
- **v71** (2026-12-15): the battle log, its chat and the three hover-only icons are gone; one always-visible button, a copy of the game's own corner button, opens SEAMLESS COOP with PARTY, OPTIONS and CHEATS.
- **v67, v69, v70, v77, v79, v82, v85, v87, v89, v90, v93, v97, v99, v101, v105, v107, v112** (2026-12-13 to 2026-12-16): the MIT license (v67), the user stories, `NOTES.md` and tickets brought up to date; no code changes.
- **v68** (2026-12-13): the README, the web page and the NexusMods page brought up to date, with the MIT license (added in v67) and what to do about "WRONG GAME VERSION OR CONTENT". Same code as v66.
- **v66** (2026-12-13): built for UCU 2.4.8-5B. UCU changed only `BattleTech.exe` (Steam connects before the graphics, so the overlay works); every game DLL is byte-equal to 2.4.7-5B's, so no patch had to change. A friend dropping in mid-mission was played again on 2.4.8-5B.

### 2.4.7-5B (v50-v65)

- **v65** (2026-12-13): friends follow the host to the ship when the host loads a ship save in the middle of a battle (they stayed on the battle screen before), and one co-op piece failing no longer switches all the others off.
- **v58-v64** (2026-12-12 to 2026-12-13): a save made at a mission's start hosts and can be joined; the host sees on screen who is joining the battle; SKIP MANUAL (on for now: no MANUAL popups at the main menu, the in-battle help is a chat line); seat colours P1 sky blue, P2 orange, P3 purple, P4 green, each Mech's player named above its portrait; in battle the corner icons sit below the game's retreat and menu buttons; the Local Network list shows each host once.
- **v50-v57** (2026-12-12): builds numbered by commit, the zip with its `version.txt`; the chat icon in the corner, the LOG's frame invisible until pointed at; the MANUAL with BACK, NEXT and CLOSE.
- **Build 3** (2026-12-12)
  - One look, out of the way: the chat icon, the players icon and the cog sit side by side in the upper-right corner, hidden until the mouse is in their 64x20 px area; the chat icon turns the LOG on and off, each opens its window in the middle of the screen (PLAYERS and SEAMLESS COOP share one), its icon again closes it. Nothing is added to the main menu.
  - The LOG: off until the chat icon turns it on, never opens by itself, no icon or title bar, see-through; pointed at, a 50% background, a grip (move), an X (off) and edges (size). Every kind of line shows.
  - PLAYERS: a monospace font; dragging a slot shows a line where it lands; STEAM INVITE and YOUR ADDRESS on every screen.
  - SEAMLESS COOP: OPEN MANUAL, TEXT SIZE, SKIP INTROS; the host's CHEATS, three a row, one click each: REPAIR ALL; KILL ON HIT (a switch: every enemy a players' Mech hits loses its head and pilot), WIN MISSION, RESTOCK ALL AMMO. Each battle cheat runs on every player's game.
  - The MANUAL rewritten; every page titled "Seamless Coop v2.4.7-5B".
  - Fixed: a friend loading the host's battle no longer opens a second co-op session of their own (their Mechs came back to them after a rejoin only after this); clicks on the settings no longer reach the game's buttons under them; popups from the settings no longer open hidden behind them.
  - Removed: the Settings-menu tab, the main-menu buttons, the log's kind and opacity switches, and code for features never finished (check-outs, seat gear, ship Skirmish, the COOP window).
- **Build 2** (2026-12-12, `f7097a9`): played with two and four players: everyone watches conversations and ship events, a PARTY tab on the lance screen, log lines for Impersonate and gear.
- **Build 1** (2026-12-11, `3a0cd66`): UCU 2.4.7-5B.

### 2.4.6-5B (16 builds, 2026-12-11)

- CampaignCoop, CareerCoop and SkirmishCoop merged into SeamlessCoop; the co-op code moved here from Shared.
- Saves stay the game's own; players are P1-P4 with their own colours; zip and game folder named by the repo and the UCU release.
- KICK in PLAYERS; hosting asks for a callsign; text shrinks to fit instead of scrolling.
- Since removed: check-outs and seat gear, F1-F4 player switching, Skirmish from the ship, BAN.

### 2.4.5-5B (17 builds, 2026-12-10)

- CampaignCoop on its own, then with Shared: Steam invites without the overlay, a friend's dropped game rejoining by itself, the game's look for everything the mod draws, the BATTLETECH UCU NEWS pages (since replaced by the MANUAL), the README and the NexusMods page.

### Before 2.4.5-5B (2 builds, 2026-12-10)

- CampaignCoop: Campaign co-op on MechCommander Shared, then renamed Mods.BattletechUCU.CampaignCoop.

This is a fan-made mod, not affiliated with Harebrained Schemes, Paradox Interactive or the UCU team.

## NexusMods

The NexusMods page is in [`nexus/`](nexus/): `summary.txt` (the short summary) and `description.bbcode` (the page). Requirement: BATTLETECH UCU 2.4.10-5B or 3.0.5-1B with Mod support.

## License

[MIT](LICENSE), © 2026 MindAttic LLC: use it, change it, share it, build on it, as long as the copyright and license notice stay with it. BATTLETECH and its content belong to their owners; this license covers only this mod's own code and text.
