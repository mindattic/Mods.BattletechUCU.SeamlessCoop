using System;
using System.Collections.Generic;
using System.Linq;
using BattleTech;
using BattleTech.Network;
using BattleTech.Network.Server;
using UnityEngine;

using Mods.BattletechUCU.Shared;

namespace Mods.BattletechUCU.Coop.Patches
{
    /// <summary>
    /// PLAYERS, the party page, drawn in the centred window (SeamlessCoopScreen, the PARTY tab, opened from the corner button; owner, 2026-12-12: "it controls all multiplayer setup; whoever fields the
    /// Mechs doesn't matter, what is configured in PLAYERS determines which player controls which Mech"). It lists
    /// the players here (P1-P4 in their colours, names, Steam ids) and under each the lance slots M1-M4 they control (the
    /// lance plan, LanceSplit), named by the Mech in the slot where the game knows it: on the lance screen the Mech placed
    /// there, in battle the Mech fielded in it. The host drags a slot onto another player to give it to them
    /// (CoopMenu.SetPlanned: the guests are told, the lance screen follows at once, in battle the Mech changes hands
    /// between Mech turns); while dragging, a line in the target player's colour marks where the slot lands. Under the list
    /// the host has STEAM INVITE (Steam's invite list) and YOUR ADDRESS (copies the Steam id for a friend's Direct Address);
    /// a waiting guest has STOP WAITING; each friend's row has KICK. Waiting and rejoining friends are listed as notes
    /// (WaitingRoom). The rows are rebuilt twice a second (Refresh); the font is monospace (CoopLook.Mono). Any error
    /// switches it off for the session (logged).
    /// To add a button to the bottom row: add a bool for when it shows next to canInvite/canShare in DrawTab, count it in
    /// `n`, and draw it in the inviteRow block like STEAM INVITE.
    /// </summary>
    internal sealed class PlayersOverlay : MonoBehaviour
    {
        static PlayersOverlay _instance;
        internal static bool Exists => _instance != null;

        /// <summary>A slot is being dragged in PLAYERS (the panel keeps the tab open until it is dropped).</summary>
        internal static bool Dragging => _instance != null && _instance._dragging != null;
        static bool _failed;

        /// <summary>The screen kind PLAYERS is on ("Menu", "Ship", "Lance", "Battle"): each keeps its own place.</summary>
        internal static string ScreenKey { get; private set; } = "";

        /// <summary>Every frame from Invite.Tick: create it once.</summary>
        internal static void Ensure()
        {
            if (_instance != null || _failed || !CoopCore.Settings.ShowPlayersOverlay) return;
            try
            {
                var go = new GameObject("BattletechUCU.Coop.PlayersOverlay");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<PlayersOverlay>();
                Log.Info("PARTY ready (in battle the host drags a lance slot onto a player)");
            }
            catch (Exception e)
            {
                _failed = true;
                Log.Error("could not create the contacts list", e);
            }
        }

        /// <summary>One lance slot under a player: its label and the actor fielded in it (battle only).</summary>
        sealed class SlotLine
        {
            internal int Slot;
            internal string Label;
            internal AbstractActor Actor;
        }

        sealed class PlayerBlock
        {
            internal int Seat, Colour;
            internal string Id, Header, Where;
            internal readonly List<SlotLine> Slots = new List<SlotLine>();
        }

        List<PlayerBlock> _blocks = new List<PlayerBlock>();
        bool _inGroup;
        /// <summary>Lines under the players: friends waiting for a save (the waiting room), who is rejoining, the hint.</summary>
        List<string> _notes = new List<string>();
        float _refreshAt;

        void Update()
        {
            if (_failed)
            {
                // The window still closes on a new screen (SeamlessCoopScreen compares this key).
                GameInstance g = UnityGameInstance.BattleTechGame;
                ScreenKey = CoopRules.OverlayScreenKey(g?.Combat != null, g?.Simulation != null, false);
                return;
            }
            if (Time.unscaledTime < _refreshAt) return;
            _refreshAt = Time.unscaledTime + 0.5f;
            try { Refresh(); }
            catch (Exception e) { _failed = true; Log.Error("the contacts list failed and is off for this session", e); }
        }

        void Refresh()
        {
            GameInstance game = UnityGameInstance.BattleTechGame;
            bool loading = Unity.LoadingCurtainUp();
            bool lance = LanceScreenOpen();
            ScreenKey = CoopRules.OverlayScreenKey(game?.Combat != null, game?.Simulation != null, lance);
            if (loading) return; // keep the last rows while loading
            bool inSession = CampaignSessionHost.Active != null || CampaignPermissions.IsClient;
            var players = inSession ? CoopMenu.Players() : new List<CoopRules.SessionPlayer>();

            // Who is here: P1 always (you, before hosting starts), then each connected seat.
            var here = new Dictionary<int, CoopRules.SessionPlayer>();
            foreach (CoopRules.SessionPlayer p in players)
            {
                int seat = p.Host ? 1 : Seats.NumberOf(p.Id);
                if (seat >= 1 && seat <= LanceSplit.MaxPlayers && !here.ContainsKey(seat)) here[seat] = p;
            }
            if (!here.ContainsKey(1))
                here[1] = new CoopRules.SessionPlayer { Id = CoopMenu.LocalId, Name = game?.ProfileManager?.ActiveSession?.Callsign ?? "You", Host = true, Seat = 1 };

            // The slots and what is in them.
            CombatGameState combat = game?.Combat;
            var labels = new Dictionary<int, (string mech, string pilot, AbstractActor actor)>();
            int lanceSize = CoopRules.MinLanceSlots;
            if (combat != null)
            {
                lanceSize = Math.Max(lanceSize, CoopMenu.LanceSize(combat));
                for (int slot = 0; slot < lanceSize; slot++)
                {
                    AbstractActor a = MechOwnership.ActorInSlot(combat, slot);
                    if (a != null) labels[slot] = (a.IsDead ? a.DisplayName + " - destroyed" : a.Nickname ?? a.DisplayName, a.GetPilot()?.Callsign, a.IsDead ? null : a);
                }
            }
            else if (lance && CampaignSessionHost.Active != null)
            {
                var setup = FixedLanceSplitPatch.SetupRef(CampaignSessionHost.Active);
                foreach (var s in setup?.slots?.Where(x => x != null) ?? Enumerable.Empty<CampaignSetupSlot>())
                {
                    lanceSize = Math.Max(lanceSize, s.slot + 1);
                    if (!string.IsNullOrEmpty(s.mechGuid)) labels[s.slot] = (s.mech, s.pilot, null);
                }
            }

            // The waiting room (owner, 2026-12-12): friends waiting in the Steam lobby, a guest's own wait, rejoins.
            var notes = new List<string>();
            if (GuestWait.Waiting && !CampaignPermissions.IsClient) notes.Add(CoopRules.GuestWaitingLine(GuestWait.WaitingFor));
            foreach (string w in WaitingRoom.Waiting) notes.Add(CoopRules.WaitingFriendLine(w));
            foreach (string r in WaitingRoom.Rejoining) notes.Add(CoopRules.RejoiningLine(r));
            _notes = notes;

            string me = CoopMenu.LocalId;
            var bySeat = CoopRules.ContactSlots(LanceSplit.Plan, Math.Min(lanceSize, 8), here.Keys.ToList());
            _blocks = bySeat.Select(kv =>
            {
                CoopRules.SessionPlayer p = here[kv.Key];
                var info = new CoopRules.PartySeat
                {
                    Seat = kv.Key,
                    Colour = CoopMenu.SeatColour(kv.Key),
                    Name = p.Name,
                    SteamId = SteamIds.Of(p.Id),
                    Host = kv.Key == 1,
                    You = p.Id == me,
                };
                var block = new PlayerBlock { Seat = kv.Key, Id = p.Id, Colour = CoopRules.DefaultColour(info.Colour), Header = CoopRules.PartyHeader(info) };
                // Where they are on the ship (MOD7-T82): "Mech Lab: Blackjack", "Barracks: Hawke", "Store".
                if (combat == null) block.Where = PlayerWhere.Of(p.Id);
                // Owner, 2026-12-12: PLAYERS rearranges who controls which Mech during gameplay; elsewhere it only
                // lists the players connected (the lance screen has UCU's OWNER buttons).
                if (combat != null)
                foreach (int slot in kv.Value)
                {
                    labels.TryGetValue(slot, out var l);
                    block.Slots.Add(new SlotLine { Slot = slot, Label = CoopRules.SlotLine(slot, l.mech, l.pilot), Actor = l.actor });
                }
                return block;
            }).ToList();
        }

        static BattleTech.UI.LanceConfiguratorPanel _lance;
        float _lanceCheckAt;
        bool _lanceOpen;

        /// <summary>The lance screen is up (checked twice a second: a scene search).</summary>
        bool LanceScreenOpen()
        {
            if (Time.unscaledTime < _lanceCheckAt) return _lanceOpen;
            _lanceCheckAt = Time.unscaledTime + 0.5f;
            if (_lance == null) _lance = UnityEngine.Object.FindObjectOfType<BattleTech.UI.LanceConfiguratorPanel>();
            _lanceOpen = _lance != null && _lance.gameObject.activeInHierarchy;
            return _lanceOpen;
        }

        // ------------------------------------------------------------------ drawing PLAYERS

        GUIStyle _style, _button, _lookFrom;
        float _scroll;
        SlotLine _dragging;
        int _dragFrom;
        Vector2 _dragStart;
        bool _dragMoved;

        /// <summary>The window closed or changed page: a slot being dragged is let go, so it can't be dropped later by a
        /// click on a reopened PLAYERS.</summary>
        internal static void CancelDrag() { if (_instance != null) _instance._dragging = null; }

        /// <summary>Draws PLAYERS into area (called by SeamlessCoopScreen when its PLAYERS page is showing).</summary>
        internal static void Draw(Rect area, int font)
        {
            if (_instance == null || _failed) return;
            try { _instance.DrawTab(area, font); }
            catch (Exception e)
            {
                if (_instance._inGroup) { GUI.EndGroup(); _instance._inGroup = false; } // never leave the window's drawing offset
                _failed = true;
                Log.Error("the PLAYERS tab failed and is off for this session", e);
            }
        }

        void DrawTab(Rect area, int font)
        {
            CoopLook.Begin();
            if (_style == null || _style.font != CoopLook.Mono || _style.fontSize != font || !ReferenceEquals(_lookFrom, CoopLook.Label))
            {
                _lookFrom = CoopLook.Label; // copied again when CoopLook restyles (the game's palette read), or they kept the fallback colours
                // Monospace (owner, 2026-12-12): Steam ids, P1-P4 and M1-M4 line up and read clearly.
                _style = new GUIStyle(CoopLook.Label) { font = CoopLook.Mono, alignment = TextAnchor.MiddleLeft, fontSize = font, padding = new RectOffset(0, 0, 0, 0), wordWrap = false };
                _button = new GUIStyle(CoopLook.Button) { fontSize = Mathf.RoundToInt(font * 0.85f) };
            }
            Event e = Event.current;
            CombatGameState combat = UnityGameInstance.BattleTechGame?.Combat;
            bool host = CampaignSessionHost.Active != null || !CampaignPermissions.IsClient;

            float rowH = Mathf.Ceil(_style.CalcSize(new GUIContent("M")).y);
            float badgeW = CoopRules.BadgeSide(CoopLook.MWidth(_style)) + CoopRules.BadgeGap(CoopLook.MWidth(_style));
            const float padX = 10, padY = 6, gap = 4f;
            float buttonH = font * 1.9f;
            // Fill the list (owner, 2026-12-12): STEAM INVITE (Steam's invite list, the host); a friend's DIRECT ADDRESS is UCU's own (main menu > CAMPAIGN > MULTIPLAYER)
            GameInstance game = UnityGameInstance.BattleTechGame;
            bool guestWaiting = GuestWait.Waiting && !CampaignPermissions.IsClient;
            bool canInvite = host && !guestWaiting && (game?.Simulation != null || CoopCore.Settings.InviteFromMainMenu);
            // YOUR ADDRESS: this game's Steam id, which a friend types into DIRECT ADDRESS (UCU takes a SteamID there).
            // The same buttons on every screen (owner, 2026-12-12: one screen had STEAM INVITE and the address, another only
            // STEAM INVITE): a friend's Direct Address joins on the ship and mid-battle alike (UCU lets them in at a turn
            // boundary). Without Steam the click says so (CopyAddress).
            bool canShare = canInvite;
            bool inviteRow = canInvite || canShare || guestWaiting;
            var list = new Rect(area.x, area.y, area.width, Mathf.Max(0, area.height - (inviteRow ? buttonH + gap + padY : 0)));
            float kickW = _button.CalcSize(new GUIContent("KICK")).x + 12;

            if (e.type == EventType.ScrollWheel && list.Contains(e.mousePosition)) { _scroll = Mathf.Max(0, _scroll + e.delta.y * rowH); e.Use(); }

            // Rows, scrolled; each player's block is a drop target, each slot line a drag handle (the host's).
            var targets = new List<(int seat, Rect r)>();
            // Where a dragged slot would land in each player's list (absolute y), and that player's colour.
            var spots = new List<(int seat, int slot, float y)>();
            var ends = new Dictionary<int, (float y, int colour)>();
            float y = list.y + padY - _scroll, totalTop = y;
            string kick = null;
            GUI.BeginGroup(list);
            _inGroup = true;
            foreach (PlayerBlock b in _blocks)
            {
                float blockTop = y;
                var line = new Rect(padX, y - list.y, list.width - 2 * padX, rowH);
                float x = padX + CoopLook.Badge(line, padX, b.Colour, _style);
                bool kickable = host && b.Seat >= 2 && CampaignSessionHost.Active != null;
                CoopLook.Fit(new Rect(x, line.y, line.width - x - (kickable ? kickW + 4 : 0), rowH), b.Header, _style);
                if (kickable && CoopLook.Btn(new Rect(line.xMax - kickW, line.y, kickW, rowH), "KICK", true, true, _button)) kick = b.Id;
                y += rowH;
                if (!string.IsNullOrEmpty(b.Where))
                {
                    CoopLook.Fit(new Rect(padX + badgeW, y - list.y, list.width - 2 * padX - badgeW, rowH), "<color=#9DA6AE>" + b.Where + "</color>", _style);
                    y += rowH;
                }
                foreach (SlotLine m in b.Slots)
                {
                    var r = new Rect(padX + badgeW, y - list.y, list.width - 2 * padX - badgeW, rowH);
                    spots.Add((b.Seat, m.Slot, y));
                    bool held = _dragging != null && _dragging.Slot == m.Slot && _dragMoved; // the rows are rebuilt twice a second
                    CoopLook.Fit(r, "<color=#" + CoopRules.ColourHex[b.Colour] + ">▸</color> " + (held ? "<color=#9DA6AE>" + m.Label + "</color>" : m.Label), _style);
                    if (host && e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition))
                    {
                        _dragging = m; _dragFrom = b.Seat; _dragStart = e.mousePosition; _dragMoved = false;
                        e.Use();
                    }
                    y += rowH;
                }
                ends[b.Seat] = (y, b.Colour);
                if (b.Slots.Count == 0 && combat != null)
                {
                    CoopLook.Fit(new Rect(padX + badgeW, y - list.y, list.width - 2 * padX - badgeW, rowH), "<color=#9DA6AE>" + CoopRules.Spectating + "</color>", _style);
                    y += rowH;
                }
                targets.Add((b.Seat, new Rect(list.x, blockTop, list.width, y - blockTop)));
                y += gap;
            }
            foreach (string note in _notes)
            {
                CoopLook.Fit(new Rect(padX, y - list.y, list.width - 2 * padX, rowH), "<color=#9DA6AE>" + note + "</color>", _style);
                y += rowH;
            }
            if (_blocks.Count < 2 && _notes.Count == 0)
            {
                CoopLook.Fit(new Rect(padX, y - list.y, list.width - 2 * padX, rowH), "<color=#9DA6AE>" + CoopRules.NobodyHereYet + "</color>", _style);
                y += rowH;
            }
            GUI.EndGroup();
            _inGroup = false;
            _scroll = Mathf.Clamp(_scroll, 0, Mathf.Max(0, (y - totalTop) - list.height + padY));

            // Dragging: the slot follows the mouse; dropped on another player, it is theirs.
            if (_dragging != null)
            {
                Vector2 mouse = e.mousePosition;
                if (e.type == EventType.MouseDrag) { if ((mouse - (_dragStart + list.position)).sqrMagnitude > 16) _dragMoved = true; e.Use(); }
                int over = targets.Where(t => t.r.Contains(mouse)).Select(t => t.seat).DefaultIfEmpty(0).First();
                bool may = CoopRules.MayDrag(host, _dragFrom, over);
                if (_dragMoved && e.type == EventType.Repaint)
                {
                    foreach (var t in targets.Where(t => t.seat == over && may)) { GameLook.Box(t.r, new Color(1f, 1f, 1f, 0.10f)); GameLook.Outline(t.r, new Color(1f, 1f, 1f, 0.7f), 1); }
                    // The drop line (owner, 2026-12-12: "a line to show where it would be dropped whether within the same team or
                    // onto a different players team"): where the slot lands in that player's list, which runs M1-M4 in order. Over
                    // its own player it marks where it already is (letting go there changes nothing).
                    if (over != 0 && ends.TryGetValue(over, out var end))
                    {
                        float lineY = spots.Where(s => s.seat == over && s.slot > _dragging.Slot).Select(s => s.y).DefaultIfEmpty(end.y).First();
                        if (over == _dragFrom) lineY = spots.Where(s => s.seat == over && s.slot == _dragging.Slot).Select(s => s.y).DefaultIfEmpty(lineY).First();
                        float lx = list.x + padX + badgeW * 0.5f;
                        var bar = new Rect(lx, Mathf.Clamp(lineY - 1.5f, list.y, list.yMax - 3f), list.xMax - padX - lx, 3f);
                        Color c = GameLook.Hex(CoopRules.ColourHex[end.colour], Color.white);
                        GameLook.Box(bar, may || over == _dragFrom ? c : new Color(c.r, c.g, c.b, 0.35f));
                        GameLook.Box(new Rect(bar.x - 3f, bar.center.y - 4f, 3f, 8f), c); // a tick at its start, like an insert mark
                    }
                    var ghost = new Rect(mouse.x + 12, mouse.y - rowH * 0.5f, _style.CalcSize(new GUIContent(_dragging.Label)).x + 12, rowH);
                    GameLook.Box(ghost, new Color(GameLook.Panel.r, GameLook.Panel.g, GameLook.Panel.b, 0.92f));
                    GUI.Label(new Rect(ghost.x + 6, ghost.y, ghost.width - 6, ghost.height), _dragging.Label, _style);
                }
                if (e.rawType == EventType.MouseUp)
                {
                    if (_dragMoved && may) Drop(_dragging, over, combat);
                    _dragging = null;
                    e.Use();
                }
            }

            if (inviteRow)
            {
                var row = new Rect(area.x + padX, area.yMax - buttonH - padY, area.width - 2 * padX, buttonH);
                int n = (canInvite ? 1 : 0) + (canShare ? 1 : 0) + (guestWaiting ? 1 : 0);
                float bw = (row.width - (n - 1) * gap) / n, bx = row.x;
                if (guestWaiting) { if (CoopLook.Btn(new Rect(bx, row.y, bw, buttonH), "STOP WAITING", true, false, _button)) { GuestWait.Stop(); _refreshAt = 0; } bx += bw + gap; }
                if (canInvite) { if (CoopLook.Btn(new Rect(bx, row.y, bw, buttonH), "STEAM INVITE", true, true, _button)) CoopMenu.InviteFriend(); bx += bw + gap; }
                if (canShare && CoopLook.Btn(new Rect(bx, row.y, bw, buttonH), Time.unscaledTime < _copiedUntil ? "COPIED" : "YOUR ADDRESS", true, false, _button)) CopyAddress();
            }
            if (kick != null && CoopMenu.Kick(kick, false)) _refreshAt = 0;
        }

        float _copiedUntil;

        /// <summary>YOUR ADDRESS: this game's Steam id onto the clipboard, for a friend's DIRECT ADDRESS.</summary>
        void CopyAddress()
        {
            string id = WaitingRoom.MySteamId();
            if (string.IsNullOrEmpty(id)) { CoopHelp.Show("PARTY", "Steam isn't running, so there is no Steam id to give. Start the game from Steam."); return; }
            GUIUtility.systemCopyBuffer = id;
            _copiedUntil = Time.unscaledTime + 2f;
            Log.Info("YOUR ADDRESS copied (this game's Steam id)");
        }

        /// <summary>A slot dropped on a player: they control it from now (the plan, synced); in battle the Mech fielded
        /// there changes hands now if it can, else between Mech turns (BattleSeats).</summary>
        void Drop(SlotLine m, int seat, CombatGameState combat)
        {
            CoopMenu.SetPlanned(m.Slot, LanceSplit.Seat(seat));
            if (combat != null && m.Actor != null) MechOwnership.Assign(combat, m.Actor, BattleSeats.IntendedOwner(combat, m.Slot));
            Log.Info("PLAYERS: " + m.Label + " dropped on P" + seat);
            _refreshAt = 0; // show it at once
        }
    }
}
