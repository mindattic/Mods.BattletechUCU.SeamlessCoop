# Co-op scenarios: every way in, out, across and on top of each other

Owner, 2026-12-16 (MOD7-T86): "test all the ways to connect or disconnect or load to a different scene or operate
together on the ship and make sure everything possible is accounted for to make sure that no one is stepping on
each other's toes".

Each row is played with two copies of the game on one PC (Auto.GamePlay's BattleTech profile: `ship-party.sh`,
`midjoin.sh`, `p2join.sh`, `host-restart.sh`, `bt.sh`/`bt2.sh`). **Who guards it** says whether UCU or the mod keeps
the players apart; the mod adds nothing where UCU already does it.

## Connect

| # | Scenario | Who guards it | Result |
|---|---|---|---|
| A1 | Friend waits at the main menu, host loads a save | mod (`InviteFromMainMenu`, `GuestWait`) | played 2026-12-12 (MOD7-T25/T40) |
| A2 | Join on the ship by address | UCU, mod rejoin memory | played 2026-12-16 (MOD7-T77) |
| A3 | Join on the ship from Local Network | UCU | played 2026-12-16 (MOD7-T83) |
| A4 | Join mid-battle (host loads a battle save) | UCU, mod (`HostedBattlePatch`, `BraceForJoiner`) | played 2026-12-15/16 (MOD7-T72/T75/T83) |
| A5 | Join by Steam id | UCU | blocked: needs a second Steam account (MOD7-T74) |

## Disconnect and rejoin

| # | Scenario | Who guards it | Result |
|---|---|---|---|
| B1 | Guest's game killed on the ship, MechWarrior checked out | mod (`PilotLocks` prune) | played 2026-12-16 (MOD7-T83) |
| B2 | Guest's game killed mid-battle, rejoins | UCU, mod (`BattleSeats`) | played 2026-12-16 (MOD7-T83) |
| B3 | Host's game killed, guest rejoins by itself | mod (`AutoRejoinPatch`, `GuestWait.RejoinAddress`) | played 2026-12-16 (MOD7-T77) |
| B4 | Host kicks a guest on the ship | UCU, mod (`AutoHost` never hosts the host's copy) | played 2026-12-16 (MOD7-T83) |
| B5 | Host's game killed mid-battle during the guest's turn | UCU, mod (`AutoRejoinPatch`, `Seats.TickCountPlan`) | played 2026-12-16 (MOD7-T86): the guest got CONNECTION LOST 34 s later ("Your game rejoins the host by itself, trying for up to 5 minutes") and retried every 8 s; it stopped after the 5 minutes (the host's restart took longer that time); joining from the list once the host had loaded the battle save again gave the guest back M3-M4 (Shadow Hawk, Spider) |
| B6 | Host kicks a guest mid-battle (PARTY KICK) | UCU (`CampaignJoinGate.Kick`), mod (`CoopMenu.Kick`, `AutoRejoinPatch` skips a kick) | played 2026-12-16 (MOD7-T86): the guest got REMOVED FROM CAMPAIGN ("The host removed you from this campaign.") at once, the host took M3-M4 at once, the guest went to the main menu and didn't rejoin by themselves; joining again from the list gave them back M3-M4 |
| B7 | Guest's game killed on the lance screen (MISSION SETUP), rejoins | UCU, mod (`Seats`, `FixedLanceSplitPatch`, `JoinerSkipsEndedStoryPatch`) | played 2026-12-16: back in 31 s with M3-M4 still theirs and READY to press; their game replayed the host's last conversation (ended minutes before) over MISSION SETUP, fixed in MOD7-T92 and played again: a rejoin after a finished crew chat replays nothing |

## Change of scene

| # | Scenario | Who guards it | Result |
|---|---|---|---|
| C1 | Host leaves a co-op battle by Esc > LOAD | mod (`FollowHostPatch`) | played 2026-12-13 (MOD7-T63) |
| C2 | Mission won, everyone back on the ship | UCU | played 2026-12-16 (AUTO-T76) |
| C3 | Host loads another ship save from the ship's LOAD GAME, a guest connected | mod (`AutoHost.KeepTeamOnLoad`) | played 2026-12-16 (MOD7-T86): the guest stayed connected and had the loaded campaign (day 30 to 23) 0.7 s after the host's load |
| C4 | Host's MAIN MENU: UCU asks END THE SESSION? and the host ends it | UCU, mod (`AutoRejoinPatch`, MOD7-T91) | played 2026-12-16: the guest gets CAMPAIGN CLOSED ("The host closed the campaign.") and goes to the main menu, then rejoins by itself (owner: as after a crash): the host loaded a save, hosting started and the guest was in 2 s later with the campaign 3 s after that (before MOD7-T91 the guest stayed out) |

## Together on the ship

| # | Scenario | Who guards it | Result |
|---|---|---|---|
| D1 | Two players open the same Mech in the Mech Lab | UCU lock, mod badge (`ShipLocks`) | played 2026-12-16 (MOD7-T81) |
| D2 | Two players open the same MechWarrior | mod (`PilotLocks`) | played 2026-12-16 (MOD7-T81) |
| D3 | Storage parts in a build in progress | UCU claims | played 2026-12-12 (MOD7-T15) |
| D4 | Host repairs a Mech another player has open in the Mech Lab | UCU refuses (`RefuseHostAction`); the mod puts its popup into words (`WireTextPopupPatch`) | played 2026-12-16 (MOD7-T86): refused; the popup read "{0} is editing this 'Mech. {1} waits…␟Player 2␟Repair" until the fix, then "Player 2 is editing this 'Mech. Repair waits until they leave the Mech Lab." |
| D5 | Host passes time while another player is in the Mech Lab | UCU refuses (`RefuseTimeStart`); the mod puts its popup into words | played 2026-12-16 (MOD7-T86): "Time can't pass while the Mech Lab is open: Player 2 is refitting Vindicator." |
| D6 | A player's game dies while they hold a Mech in the Mech Lab | UCU (`ReleaseHolder` on disconnect), mod badge follows | played 2026-12-16 (MOD7-T86): the lock freed 22 s after the kill (the network timeout), the host's "P2 EDITING" went with it |
| D7 | A guest picks and accepts a contract | UCU (`Contracts` grant) | played 2026-12-16 (MOD7-T86): Player 2 negotiated Smugglers and accepted; the host's ship set course for Detroit |
| D8 | Host deploys while a guest has a MechWarrior's Barracks page open | UCU, mod (`PilotLocks`) | played 2026-12-16: the host's lance screen shows that MechWarrior "P2 EDITING", the ready check holds DEPLOY until the guest presses READY, and the launch goes through (both in battle 22 s after CONFIRM); but the guest's check-in as the battle started was refused ("The host is not on the ship") and the lock outlived the battle: MOD7-T93 frees every MechWarrior when a battle starts (built, not yet played) |

## Conversations and videos

| # | Scenario | Who guards it | Result |
|---|---|---|---|
| E1 | The host talks to a crew member; the guest watches | UCU's replay, mod (`CrewChatMirrorPatch`) | played 2026-12-16 (MOD7-T86): the guest's copy waits until their popup or Mech Bay screen is closed (UCU's idle check), then follows every host answer. Sometimes the guest sees a white screen behind it: MOD7-T89 |
| E2 | A guest clicks an answer | mod (`ConversationPicks`) | played 2026-12-16 (MOD7-T87): a square in their colour by that answer on both screens; gone when the host answers and the question changes |
| E3 | One player presses ESC in a story video | mod (`VideoSkip`) | played 2026-12-16 (MOD7-T88): the video plays on for both, "SKIP (ESC): P2 READY · WAITING FOR P1" under it |
| E4 | Everyone presses ESC | mod (`VideoSkip`) | played 2026-12-16 (MOD7-T88): both copies stopped within 25 ms |
