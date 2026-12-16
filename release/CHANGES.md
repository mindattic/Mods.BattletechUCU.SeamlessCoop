# Changes

## v2.4.10-5B (for UCU 2.4.10-5B)
- **What UCU changed that matters:** 2.4.9-5B took in co-op fixes contributed from this mod. A guest now loads the host's other campaign (or a switch between Campaign and Career) fresh by itself (`CampaignSessionClient.StartOtherCampaignReload`); when the host leaves a battle by loading a ship save, UCU sends the friends home once the ship is up (`NotifyCombatEnded` -> `ArmUnresolvedReturn`/`PumpUnresolvedReturn`); the host's LOAD from the options menu keeps the party; the host's own co-op battle saves are armed before loading (`ArmCoopSaveAdaptersForSave`). Also a melee soft-lock fix and Mech Painter changes. 2.4.10-5B only shows the painter's camera buttons. `SteamLobby` (invites) has the same fields and methods; every other patch target is checked against the new DLL by `PatchTargetTests`.
- **What changed here:**
  - `FollowHostToOtherCampaignPatch` and `GuestsFollowHostOutOfBattlePatch` are removed (with `CoopRules.IsOtherCampaign`, `CoopRules.GuestsHomeAfterUnresolvedBattle` and the `FollowHostAcrossSaves` setting): UCU does both now, and the mod's versions would have pre-empted UCU's other-campaign reload and sent friends a second return to the ship. `PatchTargetTests.UcuFollowsTheHostToAnotherCampaignAndOutOfABattleLeftByLoad` fails if UCU drops them.
  - `EarlyCoopLoadersPatch` stays: UCU arms the save adapters early only for a battle save that already has its `.coop.json` record; any other battle save gets one from the mod during the load.
  - `JoinedHostPatch` names `GameBrowser.JoinGame`'s argument type, so the patch-target test can check it (it was reported as "target type not in UCU"); the name-lookup test no longer mistakes the mod's own `PlayerIntents.DrawDots` for a UCU method.
  - Tests left stale by the v69-v77 changes (the LOG is gone, PLAYERS is PARTY, UCU's chat is the chat) now check the current MANUAL and help text.
  - `TARGET_VERSION.txt` and mod.json are 2.4.10-5B; NOTES.md has a "UCU 2.4.9-5B and 2.4.10-5B" section.
- **Still needs a live test:** with two players, (1) the host loads a ship save in the middle of a battle and the friend comes back to the ship once (UCU's return, not two); (2) the host loads another campaign, and a Career save, from the main menu and from the ship, and the friend loads it fresh; (3) the host loads a plain (non co-op) battle save and a friend drops in; (4) a friend joins from a Steam invite at the main menu and is brought in when the host loads a save. The test suite (`test.ps1`) was not run in the port session (see the pull request).

## SeamlessCoop (2026-12-11)
- **One mod again:** CampaignCoop, CareerCoop and SkirmishCoop are merged into **SeamlessCoop**. Campaign, Career and Skirmish co-op are all on to start; switch each in **COOP → OPTIONS → MODES** (kept for next time) or with `CampaignCoop`, `CareerCoop`, `SkirmishCoop` in mod.json.
- Installing it removes the CampaignCoop, CareerCoop and SkirmishCoop folders and keeps their saved choices (ModTek's on/off state).
- **Drop in, drop out everywhere:** every contract is hosted before it starts, also one started straight from CONTINUE, so friends can join any battle.
- **Skirmish from the ship:** COOP → PLAYERS → SKIRMISH plays a skirmish with the party inside your campaign: friends join and rejoin as in a contract, everyone comes back to the ship, and the campaign is unchanged.
- **PARTY panel** on everywhere: P1-P4 in their colours, each player's Steam ID and the Mechs they command.
- Switching players with Impersonate Player is reported in BattleLog.
- The history below is CampaignCoop's (CareerCoop's matched it).

## v2.4.6-5B (for UCU 2.4.6-5B, 2026-12-11)
- Built for UCU 2.4.6-5B (a launcher and graphics release). Its game code was compared with 2.4.5-5B: nothing the mods use changed, so no code changed.
- Includes the fix from the bug hunt: a friend can join a battle you launched even with `BattleSavesAreCoop` off.

## v2.4.5-5B (co-op fixes, 2026-12-10)
- **Conversations:** a friend's conversation no longer stops at the first answer the host picks. UCU plays the host's choice on the friend's screen by clicking it for them, and the mod was swallowing that click.
- **Saving always works in co-op:** on the ship and in battle, for the host and every friend, also while joining or after a dropped connection (UCU refused every save on a game that wasn't exactly the campaign host). The game's own rules for when to save still apply.
- **Esc → LOAD keeps the party:** UCU ended the session before loading, so everyone was dropped. The load screen now opens straight away and the party follows the save.
- **Join a battle any time:** a friend invited after a mission started is let in (up to four players), not only when the mission was launched alone.
- **Dropped friends rejoin by themselves** (`AutoRejoin`): when the connection drops, their game rejoins the same Steam host from the main menu, trying for up to 5 minutes.
- **No port forwarding or VPN:** Steam invites connect through Steam's relay; COOP → PLAYERS → INVITE shows the connection.
- **Spectators never get a Mech:** the popup menu's ASSIGN MECHS changes the seat plan instead of handing a Mech to the next connected player.
- **PARTY panel:** the players list works like BattleLog's window (shared code): transparent until pointed at, white outline and header on hover, drag to move (snaps to edges and corners), corner button, collapse to a PARTY tab; its own place on the main menu, the ship and in battle.
- Cleanup: dead two-player code removed; the test project builds again; no build warnings.

## Renamed (2026-12-10)
- The MechCommander part is gone from every name: the mod is now `Mods.BattletechUCU.CampaignCoop` (repo, folder, DLL, log, namespace) and the download `CampaignCoop.<UCU release>.zip`. Installing it removes the Mods.BattletechUCU.MechCommander.CampaignCoop folder.

## v2.4.4-5B (for UCU 2.4.4-5B)
- **First release of CampaignCoop.** SeamlessCoop is split in two: CampaignCoop switches on Campaign co-op, CareerCoop Career co-op. The co-op itself is unchanged and lives in MechCommander Shared, compiled into each. Install one or both; with both, one co-op core runs for both modes (never patched twice).
- With only CampaignCoop installed, Career keeps UCU's own MULTIPLAYER button, no automatic hosting and no players list; Campaign has everything SeamlessCoop had.
- Installing CampaignCoop removes SeamlessCoop (`Mods.BattletechUCU.MechCommander.SeamlessCoop` and its older folders) from the game's Mods folder. Saved choices (players-list position, Skip Intros) carry over.
- The COOP message now names the mods installed: "CampaignCoop v2.4.4-5B uses Steam Invite ...".
- Kept up to date by MechCommander's nightly UCU watch: a new UCU release is built, tested, pushed and installed automatically when no code has to change.
- SeamlessCoop's history, up to its last release, is in [its repo](https://github.com/mindattic/Mods.BattletechUCU.MechCommander.SeamlessCoop/blob/main/release/CHANGES.md).
