---
codex: 1
project: Mods.BattletechUCU.SeamlessCoop
code: MOD7
layer: stories
status: living
updated: 2026-12-11
---
<!-- GENERATED from MindAttic.Tickets/data/Tickets.db by `tickets db render`. Do not edit: this file is rewritten from the database; change stories and tickets with the tickets CLI. -->

# Mods.BattletechUCU.SeamlessCoop — User Stories
> ✅ done (shipped & tested) · 🟡 partial · ⬜ planned. Every ✅ cites the test.

## Priority backlog
_Nothing recorded yet._

## Tickets
> Permanent log of every change and fix — this repo's ticket system. Rows are append-only: never
> delete or reword one; only move its Status (open → closed / wont-do) and fill in Ref. Status is
> a word, not a glyph, so tickets don't count toward the story index. Keep this section last.

| ID | Date | Type | Status | Summary | Ref |
|---|---|---|---|---|---|
| MOD7-T1 | 2026-12-11 | docs | closed | Start the permanent ticket log in the ticket database | — |
| MOD7-T2 | 2026-12-11 | feature | open | Owner, 2026-12-11: load a save, Impersonate Player on, give Mechs to P1-P4, play switching players with F1-F4; check every player watches the host's conversations, cutscenes and videos; on the Leopard/Argo everything a player changes (Mech, MechWarrior, their equipment) is checked out to them so nobody overwrites anyone. Note whatever doesn't work and fix it in SeamlessCoop. | — |
| MOD7-T3 | 2026-12-11 | chore | open | Where a non-epic ticket filed without a parent is seated and flagged, so none enters the plan unseated; move its children to where they really belong | — |
| MOD7-T4 | 2026-12-11 | chore | open | Where a non-epic ticket filed without a parent is seated and flagged, so none enters the plan unseated; move its children to where they really belong | — |
| MOD7-T5 | 2026-12-12 | feature | open | Owner, 2026-12-12: test real co-op with no second PC, VM or port forwarding: a second BATTLETECH-UCU copy (linked data, own Mods so ModTek's single-instance lock allows it) runs as a second player with its own profile id, joins the host by Direct Address 127.0.0.1 through UCU's real session, and is seated in the party like a Steam friend. | — |
| MOD7-T6 | 2026-12-12 | feature | open | Merge BattleLog into SeamlessCoop: same FloatingPanel as PARTY, both collapse to small squares docked side by side in a corner ([L][P]); Enter opens a chat line to message other players; COOP > OPTIONS chooses which kinds of lines the log shows (all on by default); then archive the BattleLog repo and remove its wip tag | — |
| MOD7-T7 | 2026-12-12 | feature | open | Owner 2026-12-12: the PARTY (players) panel doesn't show empty seats: only seats someone sits in (P3/P4 'open seat' rows go) | — |
| MOD7-T8 | 2026-12-12 | feature | open | Owner 2026-12-12: in the PARTY tab, drag a Mech onto a seat to reassign it; every Mech begins with P1 (the host) | — |
| MOD7-T9 | 2026-12-12 | feature | open | Owner 2026-12-12: BATTLETECH UCU NEWS shows one consistent set of SeamlessCoop pages (Campaign, Career and battle log are one mod now) that teaches the player from page 1 how to use the mod and what its rules are | — |
| MOD7-T10 | 2026-12-12 | fix | open | Owner 2026-12-12: going back to the main menu adds another COOP button under CAMPAIGN (NEW LOAD CONTINUE COOP COOP) | — |
| MOD7-T11 | 2026-12-12 | chore | open | Owner 2026-12-12: get rid of SOLO TESTING and IMPERSONATE PLAYER: two copies of the game connect directly now (tools\second-player.ps1) | — |
| MOD7-T12 | 2026-12-12 | fix | open | Owner 2026-12-12 (played): the host's lance screen said 'UNREADY waiting for player 2'; the guest's READY is easy to miss. Guests count as ready (UCU's own ready list), so Deploy never waits on a click (owner: no one waits around) | — |
| MOD7-T13 | 2026-12-12 | feature | open | Owner 2026-12-12: assume on a 2-player game P1 gets Mechs 1-2 and P2 gets 3-4; with four players every Mech goes to one player | — |
| MOD7-T14 | 2026-12-12 | fix | open | Owner 2026-12-12 (played): both players opened the same Mech in the Mech Lab at once. Opening a Mech checks it out; while someone else has it, the buttons that open it are disabled (check-out/check-in) | — |
| MOD7-T15 | 2026-12-12 | fix | open | Owner 2026-12-12 (played): the Mech Lab's storage must not show weapons and equipment another player has put on a Mech they are still building (not yet confirmed) | — |
| MOD7-T16 | 2026-12-12 | feature | open | Owner 2026-12-12 (played): 'it all worked so weird': examine the UI limits of UCU's co-op, let both players play around freely and make anything go for anyone: no 'Host has a popup open' style refusals | — |
| MOD7-T17 | 2026-12-12 | chore | open | Owner 2026-12-12 (plan approved): UCU's multiplayer is the engine; ownership = UCU slot owners (default deal by player count once, then UCU's OWNER popup) + CoopUnitMap in battle (host reassigns in SKULL MENU > CONTACTS); UCU's own ship rules; COOP window, seat gear, claims, check-outs, last-change-wins and the solo-test stack removed; COMMS renamed SKULL MENU | — |
| MOD7-T18 | 2026-12-12 | feature | open | Restore the COOP screen on the slot-plan model | — |
| MOD7-T19 | 2026-12-12 | chore | open | Take Skirmish out of SeamlessCoop entirely; Campaign and Career only | — |
| MOD7-T20 | 2026-12-12 | feature | open | Battle log as its own window: lower left, resizable, hideable; SKULL MENU > SETTINGS shows it again | — |
| MOD7-T21 | 2026-12-12 | feature | open | MANUAL back on the main menu as a multi-page popup | — |
| MOD7-T22 | 2026-12-12 | feature | open | SEAMLESS COOP tab in the game's Settings menu, under DIFFICULTY, holding the mod's settings | — |
| MOD7-T23 | 2026-12-12 | feature | open | SKULL MENU is only the party menu: icon parks in any corner, opens at top center | — |
| MOD7-T24 | 2026-12-12 | fix | open | Leaving DIRECT ADDRESS (UCU's browser) redraws the proper main menu | — |
| MOD7-T25 | 2026-12-12 | feature | open | Main-menu waiting room: party in PLAYERS via STEAM INVITE / DIRECT ADDRESS | — |
| MOD7-T26 | 2026-12-12 | feature | open | SeamlessCoop chat supersedes the game's chat | — |
| MOD7-T27 | 2026-12-12 | feature | open | SEAMLESS COOP: one stand-alone main-menu menu for everything (no tab in Settings) | — |
| MOD7-T28 | 2026-12-12 | feature | open | Chat and PLAYERS only on the ship and in missions | — |
| MOD7-T29 | 2026-12-12 | chore | open | Remove dead code left by today's changes of direction | — |
| MOD7-T30 | 2026-12-12 | feature | open | CHEATS: NEXT ATTACK FATAL | — |
| MOD7-T31 | 2026-12-12 | feature | open | PARTY opens as a centred popup like SEAMLESS COOP | — |
| MOD7-T32 | 2026-12-12 | feature | open | PLAYERS drag: a line shows where the slot drops | — |
| MOD7-T33 | 2026-12-12 | feature | open | Icons side by side upper right; log see-through, handles on hover; log settings only the toggle | — |
| MOD7-T34 | 2026-12-12 | fix | open | PLAYERS: YOUR ADDRESS shows on one screen, not another | — |
| MOD7-T35 | 2026-12-12 | fix | open | CHEATS: 3 buttons a row with gaps; one click runs | — |
| MOD7-T36 | 2026-12-12 | feature | open | CHEATS: RESTOCK ALL AMMO | — |
| MOD7-T37 | 2026-12-12 | docs | open | Rewrite the opening MANUAL popups; title 'Seamless Coop v<UCU release>' | — |
| MOD7-T38 | 2026-12-12 | feature | open | CHEATS: KILL ON HIT toggle replaces NEXT ATTACK FATAL | — |
| MOD7-T39 | 2026-12-12 | docs | open | README version history and a GitHub Page | — |
| MOD7-T40 | 2026-12-12 | feature | open | Invite from the main menu: the party forms there and survives the host's save load | — |
| MOD7-T41 | 2026-12-12 | docs | open | Document the code and README for easy extension | — |
| MOD7-T42 | 2026-12-12 | docs | open | InternetDadCo.md: a prompt for porting the mod's features into UCU itself | — |
| MOD7-T43 | 2026-12-12 | fix | closed | Bug hunt: SeamlessCoop whole source | bughunt 2026-12-12: build |
| MOD7-T44 | 2026-12-12 | feature | closed | Chat icon back: three hidden icons (chat, players, cog) in a 60x20 upper-right block; chat toggles the log, LOG WINDOW leaves SEAMLESS COOP | IconTests.TheChatIconIsTheOwners |
| MOD7-T45 | 2026-12-12 | fix | closed | Bug hunt 2: the older patches SeamlessCoop's first hunt only grepped | bughunt 2026-12-13: build |
| MOD7-T46 | 2026-12-12 | chore | closed | /deploy for SeamlessCoop: build the dist zip, then unzip that zip into the game's Mods folder | tools/deploy.ps1 |
| MOD7-T47 | 2026-12-12 | feature | closed | Package as SeamlessCoop\ in Mods.BattletechUCU.SeamlessCoop.v{N}.v{UCU release}.zip, N = the commit number (v50 next, +1 every commit) | PackageTests.ReleaseZipMatchesThisBuild |
| MOD7-T48 | 2026-12-12 | feature | closed | Zip Mods.BattletechUCU.SeamlessCoop.v<build>.zip (no UCU release in the name); version.txt holds v<build> and the UCU release; the folder stays Mods.BattletechUCU.SeamlessCoop | PackageTests.ReleaseZipMatchesThisBuild |
| MOD7-T49 | 2026-12-12 | chore | closed | Deploy everything current: SeamlessCoop v51 and AutoPlay v7 into the game, and both test copies (P2, P3) refreshed | tools/deploy.ps1 |
| MOD7-T50 | 2026-12-12 | chore | open | Play v52 co-op with the owner: Claude plays Player 2 in the P2 copy through the AutoPlay bridge while the owner hosts Campaign | — |
| MOD7-T51 | 2026-12-12 | fix | closed | PatchTargetTests.EveryPatchTargetExistsOnce: DirectAddressWaitPatch's target read as not in UCU, because its TargetMethod names GameBrowser through another patch's field; name it by string so the check sees it (found by /tests) | C:/Program Files/Git/test |
| MOD7-T52 | 2026-12-12 | fix | closed | PackageTests.TheDllNeedsOnlyWhatUcuHas: com.rlabrecque.steamworks.net (UCU's own Steamworks DLL in Managed) missing from the allowed list (found by /tests) | C:/Program Files/Git/test |
| MOD7-T53 | 2026-12-12 | fix | closed | HelpTextTests/SpectatorTests: assert texts reworded by MOD7-T30..T44 (PLAYERS drag, 'watch'), and the help still said the LOG is turned on in SEAMLESS COOP (now the chat icon) (found by /tests) | C:/Program Files/Git/test |
| MOD7-T54 | 2026-12-12 | fix | closed | Chat icon at the far right of the corner block; the LOG's frame fully transparent while not pointed at; the LOG's text no longer shifts vertically when the mouse comes over it | LogWindow/CornerIcons |
| MOD7-T55 | 2026-12-12 | feature | closed | MANUAL popups: page 1 only NEXT (right); middle pages BACK (left) and NEXT (right); the last page BACK and CLOSE (right); no CLOSE in the middle | CoopHelpPatch.CoopManual |
| MOD7-T56 | 2026-12-12 | fix | closed | MULTIPLAYER > Local Network lists the same host once per network adapter (5 identical rows on a PC with VPN/Hyper-V adapters): show each host once | LanListTests; played 2026-12-12: one row |
| MOD7-T57 | 2026-12-12 | fix | closed | A joiner waiting on a turn boundary is only reported in the LOG (off by default): tell the host on screen too (PLAYERS row says what to do; a notice outside the LOG) | played 2026-12-12: floatie over the host's Mech |
| MOD7-T58 | 2026-12-12 | feature | open | Seamless drop-in: a player joining mid-battle comes in at once and takes their Mechs from the host, without waiting for a Mech turn to end (UCU's rejoin waits on a turn boundary) | — |
| MOD7-T59 | 2026-12-12 | fix | closed | Corner icons: move the row below the game's top-right buttons, right-aligned with them, so reaching them doesn't edge-scroll the battle camera | played 2026-12-12 |
| MOD7-T60 | 2026-12-12 | feature | closed | Battle portraits: each lance slot shows its controlling player's name beneath it in their colour; colours by seat P1 sky blue, P2 orange (the LOG's), P3 purple, P4 green | FourPlayerTests; played 2026-12-12 |
| MOD7-T61 | 2026-12-12 | chore | open | Overnight self-test: Claude runs Player 1 and Player 2 (both through the AutoPlay bridge), restarts them as needed, and tests every mid-mission drop-in variation until they work | — |
| MOD7-T62 | 2026-12-12 | feature | closed | SKIP MANUAL switch under SKIP INTROS in SEAMLESS COOP, on for now: the MANUAL popups don't show at the main menu | played 2026-12-12: MANUAL stays shut |
| MOD7-T63 | 2026-12-13 | fix | closed | One failing piece of the per-frame co-op tick no longer stops all of it (hosting, handovers, the held mission-start launch) for the session | 692b4fe v65; played on 2.4.7-5B: friend follows LOAD to ship |
| MOD7-T64 | 2026-12-13 | fix | closed | The test suite finds no tests: dotnet test (.NET SDK 11.0.100-rc.3) on tests\ builds the DLL but reports 'No test is available' (NUnit3TestAdapter 4.6.0, Test.Sdk 17.11.1, net8.0) (found by /tests) | — |
| MOD7-T65 | 2026-12-13 | chore | closed | Add the MIT license (MindAttic LLC, 2026), as in the other MindAttic repos | — |
| MOD7-T66 | 2026-12-13 | docs | closed | README, GitHub Pages, NexusMods texts, mod.json Description and the GitHub repo page brought up to v67 / UCU 2.4.8-5B, with the MIT license and the matching-content (def hash) advice | — |
| MOD7-T67 | 2026-12-15 | chore | closed | Remove every trace of the battle log, its LOG window, its chat and the chat icon: UCU has its own chat, and Seamless Coop does not need a log | 21e8760 |
| MOD7-T68 | 2026-12-15 | fix | closed | PLAYERS and the cog sit to the left of the game's own upper-right button, same size and transparency as it, always visible (no more hidden corner icons) | 21e8760 |
| MOD7-T69 | 2026-12-15 | chore | closed | Once the battle log is gone and the corner is one button: hunt bugs and missed edge cases across the co-op code | — |
| MOD7-T70 | 2026-12-15 | fix | closed | A friend joining mid-battle has to wait for the other players to finish their turn before they get in: find why and fix it | 93d8e43 |
| MOD7-T71 | 2026-12-15 | feature | closed | In battle each player's chosen action (Preparing to Move, Preparing to Fire, Preparing to Jump, Bracing...) shows as a tiny label above their Mech's pilot portrait instead of their name, and each player's selection ring takes their seat colour | 963f94d |
| MOD7-T72 | 2026-12-15 | fix | closed | Play-test with Auto.GamePlay every way two players join (host Steam invite, guest Direct Address to host IP) and make the join flow and SEAMLESS COOP UI match the game; the corner button sits as a third, equally spaced button beside the game's two upper-right buttons, same size and look (owner 2026-12-15) | — |
| MOD7-T73 | 2026-12-15 | feature | closed | Intent label over a portrait reads 'Prep: Move', 'Prep: Attack', 'Prep: Precision Strike'... in the game's portrait-name font, the planner's colour with a black outline; the pilot name below stays the game's | — |
| MOD7-T74 | 2026-12-15 | fix | open | A friend's Direct Address join by the host's Steam id (YOUR ADDRESS) didn't connect for the owner; UCU routes Steam id joins over Steam's relay (SteamNetworkingSockets ConnectP2P / CreateListenSocketP2P), so port forwarding shouldn't matter: find why from the [R4] log lines and make it reliable | — |
| MOD7-T75 | 2026-12-15 | feature | closed | While a friend waits to join mid-battle, the players' Mechs that haven't acted brace, so the turn passes to the enemy and UCU lets the joiner in at once | — |
| MOD7-T76 | 2026-12-15 | chore | closed | Check that nothing done to make the owner's setup work (Radmin VPN, the test rig, the Steam-id workaround) changes how a player with forwarded ports, a plain IP, Steam invites or the Local Network list joins | d362d54 |
| MOD7-T77 | 2026-12-15 | feature | closed | A friend who joined by DIRECT ADDRESS or the Local Network list gets no auto-rejoin after a drop (AutoRejoin follows only Steam hosts): remember the address UCU connected to and rejoin it the same way | eff4d1c |
| MOD7-T78 | 2026-12-15 | feature | closed | While another player picks a spot in Move, Sprint, Jump or Reverse, every other player sees that spot outlined in the planner's colour, so plans can be shared | d362d54 |
| MOD7-T79 | 2026-12-15 | feature | wont-do | OPTIONS gets a choice of how others' planned move spots show: the game's rings (default) or a hex outline, in the planner's colour | — |
| MOD7-T80 | 2026-12-15 | feature | closed | OPTIONS lets each player pick their colour from about 20 (no colour wheel yet); everyone sees it on portraits, labels, circles and move marks | d362d54 |
| MOD7-T81 | 2026-12-16 | feature | closed | Ship screens check a Mech, MechWarrior or part out to the player editing it: everyone sees it locked and by whom (like a Mech under repair), nobody else can change it, and closing with no change checks it back in; two players can't take the same part (one Medium Laser off the shelf) or buy the same stock | cc50aca |
| MOD7-T82 | 2026-12-16 | feature | closed | Every player sees what the others are doing, on the ship (which room or screen, which Mech or pilot) and in battle, beyond intents and move dots | 76241d1 |
| MOD7-T83 | 2026-12-16 | chore | closed | Play test on this PC: connect, drop, rejoin, kick, join again and play, on the ship and mid-battle; fix what breaks | b2489aa |
| MOD7-T84 | 2026-12-16 | chore | closed | A file coop-network-log.txt in the game folder turns UCU's Network.Core log (its [R4] connection steps) up from errors only, so a join that fails can be read from battletech_log.txt (for MOD7-T74) | 653e185 |
| MOD7-T85 | 2026-12-16 | feature | closed | Owner 2026-12-16: like the move dot, a pulsing aim marker in the player's colour on the enemy another player targets in Attack or Precision Strike; labels drop PREP: and say the action whole (MOVE, SPRINT, ATTACK, PRECISION STRIKE, VIGILANCE...), font scaled down so a label is never wider than the pilot portrait; labels never overlap each other | c01a164 |
| MOD7-T86 | 2026-12-16 | feature | open | Owner 2026-12-16: 'whats most important is that you can test all the ways to connect or disconnect or load to a different scene or operate together on the ship and make sure everything possible is accounted for to make sure that no one is stepping on eachothers toes'. Build a scenario matrix (join at menu/ship/lance/battle, drop and rejoin in each, kick, host loads another save / goes to menu / starts contract with guest mid-screen, two players on the same Mech, MechWarrior, store item, scrap) and play each with two copies; fix every gap found. | — |
| MOD7-T87 | 2026-12-16 | feature | closed | Owner 2026-12-16: 'I would like conversations to be led by the host but put a color square next to the speaking option that the player 2 or 3 or 4 chooses so that everyone participates in conversations'. In a conversation or ship event, a guest's click on an answer doesn't answer it (the host still picks) but marks it: every player sees a square in that player's colour beside the answer they chose; one pick per player, a new click moves it. | 7d801f9 |
| MOD7-T88 | 2026-12-16 | feature | closed | Owner 2026-12-16: 'what about skipping FMV, it should be a unanimous choice'. A story video (FMV) the party watches together ends early only once every connected player has pressed skip; until then a press marks that player as ready to skip (shown to all, in their colour) and the video plays on for everyone. | a7fc886 |
| MOD7-T89 | 2026-12-16 | fix | open | Played 2026-12-16 (MOD7-T86): the host talks to Yang (CrewChatMirrorPatch sends it as a group conversation); Player 2, on the LEOPARD view, replays it in front of a plain white screen instead of the ship (in the run where Player 2 started on the ship hub after ARRIVED, Yang stood in the Mech Bay behind it). The scene comes back when the conversation ends. Find which camera or room the guest's replay asks for, and show the crew member's room (or keep the guest's view). | — |
| MOD7-T90 | 2026-12-16 | fix | open | Played 2026-12-16 (MOD7-T88): the video skip line ('SKIP (ESC): P2 READY · WAITING FOR P1') and the battle's joining banner are IMGUI labels in CoopLook.Label, and the log says 'COOP look: no game font found (LegacyRuntime); using Unity's default': the game's text fonts are all TextMeshPro (UnitedSansReg, Proxima Nova), with no legacy Font for IMGUI. Owner rule: one look for everything the mod draws, the game's font. Draw these lines as TextMeshPro labels in the game's font (as the portrait labels and lock badges do), or find the font's source to make an IMGUI Font. | — |
| MOD7-T91 | 2026-12-16 | feature | closed | Owner 2026-12-16 ('yes, keep figuring out what makes and breaks multiplayer so it can become as seamless as possible', to: should a player whose host ended the session rejoin by themselves when the host hosts again, as after a crash; a kicked player stays out). Played: the host's MAIN MENU > End Session gave the guest CAMPAIGN CLOSED and they stayed at the main menu when the host loaded a save. Make CAMPAIGN CLOSED rejoin like a drop (AutoRejoinPatch / GuestWait); a kick or ban still stays out. | 88f9d60 |
| MOD7-T92 | 2026-12-16 | fix | closed | Played 2026-12-16 (MOD7-T86): Player 2 dropped on the lance screen and rejoined; their game replayed the Benefactor conversation (Ana Maria Centrella) the host had finished 2 minutes earlier, drawn tangled with MISSION SETUP. UCU's CampaignStoryMirror.SendCurrent sends a joiner current ?? lastTape, and current is never cleared, so the last conversation goes to every later joiner with its end marker and the guest replays it all. Host: don't send a joiner a conversation that has ended (one still running is sent as UCU does; the video part is UCU's). | d06b109 |
| MOD7-T93 | 2026-12-16 | fix | open | Played 2026-12-16 (MOD7-T86): Player 2 had Behemoth's Barracks page open when the host deployed; the page closed for the battle and Player 2's pilot-in went to the host, which refused it ('The host is not on the ship'), so the host's table kept Behemoth checked out to Player 2 through the battle and back on the ship: nobody else could train, dismiss or customise him until Player 2 opened and left his page or dropped. Nobody can be on a Barracks page in battle: the host frees every MechWarrior when a battle starts. | — |
| MOD7-T94 | 2026-12-16 | fix | wont-do | Played 2026-12-16 (MOD7-T86): Player 2 had Behemoth's Barracks page open when the host deployed; the page closed for the battle and Player 2's pilot-in was refused by the host ('The host is not on the ship'), so the host's table kept Behemoth checked out to Player 2 through the battle and back on the ship. Nobody can be on a Barracks page in battle: the host frees every MechWarrior when a battle starts. | duplicate of MOD7-T93 (the first filing hung and was retried) |
