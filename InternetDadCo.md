# Bringing SeamlessCoop into BATTLETECH UCU: a prompt for the UCU author

This file is a prompt. Paste it (with this repo next to UCU's source) into an AI coding agent working in the **BATTLETECH UCU** repository, or read it yourself. It describes every feature of the SeamlessCoop mod, where it lives in this repo, which UCU code it changes from the outside, and how to build it into UCU natively, so the features can be lifted out of the mod and the mod retired.

SeamlessCoop's author offers these features to UCU freely. Every Harmony patch in the mod is a change UCU could make directly in its own code; that is what this prompt asks for.

---

## The prompt

You are working in the BATTLETECH UCU source. Beside it is `Mods.BattletechUCU.SeamlessCoop` (https://github.com/mindattic/Mods.BattletechUCU.SeamlessCoop), a ModTek mod for UCU 2.4.7-5B that adds Campaign and Career co-op for up to four players on top of UCU's own multiplayer (`CampaignSessionHost`, `CampaignSessionClient`, `NetworkGameInstance`, `SteamLobby`, `CampaignCoopRecord`). Your job: bring its features into UCU itself, one at a time, so UCU does natively what the mod does by patching.

Before you start:
1. Read the mod's `NOTES.md`: it maps every UCU type, private field and method the mod touches and how UCU's co-op works today.
2. Read the mod's `README.md` ("On screen", "Play", "Extending the mod") for what players see.
3. Each feature below names the mod's files. Every Harmony patch there is `[HarmonyPatch(typeof(UcuType), "Method")]` with a Prefix or Postfix: natively, put that logic **inside `UcuType.Method`** and drop the reflection (`AccessTools.Field(...)`) for direct field access.
4. The mod keeps every decision in `src\Coop\CoopRules.cs` (pure C#, unit-tested in `tests\Coop\`). Bring the rules over with their tests; they don't depend on the game.

Rules to keep while porting:
- **Lockstep.** A co-op battle runs every order on every player's game. Anything that changes a battle (an ownership change, a cheat) must happen on every machine, in the same place in the order stream. The mod does it by having the host send a message and each game apply the same change; natively, make it an invocation in the order stream.
- **Saves stay the game's own.** Nothing co-op goes into a save except UCU's own `CampaignCoopRecord`. Seats and the slot plan live in memory.
- **Mouse only.**
- **Don't override a choice UCU already offers**; extend it.
- Port in the order below: each section stands alone, but the early ones are what the later ones build on.

Work feature by feature: port it, keep its tests, build, play it with two copies of the game, then move on. Leave a note of what you changed in UCU's own docs.

---

## 1. Hosting without asking: the session follows the save

**What players get:** load a Campaign or Career save and you are hosting; friends invited are let in by themselves; a contract started with nobody hosting is still hosted.

**Mod:** `src\Coop\Patches\CoopMenuPatch.cs`
- `AutoHost` opens the co-op session the way `CampaignMultiplayerPanel`'s Open does, once per loaded campaign.
- `AutoAcceptJoinPatch` prefixes `CampaignSessionHost.OnRequestArrived` and accepts every join that isn't banned.
- `HostedBattlePatch.cs` `HostBeforeContractPatch`: hosts before `SimGameState.StartContract` if no session is open.

**Native:** a setting "host automatically" (default on). Open the session in the save-loaded path, and accept joins in `OnRequestArrived` when it's on, keeping the ban list. The rule is `CoopRules.ShouldAutoHost`, with tests in `HostingRulesTests`.

## 2. Every battle can be joined, mid-battle too

**What players get:** a friend can join a battle the host started alone, or a battle loaded from any save, and gets the Mechs planned for their seat.

**Mod:** `HostedBattlePatch.cs` and `AnyBattleSavePatch.cs`
- `HostedBattleIsCoopPatch`: `HasCoopUnitMapSource` is true whenever a session is hosted, not only with a guest connected at launch.
- `HostedBattleSeatPatch`: opens the join seat that `RecordContractRoster` otherwise closes.
- `AnyBattleSaveOpensCoopPatch` (prefix on `TryResumeFromSave`): writes a `CampaignCoopRecord` for any battle save, **host only**. A guest that loads the host's snapshot must not write one, or it opens a second session of its own (found in play).
- `NoWaitOnBattleLoadPatch` (`ApplyReload`).
- `BindLoadedLancePatch`.
- `Player2SeatRosterPatch`, `Player2SeatAcceptPatch`, `Player2SeatConnectPatch`: a new player mid-battle is treated like a rejoin into a free seat.

**Native:** make a hosted battle co-op from the start. Let `RecordContractRoster` and the join gate take anyone in a free seat. Write the co-op record for any battle the host saves. Tests: `HostedBattleTests`, `BattleSaveTests`, `tests\Game\InviteFlowTests` (`Step6_AFriendCanJoinABattleTheHostStartedAlone`).

## 3. Seats P1-P4 and the slot plan: who controls which Mech

**What players get:**
- The host is P1. Friends take P2-P4 in join order and keep their seat through drops, loads and the main menu.
- The lance slots M1-M4 are dealt by how many are playing: alone, all four; two players, P1 M1-M2 and P2 M3-M4; three, P1 M1-M2, P2 M3, P3 M4; four, one each. They are dealt again only when a new player takes a seat.
- Whatever Mech is fielded in a slot is played by that slot's player. A slot planned for an empty seat goes to P1. A player with no slots watches.

**Mod:**
- `src\Coop\LanceSplit.cs`: the plan.
- `CoopRules.SeatBook`, `CoopRules.CountPlan`: the deal.
- `Seats.cs`: seats, `TickCountPlan`.
- `FixedLanceSplitPatch.cs`:
  - `FixedLanceSplitPatch` applies the plan to `CampaignSessionHost.slotOwners` on every `PushSetup`;
  - `OwnerPopupFollowsPlanPatch` makes UCU's own OWNER popup (`SetSlotOwner`) write into the plan.
- `BattleSeats.cs`: in battle, once a second, hands each slot's Mech to its seat's player between Mech turns, through `MechOwnership.Assign`. That changes UCU's co-op unit map the way a rejoin does, and the host sends the map.
- `MechOwnershipPatch.cs`: portraits get a border in the owner's colour (`OwnerColorPatch` on `CombatHUDPortrait.LateUpdate`).
- Colours, P1 blue, P2 orange, P3 red, P4 green: `CoopRules.ColourHex`.

**Native:**
- Keep seats beside `slotOwners`, with the deal as the default and the OWNER popup as the override.
- In battle, make a change of owner an order (an invocation) so every game applies it at the same point; don't patch the map from outside.
- Tests: `SkullMenuTests` (the deal), `LancePlanTests`, `FourPlayerTests`, `SpectatorTests`, `ApplySplitTests`.

## 4. The party survives every change of state

**What players get:**
- A party can form at the main menu: the Steam lobby opens there, and invited friends wait, listed as waiting.
- When the host loads a save, everyone waiting comes in.
- The team follows the host through every load and to the main menu.
- A dropped friend rejoins by themselves.
- The host's Esc > LOAD keeps the party (UCU's own LOAD no longer ends the session).

**Mod:**
- `InvitePatch.cs`:
  - `Invite.MainMenuLobby` opens the lobby at the menu (setting `InviteFromMainMenu`);
  - `GuestWait` retries until the host is hosting;
  - `InviteWhileHostingPatch` lets a player accept an invite while in a game of their own;
  - `JoinFromGame`;
  - `AutoRejoinPatch` on `CampaignSessionClient.GoToMainMenu`.
- `WaitingRoom.cs`:
  - `StayInHostLobbyPatch`: the guest stays in the host's Steam lobby after `SteamLobby.HandleLobbyEntered` instead of leaving it;
  - `DirectAddressWaitPatch`: Direct Address keeps trying;
  - `WaitingRoom` reads the lobby members, plus UCU's `rejoinQueue` / `rejoinWaiting` to say who is rejoining.
- `FollowHostPatch.cs`:
  - `FollowHostToOtherCampaignPatch` on `CampaignSessionClient.FinishSet`: reload when the host's campaign changed;
- `CoopSync.TickHostMenu`: tells guests the host is at the main menu.
- `EarlyCoopLoadersPatch.cs`: installs UCU's co-op battle-load fixes at the main menu.

**Native:** a session that outlives the loaded campaign: open the lobby at the main menu, keep connected guests through a load (resend the snapshot instead of closing), and rejoin automatically after a drop. Tests: `WaitingRoomTests`, `MenuLobbyTests`, `StayConnectedTests`, `JoinFromGameTests`, `InviteFlowTests`.

## 5. Friends have the whole ship

**What players get:**
- Every ship screen for every player.
- Guest requests for the spending level, alliances and heraldry.
- Anyone may save into their own folder.
- A guest's LOAD asks to leave the campaign first.
- Everyone sees what the others changed ("P2 refit Blackjack").

**Mod:**
- `GuestAccessPatch.cs`: grants every guest permission UCU has.
- `GuestShipRequestPatch.cs`: requests for Captain's Quarters spending, forming and breaking alliances, and heraldry, over UCU's `CampaignRequestClient.Begin`; also the guest's Save and Quit, and Load.
- `GuestSavePatch.cs`: `GameInstance.CanSave` (`CoopRules.MaySaveLocally`).
- `PartnerChangesPatch.cs`: the change notices.
- UCU already locks a Mech in the Mech Lab to its first editor and claims storage parts (`MechLabPanel.ValidateLoadout`, `CMP11SyncClaims`); keep that.

**Native:** add the three missing guest requests to UCU's request set, a "full guest access" default, and local saves for guests. Tests: `GuestGrantTests`, `ShipRequestTests`, `PartnerChangesTests`.

## 6. Conversations: everyone watches, the host answers

**Mod:**
- `ConversationWatchPatch.cs`: the guest's answer clicks in conversations and ship events are refused with a note; the host's choice plays on every screen.
- `CrewChatPatch.cs`: one-on-one crew chats are mirrored too. UCU's `CampaignStoryMirror.OnStart` sends only group conversations.

**Native:** mirror every conversation, and give the host alone the answers.

## 7. The party and settings window

**What players get:**
- One always-visible button in the upper-right corner, left of the game's own corner buttons, with the mod's icon. It opens SEAMLESS COOP, one centred window laid out like the game's Settings, with tabs PARTY, OPTIONS, MANUAL and CHEATS (host only).
- PARTY lists:
  - the players and their Steam ids;
  - under each player, their slots (the host drags a slot onto a player, and a line marks where it lands);
  - STEAM INVITE, YOUR ADDRESS (copies the Steam id for Direct Address), STOP WAITING and KICK.
- A MANUAL of popups at the main menu, titled "Seamless Coop v" plus the UCU release.

**Mod:**
- `CornerButton.cs`, `SeamlessCoopScreen.cs`, `PlayersOverlay.cs`, `CoopSettingsPage.cs`.
- `CoopSettingsPage.DrawManual`: the MANUAL tab; its text is `CoopRules.InfoPages`.
- `CoopLook.cs`: the game's palette and fonts.

**Native:** fold PARTY into UCU's own MULTIPLAYER panel, and the MANUAL into UCU's help. The mod's IMGUI windows exist only because a mod can't add to UCU's panels cleanly; UCU should use its own UI.

## 8. Host cheats

**Mod:**
- `WinMissionPatch.cs`: WIN MISSION completes every objective, as the game's debug does, takes enemy pilots out so the salvage is full, and pays the top of each slider (`MaxRewardsPatch` on `Contract.CompleteContract`).
- `RepairAllCheat.cs`: REPAIR ALL, via `SimGameState.Mech_InstantRepairAll`.
- `KillOnHit.cs`:
  - KILL ON HIT, a switch: while it is on, every enemy a players' Mech hits loses its head and pilot at the end of that attack;
  - RESTOCK ALL AMMO: refills every ammo bin and the weapons' internal ammo.
  - Both reach guests as `ccoop|kill|v1|on/off` and `ccoop|ammo|v1|restock`, and every game applies them.

**Native:** a host-only debug menu. In battle each cheat should be an invocation, so lockstep holds without a side message.

## 9. Small things

- `SkipIntrosPatch.cs`: turns on UCU's `BattleTech.SkipIntro.Enabled` by default.
- `SkirmishGatePatch.cs`: a skirmish started while a party waits at the main menu plays alone. Skirmish is otherwise left untouched.
- `CoopMenuButtonPatch`: hides UCU's MULTIPLAYER button in the campaign's Esc menu. Natively, PARTY is that menu, so this goes away.

## The mod's host-to-guest messages

All of them ride `CampaignSessionHost.TrySendProtocolPayload` with the prefix `ccoop|`. A guest without the mod drops them. Formats are in `CoopRules`; round-trip tests are in `SyncMessageTests`. Natively, each becomes a first-class protocol message:

| Message | Carries |
|---|---|
| `ccoop|hello|v1|<version>|<hostId>` | the mod version (guests warn on a mismatch) |
| `ccoop|host|v1|<name>|<steamId>` | the host's name and Steam id |
| `ccoop|mods|v1|...` | the host's BattletechUCU mods, to check both players match |
| `ccoop|colours|v1|P1=n,...` | seat colours |
| `ccoop|seats|v1|<id>=<seat>,...` | who sits where |
| `ccoop|plan|v1|<letters>` | the slot plan M1-M4 |
| `ccoop|status|v1|menu` | the host went to the main menu |
| `ccoop|kill|v1|on` / `off` | KILL ON HIT |
| `ccoop|ammo|v1|restock` | RESTOCK ALL AMMO |

## What to leave behind

- `SecondPlayer.cs` and `tools\second-player.ps1`: a test rig for two copies on one PC.
- `ModSet.cs`: the mod-list check.
- `CoopModes` and the old-mod-folder handling: mod packaging only.
- `Unity.cs` and `SteamIds.cs`: reflection that exists only because the mod builds without Unity and Steamworks.

## How to check each port

1. Build UCU and run the ported tests.
2. Play it with two copies of the game on one PC (the mod's `tools\second-player.ps1` shows how: its own folder, its own profile, a second Steam session). Host loads a save, the friend joins, contract, READY, DEPLOY, a drop and rejoin mid-battle, and back to the ship.
3. Check both games agree on every Mech's owner, damage and position after each step.
