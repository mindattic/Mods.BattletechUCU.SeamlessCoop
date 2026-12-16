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

## Change of scene

| # | Scenario | Who guards it | Result |
|---|---|---|---|
| C1 | Host leaves a co-op battle by Esc > LOAD | mod (`FollowHostPatch`) | played 2026-12-13 (MOD7-T63) |
| C2 | Mission won, everyone back on the ship | UCU | played 2026-12-16 (AUTO-T76) |

## Together on the ship

| # | Scenario | Who guards it | Result |
|---|---|---|---|
| D1 | Two players open the same Mech in the Mech Lab | UCU lock, mod badge (`ShipLocks`) | played 2026-12-16 (MOD7-T81) |
| D2 | Two players open the same MechWarrior | mod (`PilotLocks`) | played 2026-12-16 (MOD7-T81) |
| D3 | Storage parts in a build in progress | UCU claims | played 2026-12-12 (MOD7-T15) |
| D4 | Host repairs a Mech another player has open in the Mech Lab | UCU refuses (`RefuseHostAction`); the mod puts its popup into words (`WireTextPopupPatch`) | played 2026-12-16 (MOD7-T86): refused; the popup read "{0} is editing this 'Mech. {1} waits…␟Player 2␟Repair" until the fix, then "Player 2 is editing this 'Mech. Repair waits until they leave the Mech Lab." |
