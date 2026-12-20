using System;
using System.Collections.Generic;
using System.Linq;

using Mods.BattletechUCU.Shared;

namespace Mods.BattletechUCU.Coop
{
    /// <summary>
    /// Everything the patches decide, as plain functions with no game types, so tests/ can check it without the game.
    /// The patches only read UCU's state, call these, and write the result back.
    /// </summary>
    public static class CoopRules
    {
        /// <summary>What a player with no Mechs is: they see everything and command nothing.</summary>
        public const string Spectating = "spectating";

        /// <summary>PLAYERS when nobody else is here.</summary>
        public const string NobodyHereYet = "Nobody else is here. STEAM INVITE asks a friend in.";

        // ---- the waiting room (owner, 2026-12-12: "setup a party under the PLAYERS menu on the main screen by inviting
        // people via steam or direct address"). UCU can host only with a save loaded, so at the main menu friends who
        // accepted wait in the host's Steam lobby and join when the host loads a save.

        /// <summary>The friends waiting in the host's Steam lobby: every member but the host and anyone already
        /// connected, by Steam id, in lobby order, at most max (a lance has room for three friends).</summary>
        public static List<string> WaitingNames(IEnumerable<KeyValuePair<ulong, string>> members, ulong self, ICollection<ulong> connected, int max = 3)
        {
            var names = new List<string>();
            var seen = new HashSet<ulong>();
            foreach (var m in members ?? Enumerable.Empty<KeyValuePair<ulong, string>>())
            {
                if (m.Key == 0 || m.Key == self || (connected != null && connected.Contains(m.Key)) || !seen.Add(m.Key)) continue;
                names.Add(string.IsNullOrEmpty(m.Value) ? m.Key.ToString() : m.Value);
                if (names.Count >= max) break;
            }
            return names;
        }

        public static string WaitingFriendLine(string name) => name + " · waiting, joins when you load a save";

        public static string GuestWaitingLine(string host) => "Waiting for " + (string.IsNullOrEmpty(host) ? "the host" : host) + " to load a save";

        public static string RejoiningLine(string name) => name + " · joining: comes in as the turn ends"; // MOD7-T57: say what it waits on (MOD7-T75: the lance braces)

        public static string RejoiningText(string name) => name + " is joining: the lance braces and they come in as the turn ends.";

        /// <summary>
        /// The host braces the players' lance for a friend waiting to join mid-battle (owner, 2026-12-15, MOD7-T75: "make it
        /// so everyone on the team just braces, that way it will be enemy turn and the player 2 can join"): UCU lets a joiner
        /// in only when the turn passes to another team. Once the friend has waited 3 s (everyone has seen the line), on the
        /// players' turn (in combat or before contact), with nothing moving or firing and a Mech left to act: it braces (one
        /// a second, until the turn passes).
        /// </summary>
        public static bool BraceForJoiner(float waitedSeconds, bool playersTurn, bool mechToBrace, bool orderActive) =>
            waitedSeconds >= 3f && playersTurn && mechToBrace && !orderActive;

        /// <summary>The host tells every guest a player waits for the lance's turn to end (MOD7-T70, MOD7-T72): "ccoop|joining|name".</summary>
        public static string EncodeJoining(string name)
        {
            // Kept to the 64 characters DecodeJoining accepts, or a long name lost the line on every guest.
            string n = (name ?? "").Replace("|", "/");
            return SyncPrefix + "joining|" + (n.Length > 64 ? n.Substring(0, 64) : n);
        }

        /// <summary>Reads EncodeJoining: the name, or null.</summary>
        public static string DecodeJoining(string payload)
        {
            const string head = SyncPrefix + "joining|";
            if (payload == null || !payload.StartsWith(head, StringComparison.Ordinal)) return null;
            string name = payload.Substring(head.Length);
            return name.Length == 0 || name.Length > 64 ? null : name;
        }

        /// <summary>Whether UCU's refusal of a join (CampaignSessionClient.JoinFailed, its English text) ends a guest's wait:
        /// a wrong password, a full campaign, a ban, a denied request or different game data won't change by trying again,
        /// so the guest leaves the host's lobby and stops waiting; an unreachable host or an expired request keeps waiting.</summary>
        public static bool RefusalEndsWait(string english)
        {
            string t = english ?? "";
            return t == "Password authentication failed." || t == "This lobby is full." || t == "You are currently banned from this lobby."
                || t == "The host denied your join request." || t.StartsWith("Game version mismatch", StringComparison.Ordinal)
                || t.StartsWith("Game data mismatch", StringComparison.Ordinal) || t.StartsWith("Incompatible", StringComparison.Ordinal)
                || t.StartsWith("Compatibility details", StringComparison.Ordinal);
        }

        public static string AddressCopiedText(string steamId) => "Your address (Steam id " + steamId + ") is copied: a friend types it into DIRECT ADDRESS.";

        public const int MinLanceSlots = 4;

        /// <summary>The session size to host with: the MaxPlayers setting kept to 2-4 (UCU allows at most 4).</summary>
        public static int SessionSize(int setting) => Math.Max(2, Math.Min(LanceSplit.MaxPlayers, setting));

        /// <summary>
        /// The player id in each seat for the lance split (index 0 = seat 1, the host, always ""): the connected
        /// players in the seats the seat book gives them (it remembers each player's seat for the whole session).
        /// Alone with Impersonate Player: the pretend players in seats 2-4. A 5th player has no seat (they spectate).
        /// </summary>
        public static string[] SplitSeats(SeatBook book, IList<string> connectedInOrder, bool impersonate, IList<string> simulatedIds)
        {
            int connected = connectedInOrder == null ? 0 : connectedInOrder.Count(id => !string.IsNullOrEmpty(id));
            if (connected == 0)
            {
                var seats = new string[LanceSplit.MaxPlayers];
                seats[0] = "";
                if (impersonate && simulatedIds != null)
                    for (int i = 0; i < simulatedIds.Count && i + 1 < seats.Length; i++) seats[i + 1] = simulatedIds[i];
                return seats;
            }
            return (book ?? new SeatBook()).Seat(connectedInOrder);
        }

        /// <summary>The seat (Host, Guest, Player3, Player4) a player id sits in, from SplitSeats; None if no seat.</summary>
        public static SlotOwner SeatOf(string[] seats, string playerId, string hostId)
        {
            if (string.IsNullOrEmpty(playerId)) return SlotOwner.None;
            if (playerId == hostId || playerId == "") return SlotOwner.Host;
            for (int i = 1; seats != null && i < seats.Length; i++) if (seats[i] == playerId) return LanceSplit.Seat(i + 1);
            return SlotOwner.None;
        }

        /// <summary>
        /// Who sits in seats 2-4 (Players 2-4), kept for the whole co-op session so a player who drops out and comes
        /// back (or who follows the host through a load, a mission or the main menu) keeps their seat, colour and
        /// Mechs. A new player gets the lowest seat nobody connected holds, preferring one nobody has held.
        /// Memory only: nothing is saved.
        /// </summary>
        public sealed class SeatBook
        {
            readonly Dictionary<string, int> _seats = new Dictionary<string, int>(StringComparer.Ordinal);
            readonly object _lock = new object();

            /// <summary>The remembered seat (2-4) of a player, 0 if none.</summary>
            public int SeatOf(string id)
            {
                lock (_lock) return id != null && _seats.TryGetValue(id, out int s) ? s : 0;
            }

            public Dictionary<string, int> All()
            {
                lock (_lock) return new Dictionary<string, int>(_seats, StringComparer.Ordinal);
            }

            /// <summary>Guest side: the host's seat book.</summary>
            public void Replace(IDictionary<string, int> seats)
            {
                lock (_lock)
                {
                    _seats.Clear();
                    if (seats != null) foreach (var kv in seats) if (!string.IsNullOrEmpty(kv.Key) && kv.Value >= 2 && kv.Value <= LanceSplit.MaxPlayers) _seats[kv.Key] = kv.Value;
                }
            }

            public void Clear() { lock (_lock) _seats.Clear(); }

            /// <summary>
            /// The host puts a player in seat 2-4 (SEAMLESS COOP > PARTY). Whoever is connected in that seat swaps into the
            /// mover's old seat; someone remembered there who isn't connected is forgotten (they get a free seat when
            /// they come back). Returns whether anything changed. Seats own the Mechs, so the mover takes that seat's.
            /// </summary>
            public bool Move(string id, int seat, ICollection<string> connected)
            {
                if (string.IsNullOrEmpty(id) || seat < 2 || seat > LanceSplit.MaxPlayers) return false;
                lock (_lock)
                {
                    int from = _seats.TryGetValue(id, out int f) ? f : 0;
                    if (from == seat) return false;
                    foreach (string other in _seats.Where(kv => kv.Value == seat && kv.Key != id).Select(kv => kv.Key).ToList())
                    {
                        if (from >= 2 && connected != null && connected.Contains(other)) _seats[other] = from;
                        else _seats.Remove(other);
                    }
                    _seats[id] = seat;
                    return true;
                }
            }

            /// <summary>
            /// Seats the connected players (in connection order) and remembers them: index 0 is the host (""),
            /// index n-1 the player id in seat n, null for an empty seat. Players with no seat left are not seated.
            /// </summary>
            public string[] Seat(IList<string> connectedInOrder)
            {
                var seats = new string[LanceSplit.MaxPlayers];
                seats[0] = "";
                if (connectedInOrder == null) return seats;
                var ids = connectedInOrder.Where(id => !string.IsNullOrEmpty(id)).Distinct(StringComparer.Ordinal).ToList();
                lock (_lock)
                {
                    var unseated = new List<string>();
                    foreach (string id in ids)
                        if (_seats.TryGetValue(id, out int s) && seats[s - 1] == null) seats[s - 1] = id;
                        else unseated.Add(id);
                    foreach (string id in unseated)
                    {
                        int free = -1;
                        for (int i = 1; i < seats.Length && free < 0; i++) if (seats[i] == null && !_seats.ContainsValue(i + 1)) free = i;
                        for (int i = 1; i < seats.Length && free < 0; i++) if (seats[i] == null) free = i; // a seat held by someone gone
                        if (free < 0) { _seats.Remove(id); continue; }
                        foreach (string gone in _seats.Where(kv => kv.Value == free + 1).Select(kv => kv.Key).ToList()) _seats.Remove(gone);
                        seats[free] = id;
                        _seats[id] = free + 1;
                    }
                }
                return seats;
            }
        }

        /// <summary>The seat book for the guests: "ccoop|seats|v1|id:2,id:3" (ids with ':', ',' or '|' are skipped).</summary>
        public static string EncodeSeats(IDictionary<string, int> seats) =>
            SyncPrefix + "seats|v1|" + string.Join(",", (seats ?? new Dictionary<string, int>())
                .Where(c => !string.IsNullOrEmpty(c.Key) && c.Key.IndexOfAny(new[] { ':', ',', '|' }) < 0 && c.Value >= 2 && c.Value <= LanceSplit.MaxPlayers)
                .OrderBy(c => c.Value)
                .Select(c => c.Key + ":" + c.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray());

        /// <summary>The seats in a seats message, or null if it isn't one. Bad entries are skipped.</summary>
        public static Dictionary<string, int> DecodeSeats(string payload)
        {
            const string head = SyncPrefix + "seats|v1|";
            if (payload == null || !payload.StartsWith(head, StringComparison.Ordinal)) return null;
            var result = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (string entry in payload.Substring(head.Length).Split(','))
            {
                int colon = entry.LastIndexOf(':');
                if (colon <= 0 || !int.TryParse(entry.Substring(colon + 1), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int s)) continue;
                if (s < 2 || s > LanceSplit.MaxPlayers) continue;
                result[entry.Substring(0, colon)] = s;
            }
            return result;
        }

        /// <summary>Two players: the host and one guest.</summary>
        public static List<string> ApplySplit(List<string> slotOwners, int setupSlotCount, string guestId) =>
            string.IsNullOrEmpty(guestId) ? new List<string>() : ApplySplit(slotOwners, setupSlotCount, new[] { "", guestId });

        /// <summary>
        /// Sets UCU's slot-owner list from the lance plan, for at least four slots: each slot goes to the player in its
        /// planned seat, or the host ("") when that seat is empty. seats: SplitSeats (index 0 = the host).
        /// Returns the player ids whose "ready" must be cleared (old and new owner of each changed slot, as UCU's
        /// SetSlotOwner does); empty when nothing changed.
        /// </summary>
        public static List<string> ApplySplit(List<string> slotOwners, int setupSlotCount, string[] seats)
        {
            if (slotOwners == null) throw new ArgumentNullException(nameof(slotOwners));
            var unready = new List<string>();
            if (seats == null) return unready;
            if (seats.Skip(1).All(string.IsNullOrEmpty))
            {
                // Nobody connected (the last guest dropped on the lance screen): a slot still naming them goes back to the
                // host. UCU drops a leaver from its ready list but not from slotOwners, so DEPLOY waited for them for good
                // ("Waiting for <guest>", owner, 2026-12-17, MOD7-T103). Slots already the host's are left as they are.
                for (int slot = 0; slot < slotOwners.Count; slot++)
                {
                    if (string.IsNullOrEmpty(slotOwners[slot])) continue;
                    unready.Add(slotOwners[slot]);
                    unready.Add("");
                    slotOwners[slot] = "";
                }
                return unready;
            }
            int slotCount = Math.Max(MinLanceSlots, setupSlotCount);
            Func<SlotOwner, bool> present = s => (int)s >= 1 && (int)s <= seats.Length && !string.IsNullOrEmpty(seats[(int)s - 1]);
            for (int slot = 0; slot < slotCount; slot++)
            {
                SlotOwner owner = LanceSplit.OwnerOf(slot, slotHasMech: true, seatPresent: present);
                string wanted = owner == SlotOwner.Host ? "" : seats[(int)owner - 1];
                while (slotOwners.Count <= slot) slotOwners.Add("");
                if (slotOwners[slot] == wanted) continue;
                unready.Add(slotOwners[slot]);
                unready.Add(wanted);
                slotOwners[slot] = wanted;
            }
            return unready;
        }

        /// <summary>
        /// Loading a battle save: UCU reopens co-op only if the campaign's co-op record is for this contract and this
        /// host. Otherwise (a single-player battle save, a different battle, or a save the guest made) the mod writes
        /// one, so any battle save opens a co-op session.
        /// </summary>
        public static bool NeedsCoopRecord(string recordContract, string recordHost, string contract, string hostId) =>
            !string.Equals(recordContract, contract, StringComparison.Ordinal) || !string.Equals(recordHost, hostId, StringComparison.Ordinal);

        /// <summary>The launch owners written for a battle save that had no co-op record: the host has every Mech until Player 2 joins.</summary>
        public static List<string> HostOwnsAll(string hostId, int slotCount)
        {
            var owners = new List<string>();
            for (int i = 0; i < Math.Max(MinLanceSlots, slotCount); i++) owners.Add(hostId);
            return owners;
        }

        /// <summary>The lance slots (0-based) a seat takes under the plan (none: that player spectates).</summary>
        public static List<int> SlotsOf(SlotOwner seat, int slotCount)
        {
            var slots = new List<int>();
            for (int i = 0; i < Math.Max(MinLanceSlots, slotCount); i++) if (LanceSplit.Planned(i) == seat) slots.Add(i);
            return slots;
        }

        /// <summary>What a joining player gets: "Mechs 3-4", or that they spectate until the host gives them one.</summary>
        public static string GuestGetsText(bool inBattle)
        {
            var given = Enumerable.Range(2, LanceSplit.MaxPlayers - 1).Where(p => !LanceSplit.Spectates(LanceSplit.Seat(p), MinLanceSlots)).ToList();
            if (given.Count == 0) return "they watch until you give them a slot (SEAMLESS COOP > PARTY)";
            return "they take the Mechs planned for them (" + string.Join(", ", given.Select(p => "Player " + p + ": " + SlotsText(LanceSplit.Seat(p))).ToArray()) + ")" +
                   (inBattle ? " between Mech turns" : "") + (given.Count < LanceSplit.MaxPlayers - 1 ? "; anyone with none spectates" : "");
        }

        /// <summary>Who has which Mechs under the plan, for the help: "Player 1 has Mechs 1-4; Players 2-4 spectate until given a Mech".</summary>
        public static string LanceText(int players)
        {
            players = Math.Max(1, Math.Min(LanceSplit.MaxPlayers, players));
            var parts = new List<string>();
            var watching = new List<int>();
            for (int p = 1; p <= players; p++)
            {
                if (p > 1 && LanceSplit.Spectates(LanceSplit.Seat(p), MinLanceSlots)) { watching.Add(p); continue; }
                parts.Add("Player " + p + " has Mechs " + SlotsText(LanceSplit.Seat(p)));
            }
            if (watching.Count == 1) parts.Add("Player " + watching[0] + " watches until given a slot (SEAMLESS COOP > PARTY)");
            else if (watching.Count > 1) parts.Add("Players " + (watching.Count == players - 1 && watching[0] == 2 ? "2-" + players : string.Join(", ", watching.Select(w => w.ToString()).ToArray())) + " watch until given a slot (SEAMLESS COOP > PARTY)");
            return string.Join("; ", parts.ToArray());
        }

        /// <summary>
        /// Whether a player connecting during a hosted or loaded co-op battle may join it: never the host or a banned player;
        /// someone already in the battle always may (a rejoin); anyone else while there are fewer than three others.
        /// </summary>
        public static bool CanJoinBattle(string playerId, string hostId, bool banned, bool alreadyInBattle, int connectedGuests)
        {
            if (string.IsNullOrEmpty(playerId) || banned || string.Equals(playerId, hostId, StringComparison.Ordinal)) return false;
            return alreadyInBattle || connectedGuests < LanceSplit.MaxPlayers - 1;
        }

        /// <summary>An "off" value of a launch option such as skip-intro=0 (UCU's own words: 0, false, off).</summary>
        public static bool IsOffWord(string v) => v == "0" || string.Equals(v, "false", StringComparison.OrdinalIgnoreCase) || string.Equals(v, "off", StringComparison.OrdinalIgnoreCase);

        /// <summary>The MANUAL's title, under every page (owner, 2026-12-12: "make sure the title is always 'Seamless Coop
        /// v{bucuVersion}'"): the UCU release this build is for.</summary>
        public static string ManualTitle(string version) => "Seamless Coop v" + version;

        /// <summary>The game's release from its build-label.txt: the first line, trimmed ("2.4.10-5B").</summary>
        public static string ReleaseFromLabel(string label)
        {
            if (string.IsNullOrEmpty(label)) return "";
            int end = label.IndexOfAny(new[] { '\r', '\n' });
            return (end >= 0 ? label.Substring(0, end) : label).Trim();
        }

        /// <summary>The start-up log line naming the UCU line (MOD7-T96): "UcuLine: 2.x (2.4.10-5B, Mono)" or
        /// "UcuLine: 3.x (3.0.5-1B, CoreCLR)". Mono is UCU 2.x; anything else is 3.x.</summary>
        public static string UcuLineText(bool mono, string release) =>
            "UcuLine: " + (mono ? "2.x" : "3.x") + " (" + (string.IsNullOrEmpty(release) ? "release unknown" : release) + ", " + (mono ? "Mono" : "CoreCLR") + ")";

        /// <summary>Whether a patch class marked for a UCU line (2 or 3; 0 = unmarked, both) applies to the line running.</summary>
        public static bool PatchFitsLine(int markedLine, bool is2x) => markedLine == 0 || markedLine == (is2x ? 2 : 3);

        /// <summary>
        /// The MANUAL (owner, 2026-12-12: rewritten to match the mod as it is; "teach the player from screen 1 how to use the
        /// mod"): the MANUAL tab of SEAMLESS COOP (owner, 2026-12-16, MOD7-T100: no more popups, no SKIP MANUAL), one section
        /// a page, in play order, BACK and NEXT between them; ManualTitle under every page. Mouse only.
        /// </summary>
        public static IList<(string title, string text)> InfoPages(string version)
        {
            const string b = "\u2022 ";
            return new List<(string, string)>
            {
                ("WELCOME",
                 "Campaign and Career for up to four players, on UCU's own multiplayer. The host is P1 and everyone plays in the host's company: its Mechs, MechWarriors and money. Skirmish stays as UCU has it.\n\n"
                 + "Saves stay the game's own: nothing co-op goes into them.\n\n"
                 + "This MANUAL is a tab of SEAMLESS COOP (the button in the upper-right corner); BACK and NEXT page through it."),
                ("WHAT IS ON THE SCREEN",
                 b + "On the main menu, the ship and in missions (nothing else is added to the main menu).\n"
                 + b + "One button in the upper-right corner, left of the game's own, opens SEAMLESS COOP: PARTY (who is here, who controls which Mech, invites), OPTIONS, this MANUAL and, for the host, CHEATS. The button again, CLOSE or ESC closes it.\n"
                 + b + "The chat is the game's own."),
                ("MAKE A PARTY",
                 b + "The party can form already at the main menu: the host invites from PARTY there, and friends wait. When the host loads a Campaign or Career save, hosting starts by itself and everyone waiting comes in.\n"
                 + b + "In PARTY the host presses STEAM INVITE and picks friends (or in Steam: right-click a friend > Invite to Game), or YOUR ADDRESS and gives a friend the Steam id it copies.\n"
                 + b + "The friend accepts the invite, or on their main menu picks CAMPAIGN (or CAREER) > MULTIPLAYER > DIRECT ADDRESS and types that id. They are let in by themselves.\n"
                 + b + "A friend whose host hasn't loaded a save yet keeps trying; STOP WAITING gives up."),
                ("GETTING TOGETHER",
                 b + "The host is P1. Friends are P2, P3 and P4 in the order they join, each in their own colour.\n"
                 + b + "Friends can join on the ship, on the lance screen or in the middle of a battle (they come in between Mech turns).\n"
                 + b + "A friend who drops out rejoins by themselves and keeps their seat and their Mechs.\n"
                 + b + "When the host loads another save or goes to the main menu, the party follows.\n"
                 + b + "The host can KICK a friend in PARTY."),
                ("WHO CONTROLS WHICH MECH",
                 b + "The lance has slots M1 to M4. Whichever Mech is in a slot is played by that slot's player; who picked or fitted it doesn't matter.\n"
                 + b + "Dealt by how many are here: alone, all four; two players P1 M1-M2, P2 M3-M4; three P1 M1-M2, P2 M3, P3 M4; four one each. A dropped player keeps theirs.\n"
                 + b + "The host changes it: in PARTY drag a slot onto a player (a line in their colour shows where it lands), or on the lance screen use UCU's OWNER button. In battle the Mech changes hands between Mech turns.\n"
                 + b + "A player with no slots watches."),
                ("THE MISSION",
                 b + "The host picks the contract and fills the lance, as in single player.\n"
                 + b + "Each friend with a slot presses READY in MISSION SETUP; the host's button becomes DEPLOY once all are ready.\n"
                 + b + "In battle each player moves and fires their own Mechs; the others' carry their player's colour, and a small line over their portrait says what that player is about to do (MOVE, ATTACK, PRECISION STRIKE...).\n"
                 + b + "Afterwards every Mech, with its damage, its MechWarrior and the salvage, comes home to the host's company, whoever played it."),
                ("THE SHIP",
                 b + "Everyone has every ship screen: Mech Bay and Mech Lab, Store, Barracks, Engineering, the Star Map and contracts.\n"
                 + b + "One player at a time edits a Mech or a MechWarrior: the second to open it sees it read-only, and the Mech Bay and Barracks show who has it (P2 EDITING). Parts one player is fitting can't be taken by another.\n"
                 + b + "Everyone sees the conversations, videos and events; only the host picks the answers. A friend's click on an answer marks it with a square in their colour.\n"
                 + b + "A story video ends early only when everyone watching presses ESC; a line under it says who it waits for."),
                ("SETTINGS AND CHEATS",
                 b + "Anyone may save, into their own folder. Who controls which slot lasts until the game closes.\n"
                 + b + "OPTIONS: TEXT SIZE, YOUR COLOUR, SKIP INTROS.\n"
                 + b + "CHEATS, for the host, one click each: on the ship REPAIR ALL; in battle KILL ON HIT (a switch: while on, every enemy a players' Mech hits loses its head and its pilot), WIN MISSION (the mission is won, paid in full) and RESTOCK ALL AMMO. Every player's game follows."),
            };
        }

        /// <summary>
        /// The player colours (owner, 2026-12-11): one palette in the style of the first two, bright and the same strength
        /// (each channel 40, 9F or FF). P1 starts sky blue, P2 orange, P3 purple, P4 green (the first four; owner, 2026-12-12, MOD7-T60: red reads as damage); each seat may pick
        /// another from the palette in OPTIONS > YOUR COLOUR, never one another seat has (SeatColour). Twenty (owner,
        /// 2026-12-15, MOD7-T80: "make different colors per player an option too (just start with like 20 options dont do a
        /// color wheel now)"); the first ten keep their places, so a colour picked before still means the same one.
        /// </summary>
        public static readonly string[] ColourNames = { "Blue", "Orange", "Purple", "Green", "Yellow", "Cyan", "Red", "Magenta", "Lime", "Pink",
            "Teal", "Indigo", "Violet", "Rose", "Amber", "Mint", "White", "Silver", "Peach", "Lavender" };
        public static readonly string[] ColourHex = { "409FFF", "FF9F40", "9F40FF", "40FF40", "FFFF40", "40FFFF", "FF4040", "FF40FF", "9FFF40", "FF409F",
            "40FF9F", "6F40FF", "CF40FF", "FF406F", "FFCF40", "9FFFCF", "EFEFEF", "9FAFBF", "FFBF9F", "BF9FFF" };

        /// <summary>A guest's pick of their own colour, sent to the host from anywhere (the ship or battle): "ccoop|colour|player|index".</summary>
        public static string EncodeColourPick(string playerId, int colour) =>
            SafeField(playerId) && colour >= 0 && colour < ColourHex.Length ? SyncPrefix + "colour|" + playerId + "|" + colour : null;

        /// <summary>Reads EncodeColourPick; false if it isn't one or the colour is off the palette.</summary>
        public static bool DecodeColourPick(string payload, out string playerId, out int colour)
        {
            playerId = null; colour = -1;
            const string head = SyncPrefix + "colour|";
            if (payload == null || !payload.StartsWith(head, StringComparison.Ordinal)) return false;
            string[] f = payload.Substring(head.Length).Split('|');
            if (f.Length != 2 || !SafeField(f[0]) || !int.TryParse(f[1], out colour) || colour < 0 || colour >= ColourHex.Length) return false;
            playerId = f[0];
            return true;
        }

        /// <summary>The key a seat's picked colour is kept under (and sent to the guests by): "P1".."P4".</summary>
        public static string SeatColourKey(int seat) => "P" + seat;

        /// <summary>A seat's colour: the one picked for it, else its default (P1 blue, P2 orange, P3 purple, P4 green).</summary>
        public static int SeatColour(IDictionary<string, int> picked, int seat) =>
            picked != null && picked.TryGetValue(SeatColourKey(seat), out int c) && c >= 0 && c < ColourHex.Length ? c : DefaultColour(seat - 1);

        /// <summary>The colours the other seats (1-4, not `seat`) have now.</summary>
        public static HashSet<int> OtherSeatColours(IDictionary<string, int> picked, int seat) =>
            new HashSet<int>(Enumerable.Range(1, LanceSplit.MaxPlayers).Where(s => s != seat).Select(s => SeatColour(picked, s)));

        /// <summary>The colour a player starts with: their place in the player list (host first).</summary>
        public static int DefaultColour(int playerIndex) => ((playerIndex % ColourHex.Length) + ColourHex.Length) % ColourHex.Length;

        /// <summary>Clicking a player's colour box: the next colour, skipping colours other players have, if any is free.</summary>
        public static int NextColour(int current, ICollection<int> takenByOthers)
        {
            for (int step = 1; step <= ColourHex.Length; step++)
            {
                int c = (current + step) % ColourHex.Length;
                if (takenByOthers == null || !takenByOthers.Contains(c)) return c;
            }
            return (current + 1) % ColourHex.Length;
        }

        /// <summary>A colour as red, green, blue (0-1) for the portrait border.</summary>
        public static float[] Rgb(int colour)
        {
            string h = ColourHex[DefaultColour(colour)];
            return new[] { 0, 2, 4 }.Select(i => Convert.ToInt32(h.Substring(i, 2), 16) / 255f).ToArray();
        }

        /// <summary>Popup text reads left-aligned (the game's popups centre everything).</summary>
        public static string LeftAligned(string body) => "<align=left>" + (body ?? "") + "</align>";

        // ---- The COOP menu's look: one heading colour, grey help text, rows laid out in columns (TextMeshPro tags). ----

        public const string MutedColour = "9AA4AD";

        /// <summary>Secondary text (help lines, notes): grey.</summary>
        public static string Muted(string text) => "<color=#" + MutedColour + ">" + text + "</color>";

        /// <summary>The corner player list: only in a co-op session with someone else there (or the impersonated Player 2),
        /// on the ship or in battle (not at the main menu or while loading).</summary>
        /// <remarks>Owner, 2026-12-11: the PARTY panel is always there: alone, at the main menu and in
        /// every session, so the seats, Steam ids and Mechs can always be seen. Only a loading screen hides it.
        /// inSession, inGame and players are kept for callers.</remarks>
        public static bool ShowPlayersOverlay(bool enabled, bool inSession, bool inGame, bool loading, int players) =>
            enabled && !loading;

        /// <summary>One seat of the PARTY panel: who sits there, their Steam id, and the Mechs they pilot.</summary>
        public sealed class PartySeat
        {
            /// <summary>1-4: P1 is the host.</summary>
            public int Seat;
            /// <summary>The seat's colour, an index into ColourHex.</summary>
            public int Colour;
            /// <summary>Null: an open seat.</summary>
            public string Name, SteamId;
            public bool Host, You, Away, Pretend;
            /// <summary>The Mechs they pilot, each "Mech" or "Mech (MechWarrior)".</summary>
            public IList<string> Mechs;
        }

        /// <summary>
        /// The PARTY panel (owner, 2026-12-11): always P1-P4 in order, each in its seat's colour (the badge and the "P1"),
        /// then the player's name, host/you/away, and their Steam id; under them one line per Mech they pilot, or
        /// "spectating"; an open seat says so. Rows are (colour, text): colour -1 is a line with no badge.
        /// </summary>
        /// <summary>A seat's first line in PLAYERS: "P2   Name (host, you)   Steam id", or "P3   open seat".</summary>
        public static string PartyHeader(PartySeat s)
        {
            int colour = DefaultColour(s.Colour);
            string label = "<color=#" + ColourHex[colour] + "><b>P" + s.Seat + "</b></color>";
            if (s.Name == null) return label + "   open seat";
            var tags = new List<string>();
            if (s.Host) tags.Add("host");
            if (s.You) tags.Add("you");
            if (s.Pretend) tags.Add("pretend");
            if (s.Away) tags.Add("away");
            string steam = s.Pretend || string.IsNullOrEmpty(s.SteamId) ? "" : "   Steam " + s.SteamId; // no id yet: nothing, not "unknown"
            return label + "   " + s.Name + (tags.Count > 0 ? " (" + string.Join(", ", tags.ToArray()) + ")" : "") + steam;
        }

        /// <summary>Sorts a player's Mech keys by a display order: those in it by their place, the rest after, as they came.</summary>
        public static List<string> InOrder(IList<string> keys, IList<string> order)
        {
            var list = (keys ?? new List<string>()).ToList();
            return list.Select((k, i) => (k, i)).OrderBy(p => { int at = order == null ? -1 : order.IndexOf(p.k); return at < 0 ? int.MaxValue : at; })
                       .ThenBy(p => p.i).Select(p => p.k).ToList();
        }

        /// <summary>
        /// Whether this player may drag a lance slot from one player to another in PLAYERS (owner, 2026-12-12: the host
        /// rearranges who controls which Mech; the PLAYERS slot plan decides). Only the host, onto another seat 1-4.
        /// </summary>
        public static bool MayDrag(bool host, int fromSeat, int toSeat) => host && fromSeat != toSeat && toSeat >= 1 && toSeat <= 4;

        /// <summary>
        /// PLAYERS: the lance slots (0-based) each connected seat controls, by the slot plan. A slot planned for a seat
        /// nobody is in now is listed under P1, the host, who commands it meanwhile. Every seat here gets a list, empty or not.
        /// </summary>
        public static Dictionary<int, List<int>> ContactSlots(IList<SlotOwner> plan, int lanceSize, ICollection<int> seatsHere)
        {
            var here = new HashSet<int>(seatsHere ?? new int[0]) { 1 };
            var bySeat = here.OrderBy(n => n).ToDictionary(n => n, n => new List<int>());
            for (int slot = 0; slot < Math.Max(0, lanceSize); slot++)
            {
                int seat = plan != null && slot < plan.Count ? (int)plan[slot] : 1;
                if (!here.Contains(seat)) seat = 1;
                bySeat[seat].Add(slot);
            }
            return bySeat;
        }

        /// <summary>A slot line in PLAYERS: "M1  Blackjack (Dekker)", or just "M1" when the slot is empty or not known yet.</summary>
        public static string SlotLine(int slot, string mech, string pilot) =>
            "M" + (slot + 1) + (string.IsNullOrEmpty(mech) ? "" : "  " + mech + (string.IsNullOrEmpty(pilot) ? "" : " (" + pilot + ")"));

        /// <summary>
        /// A player's colour badge (owner, 2026-12-10): a perfect square as wide as the letter M in the text beside it, in
        /// whole pixels, with a 1 px white border, then a gap of half an M before the text. It takes its own space, so it
        /// never overlaps the text or anything else. <paramref name="mWidth"/> is the M's width in pixels.
        /// </summary>
        public static int BadgeSide(float mWidth) => Math.Max(6, (int)Math.Round(mWidth));

        /// <summary>The space after a badge, before its text: half an M, at least 3 px.</summary>
        public static int BadgeGap(float mWidth) => Math.Max(3, (int)Math.Round(mWidth * 0.5f));

        /// <summary>A player in the session, as the Cooperative menu lists them.</summary>
        public sealed class SessionPlayer
        {
            public string Id, Name;
            public bool Host;
            /// <summary>Player number 1-4 (1 = host), 0 = no seat (spectates).</summary>
            public int Seat;
            public override string ToString() => Name + (Host ? " (host)" : "") + " [" + Id + "]";
        }

        /// <summary>A row of UCU's roster (CampaignRosterEntry): who has been in the session, and whether they're connected now.</summary>
        public sealed class RosterRow
        {
            public string Id, Handle;
            public bool Connected;
            public RosterRow(string id, string handle, bool connected) { Id = id; Handle = handle; Connected = connected; }
        }

        /// <summary>
        /// The players to list: the host first, then everyone connected now, in roster order, each once.
        /// UCU's roster never includes the host (CampaignSessionHost.GetRoster skips them), and also keeps players who
        /// were here before and left (not connected): those aren't listed.
        /// Host side: hostId/hostName are you. Guest side: you're in the roster; hostId may be unknown (null), then
        /// "HOST" stands in. Solo test (simulatedId set) with nobody connected: the simulated Player 2 is listed.
        /// </summary>
        public static List<SessionPlayer> SessionPlayers(string hostId, string hostName, IEnumerable<RosterRow> roster,
            string simulatedId = null, string simulatedName = null) =>
            SessionPlayers(hostId, hostName, roster, string.IsNullOrEmpty(simulatedId) ? null : new[] { (simulatedId, simulatedName) });

        /// <summary>As above, with any number of pretend players (Impersonate Player: Players 2-4), listed only when nobody is connected.</summary>
        public static List<SessionPlayer> SessionPlayers(string hostId, string hostName, IEnumerable<RosterRow> roster, IList<(string id, string name)> simulated)
        {
            var list = new List<SessionPlayer> { new SessionPlayer { Id = string.IsNullOrEmpty(hostId) ? "HOST" : hostId, Name = string.IsNullOrEmpty(hostName) ? "Host" : hostName, Host = true } };
            if (roster != null)
                foreach (RosterRow r in roster)
                    if (r != null && r.Connected && !string.IsNullOrEmpty(r.Id) && list.All(p => p.Id != r.Id))
                        list.Add(new SessionPlayer { Id = r.Id, Name = string.IsNullOrEmpty(r.Handle) ? r.Id : r.Handle });
            if (list.Count == 1 && simulated != null)
                foreach (var (id, name) in simulated)
                    if (!string.IsNullOrEmpty(id)) list.Add(new SessionPlayer { Id = id, Name = string.IsNullOrEmpty(name) ? id : name });
            return list;
        }

        /// <summary>
        /// AutoHost: whether to open the co-op session now. Only on the ship with a loaded campaign, not as a guest,
        /// not if a session is already open, not while the ship is moving (UCU refuses then), and once per loaded campaign.
        /// </summary>
        public static bool ShouldAutoHost(bool enabled, bool alreadyTriedThisCampaign, bool uiReady, bool inBattle, bool isGuest, bool hosting, bool shipMoving) =>
            enabled && !alreadyTriedThisCampaign && uiReady && !inBattle && !isGuest && !hosting && !shipMoving;

        /// <summary>A campaign this game was sent as a guest is the host's: never hosted from here, not even after a kick or
        /// a drop leaves it on screen (played 2026-12-16, MOD7-T83: a kicked guest's game started hosting its copy).</summary>
        public static bool ShouldAutoHost(bool enabled, bool alreadyTriedThisCampaign, bool uiReady, bool inBattle, bool isGuest, bool hosting, bool shipMoving, bool guestsCopy) =>
            !guestsCopy && ShouldAutoHost(enabled, alreadyTriedThisCampaign, uiReady, inBattle, isGuest, hosting, shipMoving);

        public static bool ShouldHostBeforeContract(bool enabled, bool modeOn, bool isGuest, bool hosting) =>
            enabled && modeOn && !isGuest && !hosting;

        /// <summary>A Mech another player holds in UCU's Mech Lab lock table is shown as theirs; one this player holds, or
        /// nobody, isn't (MOD7-T81).</summary>
        public static bool ShowsLock(string holder, string me) =>
            !string.IsNullOrEmpty(holder) && !string.Equals(holder, me, StringComparison.Ordinal);

        /// <summary>The Mech Bay slot's label for a Mech another player is editing: short, upper case as the game's; by
        /// seat (P1-P4) when known, else by name.</summary>
        public static string LockText(int seat, string name)
        {
            if (seat >= 1 && seat <= 4) return "P" + seat + " EDITING";
            string who = string.IsNullOrWhiteSpace(name) ? "IN USE" : name.Trim().ToUpperInvariant();
            if (who.Length > 10) who = who.Substring(0, 9) + "…";
            return who;
        }

        /// <summary>Where a player is on the ship, as PARTY shows it (MOD7-T82): the room by the game's DropshipLocation
        /// name, the Mech Lab with the Mech open, the Barracks with the MechWarrior open; "" for none (the ship's main
        /// view, a battle, an unknown room).</summary>
        public static string WhereText(string room, bool mechLab, string detail)
        {
            string name = mechLab ? "Mech Lab" : RoomName(room);
            if (name == null) return "";
            return string.IsNullOrWhiteSpace(detail) ? name : name + ": " + detail.Trim();
        }

        static string RoomName(string room)
        {
            switch (room)
            {
                case "CMD_CENTER": return "Command Center";
                case "BARRACKS": return "Barracks";
                case "ENGINEERING": return "Engineering";
                case "NAVIGATION": return "Navigation";
                case "MECH_BAY": return "Mech Bay";
                case "CPT_QUARTER": return "Captain's Quarters";
                case "CONFERENCE": return "Conference";
                case "HIRING": return "Hiring Hall";
                case "SHOP": return "Store";
                default: return null;
            }
        }

        /// <summary>A player's location, to everyone: ccoop|where|v1|player|text (both escaped).</summary>
        public static string EncodeWhere(string player, string text) =>
            SyncPrefix + "where|v1|" + Uri.EscapeDataString(player ?? "") + "|" + Uri.EscapeDataString(text ?? "");

        public static bool DecodeWhere(string payload, out string player, out string text)
        {
            player = text = null;
            const string head = SyncPrefix + "where|v1|";
            if (payload == null || !payload.StartsWith(head, StringComparison.Ordinal)) return false;
            string[] f = payload.Substring(head.Length).Split('|');
            if (f.Length != 2) return false;
            try { player = Uri.UnescapeDataString(f[0]); text = Uri.UnescapeDataString(f[1]); }
            catch { return false; }
            return player.Length > 0;
        }

        /// <summary>Why a MechWarrior can't be changed: who has them out (MOD7-T81).</summary>
        public static string PilotLockText(string holder, string callsign) =>
            (string.IsNullOrWhiteSpace(holder) ? "Another player" : holder) + " is working with " +
            (string.IsNullOrWhiteSpace(callsign) ? "this MechWarrior" : callsign) + " in the Barracks. Wait until they pick someone else or leave.";

        /// <summary>The ship requests that only check a MechWarrior out or in: no ship snapshot follows them.</summary>
        public static bool IsPilotLockOp(string op) => op == "pilot-out" || op == "pilot-in";

        /// <summary>The MechWarrior a UCU Barracks request changes ("v1;op;version;pilotId;..."; levelup, dismiss and
        /// customize; hire names a new one, so it isn't checked).</summary>
        public static bool TryReadPilotRequest(string args, out string op, out string pilotId)
        {
            op = null; pilotId = null;
            string[] f = (args ?? "").Split(';');
            if (f.Length < 4 || f[0] != "v1") return false;
            if (f[1] != "levelup" && f[1] != "dismiss" && f[1] != "customize") return false;
            try { pilotId = Uri.UnescapeDataString(f[3]); } catch { return false; }
            op = f[1];
            return pilotId.Length > 0;
        }

        /// <summary>The host's MechWarrior check-out table, to guests: ccoop|pilots|v1|id,holder;id,holder (escaped).</summary>
        public static string EncodePilotLocks(IDictionary<string, string> table) =>
            SyncPrefix + "pilots|v1|" + string.Join(";", table.OrderBy(r => r.Key, StringComparer.Ordinal)
                .Select(r => Uri.EscapeDataString(r.Key) + "," + Uri.EscapeDataString(r.Value ?? "")).ToArray());

        public static Dictionary<string, string> DecodePilotLocks(string payload)
        {
            const string head = SyncPrefix + "pilots|v1|";
            if (payload == null || !payload.StartsWith(head, StringComparison.Ordinal)) return null;
            var table = new Dictionary<string, string>(StringComparer.Ordinal);
            try
            {
                foreach (string row in payload.Substring(head.Length).Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string[] kv = row.Split(',');
                    if (kv.Length != 2) continue;
                    string id = Uri.UnescapeDataString(kv[0]), holder = Uri.UnescapeDataString(kv[1]);
                    if (id.Length > 0 && holder.Length > 0) table[id] = holder;
                }
            }
            catch { return null; }
            return table;
        }

        /// <summary>The ship camera can move to position i of a room with n positions (a flashpoint room picks one of three
        /// sets at random, so all three must have it) (MOD7-T83).</summary>
        public static bool HasCameraPosition(int i, int n, bool flashpoint, int n1, int n2) =>
            i >= 0 && i < n && (!flashpoint || (i < n1 && i < n2));

        /// <summary>One stored part may be scrapped while what is left after open Mech Labs' claims covers it (MOD7-T81).</summary>
        public static bool MayScrap(int stored, int claimed) => stored - Math.Max(0, claimed) >= 1;

        /// <summary>A message still in UCU's network form (CampaignWireText.Format: template, then each value after a
        /// U+001F), not yet put into words (MOD7-T86).</summary>
        public static bool IsWireText(string text) => text != null && text.IndexOf('\u001f') >= 0;

        public static string ScrapRefusal(string item, string claimants) =>
            item + " is in a build in an open Mech Lab" + (string.IsNullOrWhiteSpace(claimants) ? "" : " (" + claimants + ")") +
            ": it can't be scrapped until it is put back.";

        /// <summary>A Steam id typed into DIRECT ADDRESS that is this player's own: Steam never connects an account to
        /// itself, so the join can't work (MOD7-T74, played 2026-12-16: UCU logs "probe not sent").</summary>
        public static bool IsOwnSteamId(ulong typed, string mine) =>
            typed != 0 && mine != null && ulong.TryParse(mine, out ulong own) && own == typed;

        public const string OwnSteamIdTitle = "YOUR OWN STEAM ID";
        public const string OwnSteamIdText =
            "That is your own Steam id. Type your host's instead: they find it in SEAMLESS COOP > PARTY > YOUR ADDRESS, or they can send you a STEAM INVITE.";

        /// <summary>The one-PC second player's callsign (coop-second-player.txt's first line): letters, digits, space, - and _,
        /// at most 20; "Player 2" when empty.</summary>
        public static string SecondPlayerName(string line)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char c in (line ?? "").Trim())
                if (char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_') sb.Append(c);
            string s = sb.ToString().Trim();
            if (s.Length > 20) s = s.Substring(0, 20).Trim();
            return s.Length == 0 ? "Player 2" : s;
        }

        /// <summary>Its player id: fixed per name, so a rejoin is the same player, and never a real profile's GUID.</summary>
        public static string SecondPlayerId(string name) => "second-player-" + (name ?? "").Replace(' ', '-').ToLowerInvariant();

        /// <summary>A friend's ship-event request the host refuses while friends watch (GuestWatchesConversations): the
        /// choice itself. Closing the result afterwards is still theirs to do.</summary>
        public static bool RefuseGuestEventOp(bool guestWatches, string args)
        {
            if (!guestWatches || args == null) return false;
            string[] f = args.Split(';');
            return f.Length >= 2 && f[0] == "v1" && f[1] == "eventchoose";
        }

        /// <summary>
        /// The host loaded another save with a friend connected (the session survives loads): send the friend the new
        /// campaign once it is up on the ship. Not for the first campaign the session saw, not while loading or moving.
        /// </summary>
        public static bool ShouldResendCampaign(bool hosting, bool friendConnected, bool hadCampaign, bool sameCampaign, bool uiReady, bool shipMoving) =>
            hosting && friendConnected && hadCampaign && !sameCampaign && uiReady && !shipMoving;

        /// <summary>
        /// The Steam host a Join Campaign connection goes to, from UCU's game entry address ("steam:&lt;id&gt;"); 0 for a
        /// LAN or DIRECT ADDRESS host, so a later drop never rejoins some earlier Steam host instead.
        /// </summary>
        public static ulong SteamHostOf(string remoteAddress)
        {
            const string prefix = "steam:";
            string a = (remoteAddress ?? "").Trim();
            return a.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && ulong.TryParse(a.Substring(prefix.Length), out ulong id) ? id : 0UL;
        }

        /// <summary>Host: MechWarriors stay checked out only on the ship; a battle closes every Barracks page, so all are
        /// freed (MOD7-T93: a guest's check-in sent as the battle started was refused and the lock outlived the battle).</summary>
        public static bool MechWarriorsStayCheckedOut(bool onShip) => onShip;

        /// <summary>Host: a friend who joins is sent the conversation playing now, never one that already ended (MOD7-T92: UCU
        /// sent its last conversation, ended or not, and the joiner replayed all of it).</summary>
        public static bool SendStoryToJoiner(bool hasConversation, bool ended) => hasConversation && !ended;

        /// <summary>Guest: a replayed conversation with no title card is a host's crew chat (CrewChatMirrorPatch sends it
        /// as a group one). Its camera moves to the speaker are left out and the guest keeps their own view (MOD7-T89: on
        /// a view whose room isn't drawn, the speaker's camera showed a white void).</summary>
        public static bool KeepViewDuringReplay(bool replay, bool group, string header) => replay && group && string.IsNullOrEmpty(header);

        /// <summary>
        /// Guest: UCU sent this game to the main menu with a popup (CampaignSessionClient.GoToMainMenu). Rejoin the same
        /// Steam host by itself when the connection dropped ("CONNECTION LOST": the link failed, or the host's game closed
        /// or restarted), a mid-battle rejoin failed, or the host ended the session ("CAMPAIGN CLOSED": their MAIN MENU;
        /// owner, 2026-12-16, MOD7-T91: the friend comes back when the host hosts again, as after a crash); never after
        /// being removed (kicked or banned) or when this game couldn't load the campaign (rejoining would fail the same way).
        /// </summary>
        public static bool ShouldAutoRejoin(string title, ulong knownSteamHost, bool enabled, bool leaving) =>
            ShouldAutoRejoin(title, knownSteamHost, null, enabled, leaving);

        /// <summary>The same for a host joined by address (DIRECT ADDRESS or the Local Network list, MOD7-T77).</summary>
        public static bool ShouldAutoRejoin(string title, ulong knownSteamHost, string knownAddress, bool enabled, bool leaving) =>
            enabled && !leaving && (knownSteamHost != 0 || !string.IsNullOrWhiteSpace(knownAddress)) && (title == "CONNECTION LOST" || title == "REJOIN FAILED" || title == "CAMPAIGN CLOSED");

        /// <summary>The address to rejoin a host found in UCU's Local Network list (MOD7-T77): its first local address (the
        /// one UCU's DirectConnectionStrategy connects a list join to), else its remote one, with the port
        /// ("192.168.1.5:16052"); null with neither or no port.</summary>
        public static string RejoinAddress(string remote, string local, int port)
        {
            string host = !string.IsNullOrWhiteSpace(local) ? local.Trim() : !string.IsNullOrWhiteSpace(remote) ? remote.Trim() : null;
            if (host == null || port <= 0 || port > 65535) return null;
            // An IPv6 address has colons, which UCU's GameBrowser.TryParseAddress reads as no port: bare, on its default port only.
            if (host.IndexOf(':') >= 0) return port == 16052 ? host : null;
            return host + ":" + port;
        }

        /// <summary>
        /// GuestCanSave: UCU refused a save only because the game is networked (GameInstance.CanSave: IsMultiplayer and not
        /// the campaign host). A Campaign or Career game loaded on this PC may always be saved into this PC's own save folder,
        /// with the game's own rules for when (start of a Mech's turn, no events): as the guest, while joining, after the
        /// connection dropped, or while hosting in a state UCU doesn't count as "campaign host". Multiplayer skirmish (no
        /// campaign loaded) stays unsaveable, as in UCU.
        /// </summary>
        public static bool MaySaveLocally(bool enabled, bool isMultiplayer, bool campaignLoaded, bool alreadySaving) =>
            enabled && isMultiplayer && campaignLoaded && !alreadySaving;

        /// <summary>The players list keeps a place of its own on each kind of screen (their layouts differ).</summary>
        public static string OverlayScreenKey(bool inBattle, bool onShip, bool lanceScreen = false) =>
            inBattle ? "Battle" : lanceScreen ? "Lance" : onShip ? "Ship" : "Menu";

        /// <summary>The PLAYERS' text sizes in percent of the game's (owner, 2026-12-12: SETTINGS > TEXT SIZE).</summary>
        public static readonly int[] TextSizeSteps = { 85, 100, 115, 130 };

        /// <summary>The text size step nearest a percent: its index.</summary>
        public static int NearestTextSizeStep(int percent)
        {
            int best = 0;
            for (int i = 1; i < TextSizeSteps.Length; i++)
                if (Math.Abs(TextSizeSteps[i] - percent) < Math.Abs(TextSizeSteps[best] - percent)) best = i;
            return best;
        }

        /// <summary>The corner button's icon (owner, 2026-12-15, MOD7-T68: "make up a custom Icon, not the ones I sent you"): a
        /// lance of four, four diamond pips inside a hexagon ring. Coverage 0 to 1 of pixel (x, y) of a size x size icon, top
        /// row first, 4x4 samples a pixel so its edges are smooth; drawn white, tinted like the game's own icon it replaces.</summary>
        public static float CoopMarkCoverage(int x, int y, int size)
        {
            if (size <= 0 || x < 0 || y < 0 || x >= size || y >= size) return 0f;
            int hit = 0;
            for (int sy = 0; sy < 4; sy++)
                for (int sx = 0; sx < 4; sx++)
                {
                    double u = ((x + (sx + 0.5) / 4.0) / size) * 2 - 1, v = ((y + (sy + 0.5) / 4.0) / size) * 2 - 1;
                    if (InCoopMark(u, v)) hit++;
                }
            return hit / 16f;
        }

        /// <summary>The icon's shape in -1..1 (v down): a pointy-top hexagon ring and four diamonds in a square.</summary>
        static bool InCoopMark(double u, double v)
        {
            double au = Math.Abs(u), av = Math.Abs(v);
            double hex = Math.Max(au, au * 0.5 + av * 0.8660254) / 0.8660254; // 1 on a hexagon of circumradius 1
            if (hex >= 0.80 && hex <= 0.97) return true;
            const double c = 0.27, r = 0.20;
            return Math.Abs(au - c) + Math.Abs(av - c) <= r;
        }

        /// <summary>The window's tabs down its left side, like the game's Settings (owner, 2026-12-15, MOD7-T68: "a Party menu and a
        /// options/cheat menu ... needs to have a tabbed interface, copy the UI that the Settings page has with the side bars"):
        /// PARTY, OPTIONS, MANUAL (MOD7-T100), and CHEATS for the host on the ship or in battle.</summary>
        public static string[] MenuTabs(bool host, bool inGame) =>
            host && inGame ? new[] { "PARTY", "OPTIONS", "MANUAL", "CHEATS" } : new[] { "PARTY", "OPTIONS", "MANUAL" };

        /// <summary>The MANUAL tab's page after BACK (-1) or NEXT (+1): never before page 1 or past the last.</summary>
        public static int ManualStep(int page, int step, int pages) => pages <= 0 ? 0 : Math.Max(0, Math.Min(pages - 1, page + step));

        /// <summary>The MANUAL page shown after a tab click (owner, 2026-12-16, MOD7-T100: "if you click away from MANUAL tab
        /// and back on it it restarts at page 1"): picking MANUAL from another tab starts at page 1; anything else keeps it.</summary>
        public static int ManualPageAfterTab(string from, string to, int page) => to == "MANUAL" && from != "MANUAL" ? 0 : page;

        /// <summary>A tab that is no longer offered (CHEATS once a guest, or at the main menu) falls back to PARTY.</summary>
        public static string ShownTab(string wanted, string[] tabs) =>
            tabs != null && Array.IndexOf(tabs, wanted) >= 0 ? wanted : tabs != null && tabs.Length > 0 ? tabs[0] : "PARTY";

        /// <summary>A button's place on screen (GUI pixels, y down).</summary>
        public struct Box
        {
            public float X, Y, W, H;
            public Box(float x, float y, float w, float h) { X = x; Y = y; W = w; H = h; }
            public float Right => X + W;
            public float Bottom => Y + H;
            public float CentreY => Y + H / 2f;
            public override string ToString() => X + "," + Y + " " + W + "x" + H;
        }

        /// <summary>
        /// The game's own buttons in the upper-right corner of the screen (owner, 2026-12-15, MOD7-T68: "the one button to the
        /// left of the two other buttons, same size same transparency"): of the visible buttons, the ones in the top 15% and
        /// right 25% of the screen and no bigger than a tenth of its height, the row of the one furthest right (centres
        /// within half its height), left to right. Empty when there are none.
        /// </summary>
        public static List<Box> CornerRow(IList<Box> buttons, float screenW, float screenH)
        {
            var row = new List<Box>();
            if (buttons == null || screenW <= 0 || screenH <= 0) return row;
            var corner = new List<Box>();
            foreach (Box b in buttons)
                if (b.W >= 4 && b.H >= 4 && b.H <= screenH * 0.1f && b.W <= screenW * 0.15f && b.Y >= -1 && b.Y < screenH * 0.15f &&
                    b.Right <= screenW + 1 && b.Right > screenW * 0.75f) corner.Add(b);
            if (corner.Count == 0) return row;
            Box right = corner[0];
            foreach (Box b in corner) if (b.Right > right.Right + 0.5f || (Math.Abs(b.Right - right.Right) <= 0.5f && b.Y < right.Y)) right = b;
            foreach (Box b in corner) if (Math.Abs(b.CentreY - right.CentreY) <= right.H / 2f) row.Add(b);
            row.Sort((a, b) => a.X.CompareTo(b.X));
            return row;
        }

        /// <summary>The corner button's place: left of the row's first button, the row's own gap between them (a sixth of a
        /// button with only one), the size of the row's smallest button (the one it copies), centred on the row.</summary>
        public static Box LeftOfRow(IList<Box> row)
        {
            if (row == null || row.Count == 0) return new Box(0, 0, 0, 0);
            Box first = row[0], model = row[0];
            foreach (Box b in row) if (b.W * b.H < model.W * model.H) model = b;
            float gap = -1;
            for (int i = 1; i < row.Count; i++)
            {
                float g = row[i].X - row[i - 1].Right;
                if (g >= 0 && (gap < 0 || g < gap)) gap = g;
            }
            if (gap < 0) gap = Math.Max(2f, model.W / 6f);
            return new Box(first.X - gap - model.W, first.CentreY - model.H / 2f, model.W, model.H);
        }

        /// <summary>
        /// The corner button's place moved left past anything solid in the way (on the ship the FUNDS readout sits right
        /// against the menu button): each overlapping box on the button's line pushes it to that box's left, the same
        /// gutter apart. Boxes not level with it (below or above the line) are ignored.
        /// </summary>
        public static Box PastObstacles(Box target, float gutter, IList<Box> obstacles)
        {
            if (obstacles == null) return target;
            for (int pass = 0; pass < 16; pass++)
            {
                bool moved = false;
                foreach (Box o in obstacles)
                {
                    bool level = o.Y < target.Bottom - 1 && o.Bottom > target.Y + 1;
                    if (level && o.X < target.Right - 1 && o.Right > target.X + 1) { target = new Box(o.X - gutter - target.W, target.Y, target.W, target.H); moved = true; }
                }
                if (!moved) break;
            }
            return target;
        }

        /// <summary>The drawn button beside a panel in the corner (the main menu's profile): the CornerFallback size, left of
        /// the panel by a third of that, centred on it.</summary>
        public static Box LeftOfPanel(Box panel, float screenH)
        {
            float side = Math.Max(24f, (float)Math.Round(screenH * 0.036f));
            return new Box(panel.X - side / 3f - side, panel.CentreY - side / 2f, side, side);
        }

        /// <summary>No game buttons in the corner: the button sits in the corner itself, 3.6% of the screen's
        /// height square, 4 px in.</summary>
        public static Box CornerFallback(float screenW, float screenH)
        {
            float side = Math.Max(24f, (float)Math.Round(screenH * 0.036f));
            return new Box(screenW - side - 4, 4, side, side);
        }

        /// <summary>
        /// What a player is preparing with their selected Mech, from the game's selection state (owner, 2026-12-15, MOD7-T71;
        /// 2026-12-16, MOD7-T85: "instead of 'PREP' lets just call them 'MOVE', 'SPRINT', 'ATTACK', 'PRECISION STRIKE',
        /// 'VIGILANCE', etc; simplified and if need be font scaled down so that the total width is equal to or lesser pixels
        /// than the mech pilots portrait"): the action's whole name in capitals. action is the game's own name for an
        /// ability's button ("Artillery Strike" = "ARTILLERY STRIKE"). Null for a state that plans nothing (no Mech picked yet).
        /// </summary>
        public static string IntentText(string selectionState, string action = null)
        {
            switch (selectionState)
            {
                case "SelectionStateMove": case "SelectionStateShadowMove": return "MOVE";
                case "SelectionStateMoveBackward": return "REVERSE";
                case "SelectionStateSprint": return "SPRINT";
                case "SelectionStateJump": return "JUMP";
                case "SelectionStateFire": case "SelectionStateFireMulti": return "ATTACK";
                case "SelectionStateMoraleAttack": return "PRECISION STRIKE";
                case "SelectionStateConfirmMorale": return "VIGILANCE";
                case "SelectionStateSensorLock": return "SENSOR LOCK";
                case "SelectionStateActiveProbe": return "ACTIVE PROBE";
                case "SelectionStateCoolantVent": return "COOLANT VENT";
                case "SelectionStateDoneWithMech": return "BRACE";
                case "SelectionStateEject": return "EJECT";
                case "SelectionStateAbilityInstant":
                case "SelectionStateMWTargetSingleAlly": case "SelectionStateMWTargetSingleEnemy":
                case "SelectionStateCommandInstant": case "SelectionStateCommandSpawnTarget":
                case "SelectionStateCommandTargetSingleAlly": case "SelectionStateCommandTargetSingleEnemy":
                case "SelectionStateCommandTargetSinglePoint": case "SelectionStateCommandTargetTwoPoints":
                    return ActionWords(action);
                default: return null;
            }
        }

        /// <summary>A button's name in capitals, cleaned of markup and the message separator, at most 24 letters; null if none.</summary>
        static string ActionWords(string action)
        {
            if (string.IsNullOrEmpty(action)) return null;
            var sb = new System.Text.StringBuilder();
            bool tag = false;
            foreach (char c in action)
            {
                if (c == '<') { tag = true; continue; }
                if (c == '>') { tag = false; continue; }
                if (tag || c == '|' || char.IsControl(c)) continue;
                sb.Append(c);
            }
            string name = string.Join(" ", sb.ToString().Split((char[])null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
            if (name.Length == 0) return null;
            return name.Length > 24 ? name.Substring(0, 24).TrimEnd() : name;
        }

        // ---- What a player is aiming at (owner, 2026-12-16, MOD7-T85: "like the moving dot for other players mechs you can also
        // draw a pulsing aim icon at the enemy a player is targeting in the Attack or Precision Strike phase so you know what
        // other players are planning"; "self targets should also be drawn on themselves with the same effect that their
        // self-use uses, the difference is other players see these effects in their team color")

        /// <summary>Whom a selection state's action lands on: "target" (the combatant the player has picked: an attack,
        /// Precision Strike, Sensor Lock, a single-target ability), "self" (the Mech itself: Brace, Vigilance, Coolant Vent,
        /// Eject, an instant ability), or null (a move, a spot on the ground, or nothing).</summary>
        public static string TargetOf(string selectionState)
        {
            switch (selectionState)
            {
                case "SelectionStateFire": case "SelectionStateFireMulti": case "SelectionStateMoraleAttack":
                case "SelectionStateSensorLock": case "SelectionStateActiveProbe":
                case "SelectionStateMWTargetSingleAlly": case "SelectionStateMWTargetSingleEnemy":
                case "SelectionStateCommandTargetSingleAlly": case "SelectionStateCommandTargetSingleEnemy":
                    return "target";
                case "SelectionStateDoneWithMech": case "SelectionStateConfirmMorale": case "SelectionStateCoolantVent":
                case "SelectionStateEject": case "SelectionStateAbilityInstant": case "SelectionStateCommandInstant":
                    return "self";
                default: return null;
            }
        }

        /// <summary>A player's target for one Mech: "ccoop|target|player|mech|combatant"; an empty combatant clears it.</summary>
        public static string EncodeTarget(string playerId, string actorGuid, string targetGuid)
        {
            if (!SafeField(playerId) || !SafeField(actorGuid) || (targetGuid ?? "").IndexOf('|') >= 0 || (targetGuid ?? "").Length > 128) return null;
            return SyncPrefix + "target|" + playerId + "|" + actorGuid + "|" + (targetGuid ?? "");
        }

        /// <summary>Reads EncodeTarget: { player, mech, combatant } (combatant "" clears), or null if it isn't one.</summary>
        public static string[] DecodeTarget(string payload)
        {
            const string head = SyncPrefix + "target|";
            if (payload == null || !payload.StartsWith(head, StringComparison.Ordinal)) return null;
            string[] f = payload.Substring(head.Length).Split('|');
            if (f.Length != 3 || !SafeField(f[0]) || !SafeField(f[1]) || f[2].Length > 128) return null;
            return f;
        }

        /// <summary>The aim marker's shape, a pixel of a size x size image (y down): fill 0..1 (a ring and four ticks pointing
        /// in) and outline 0..1 (the same shape grown, for its black edge; the fill sits on it).</summary>
        public static void AimMarkCoverage(int x, int y, int size, out float fill, out float outline)
        {
            fill = outline = 0f;
            if (size <= 0 || x < 0 || y < 0 || x >= size || y >= size) return;
            int f = 0, o = 0;
            for (int sy = 0; sy < 4; sy++)
                for (int sx = 0; sx < 4; sx++)
                {
                    double u = ((x + (sx + 0.5) / 4.0) / size) * 2 - 1, v = ((y + (sy + 0.5) / 4.0) / size) * 2 - 1;
                    if (InAimMark(u, v, 0)) f++;
                    if (InAimMark(u, v, 0.07)) o++;
                }
            fill = f / 16f; outline = o / 16f;
        }

        static bool InAimMark(double u, double v, double grow)
        {
            double r = Math.Sqrt(u * u + v * v), au = Math.Abs(u), av = Math.Abs(v);
            if (r >= 0.58 - grow && r <= 0.72 + grow) return true; // the ring
            double half = 0.05 + grow, from = 0.34 - grow, to = 0.88 + grow;
            return (au <= half && av >= from && av <= to) || (av <= half && au >= from && au <= to); // the ticks
        }

        /// <summary>A player's intent for one Mech, sent to the host and from the host to everyone: "ccoop|intent|player|mech|text";
        /// an empty text clears it.</summary>
        public static string EncodeIntent(string playerId, string actorGuid, string text)
        {
            if (!SafeField(playerId) || !SafeField(actorGuid) || (text ?? "").IndexOf('|') >= 0) return null;
            return SyncPrefix + "intent|" + playerId + "|" + actorGuid + "|" + (text ?? "");
        }

        /// <summary>Reads EncodeIntent: { player, mech, text } (text "" clears), or null if it isn't one.</summary>
        public static string[] DecodeIntent(string payload)
        {
            const string head = SyncPrefix + "intent|";
            if (payload == null || !payload.StartsWith(head, StringComparison.Ordinal)) return null;
            string[] f = payload.Substring(head.Length).Split('|');
            if (f.Length != 3 || !SafeField(f[0]) || !SafeField(f[1]) || f[2].Length > 64) return null;
            return f;
        }

        static bool SafeField(string s) => !string.IsNullOrEmpty(s) && s.Length <= 128 && s.IndexOf('|') < 0;

        // ---- Where a player is about to move (owner, 2026-12-15, MOD7-T78: "if another player is on move or sprint and they
        // are selecting a place, highlight that place with an outline in their color so people can share where they plan to move")

        /// <summary>Whether this player may still plan with a Mech (owner, 2026-12-16, MOD7-T85: "when my mechs are used and I
        /// cant do anything the move icon in my color still appears ... there are no movement dots when a mechs turn is
        /// over"): theirs, not yet done this round, and its phase. Otherwise no movement reticle, label, dot or marker.</summary>
        public static bool CanPlanWith(bool mine, bool activatedThisRound, bool availableThisPhase) =>
            mine && !activatedThisRound && availableThisPhase;

        /// <summary>The selection states that pick a spot to move to (ShadowMove, an ability's move, is a SelectionStateMove
        /// and is labelled MOVE by IntentText, so it shares its spot too).</summary>
        public static bool PicksASpot(string selectionState) =>
            selectionState == "SelectionStateMove" || selectionState == "SelectionStateShadowMove" || selectionState == "SelectionStateSprint" ||
            selectionState == "SelectionStateJump" || selectionState == "SelectionStateMoveBackward";

        /// <summary>A player's chosen spot for one Mech: "ccoop|aim|player|mech|x|y|z|facing" (world metres, degrees);
        /// with no spot, "ccoop|aim|player|mech|" clears it.</summary>
        public static string EncodeAim(string playerId, string actorGuid, float[] spot)
        {
            if (!SafeField(playerId) || !SafeField(actorGuid)) return null;
            string head = SyncPrefix + "aim|" + playerId + "|" + actorGuid + "|";
            if (spot == null) return head;
            if (spot.Length != 4 || spot.Any(f => float.IsNaN(f) || float.IsInfinity(f))) return null;
            return head + string.Join("|", spot.Select(f => f.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)).ToArray());
        }

        /// <summary>Reads EncodeAim: player, mech and the spot (null spot: cleared); false if it isn't one.</summary>
        public static bool DecodeAim(string payload, out string playerId, out string actorGuid, out float[] spot)
        {
            playerId = actorGuid = null; spot = null;
            const string head = SyncPrefix + "aim|";
            if (payload == null || !payload.StartsWith(head, StringComparison.Ordinal)) return false;
            string[] f = payload.Substring(head.Length).Split('|');
            if (f.Length < 3 || !SafeField(f[0]) || !SafeField(f[1])) return false;
            playerId = f[0]; actorGuid = f[1];
            if (f.Length == 3 && f[2].Length == 0) return true;
            if (f.Length != 6) return false;
            spot = new float[4];
            for (int i = 0; i < 4; i++)
                if (!float.TryParse(f[2 + i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out spot[i])
                    || float.IsNaN(spot[i]) || float.IsInfinity(spot[i]) || Math.Abs(spot[i]) > 100000f) return false;
            return true;
        }

        /// <summary>Send the spot again: it moved half a metre or turned 10 degrees, at most ~7 a second; or every 5 s while it stands.</summary>
        public static bool ShouldSendAim(float metresMoved, float degreesTurned, float secondsSinceSent) =>
            secondsSinceSent >= 5f || (secondsSinceSent >= 0.15f && (metresMoved >= 0.5f || Math.Abs(degreesTurned) >= 10f));

        /// <summary>The connected guests to put on UCU's ready list when GuestsAlwaysReady is on (MOD7-T12): every one not
        /// on it yet; empty ids are skipped. Off, the default (owner, 2026-12-12), adds nobody: UCU's own ready check, each
        /// friend with a slot clicks READY and the host's button becomes DEPLOY.</summary>
        public static List<string> ReadyToAdd(ICollection<string> ready, IList<string> clientIds, bool alwaysReady)
        {
            var add = new List<string>();
            if (!alwaysReady || clientIds == null) return add;
            foreach (string id in clientIds)
                if (!string.IsNullOrEmpty(id) && (ready == null || !ready.Contains(id)) && !add.Contains(id)) add.Add(id);
            return add;
        }

        /// <summary>The note shown while the guest rejoins by itself.</summary>
        public static string RejoiningText(int waitSeconds) =>
            "Your game rejoins the host by itself" +
            (waitSeconds > 0 ? ", trying for up to " + (waitSeconds >= 120 ? waitSeconds / 60 + " minutes" : waitSeconds + " seconds") : "") +
            ". Press Continue and stay on Join Campaign; leave it to stop.";

        /// <summary>After REPAIR ALL.</summary>
        public static string RepairedText(int mechs) =>
            mechs == 1 ? "1 Mech repaired." : mechs + " Mechs repaired.";

        /// <summary>AutoAcceptJoins: a join request from a friend is let in unless that player is banned.</summary>
        public static bool ShouldAutoAccept(bool enabled, string playerId, bool banned) =>
            enabled && !string.IsNullOrEmpty(playerId) && !banned;

        /// <summary>
        /// HostedBattlesAreCoop: a contract launched while hosting with nobody connected starts as a co-op battle (so a
        /// friend can join mid-battle). UCU already does this when a guest is connected. Not while Impersonate Player is on.
        /// </summary>
        public static bool HostedBattleIsCoop(bool enabled, bool hosting, int connectedGuests, bool impersonating) =>
            enabled && hosting && connectedGuests == 0 && !impersonating;

        /// <summary>
        /// Who may win the mission (escape hatch). In a real co-op battle only the host: the host's game decides the
        /// campaign and brings the guest back with the results; a guest ending only their own game would break lockstep.
        /// Single player and the solo test: you.
        /// </summary>
        public static bool CanWinMission(bool coopBattle, bool isHost) => !coopBattle || isHost;

        /// <summary>Players in the earlier list who aren't in the new one.</summary>
        public static List<string> Left(ICollection<string> before, ICollection<string> now) =>
            (before ?? new string[0]).Where(id => !string.IsNullOrEmpty(id) && (now == null || !now.Contains(id))).Distinct().ToList();

        /// <summary>What the host is told when a friend leaves (UCU gives their Mechs to the host in battle).</summary>
        public static string LeftText(string name, bool inBattle) =>
            (string.IsNullOrEmpty(name) ? "A player" : name) + " has left." +
            (inBattle ? " You control their Mechs; if they rejoin they get them back between Mech turns." : "");

        /// <summary>The friend's message while their game waits for a host who hasn't loaded a save yet. A typed address
        /// that doesn't answer may also be wrong or blocked (MOD7-T76: a port not forwarded must not read as "not hosting yet").</summary>
        public static string WaitingText(int waitSeconds, bool address = false) =>
            (address
                ? "The host doesn't answer yet. They may still be at their main menu, or the address is wrong or their port isn't open to you (forwarded, or a VPN both of you are on). "
                : "The host isn't hosting yet (still at their main menu?). ") +
            "Your game keeps trying for " + (waitSeconds >= 120 ? waitSeconds / 60 + " minutes" : waitSeconds + " seconds") +
            " and joins as soon as they load a save. Leave Join Campaign to stop.";

        /// <summary>Messages this mod sends the guest over UCU's campaign channel start with this (UCU ignores unknown ones).</summary>
        public const string SyncPrefix = "ccoop|";

        /// <summary>The host's colours for the guest: "ccoop|colours|v1|id:colour,id:colour" (ids with ':' or ',' are skipped).</summary>
        public static string EncodeColours(IDictionary<string, int> colours) =>
            SyncPrefix + "colours|v1|" + string.Join(",", (colours ?? new Dictionary<string, int>())
                .Where(c => !string.IsNullOrEmpty(c.Key) && c.Key.IndexOfAny(new[] { ':', ',', '|' }) < 0)
                .OrderBy(c => c.Key, StringComparer.Ordinal)
                .Select(c => c.Key + ":" + DefaultColour(c.Value)).ToArray());

        /// <summary>The colours in a colours message, or null if it isn't one. Bad entries are skipped.</summary>
        public static Dictionary<string, int> DecodeColours(string payload)
        {
            const string head = SyncPrefix + "colours|v1|";
            if (payload == null || !payload.StartsWith(head, StringComparison.Ordinal)) return null;
            var result = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (string entry in payload.Substring(head.Length).Split(','))
            {
                int colon = entry.LastIndexOf(':');
                if (colon <= 0 || !int.TryParse(entry.Substring(colon + 1), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int c)) continue;
                if (c < 0 || c >= ColourHex.Length) continue;
                result[entry.Substring(0, colon)] = c;
            }
            return result;
        }

        /// <summary>
        /// The lance slots (1-based, first four, or more if planned) a role gets under the current plan, for text:
        /// "1-2", "3-4", "1, 3", or "none".
        /// </summary>
        public static string SlotsText(SlotOwner who, int slots = MinLanceSlots)
        {
            var mine = new List<int>();
            for (int i = 0; i < slots; i++) if (LanceSplit.Planned(i) == who) mine.Add(i + 1);
            if (mine.Count == 0) return "none";
            bool run = mine.Count > 1 && mine[mine.Count - 1] - mine[0] == mine.Count - 1;
            return run ? mine[0] + "-" + mine[mine.Count - 1] : string.Join(", ", mine.Select(m => m.ToString()).ToArray());
        }

        /// <summary>
        /// The players in seat order (the host, then Players 2-4; anyone with no seat last), numbering them with seatOf.
        /// </summary>
        public static List<SessionPlayer> InSeatOrder(List<SessionPlayer> players, Func<string, int> seatOf)
        {
            if (players == null) return new List<SessionPlayer>();
            foreach (SessionPlayer p in players) p.Seat = p.Host ? 1 : seatOf == null ? 0 : seatOf(p.Id);
            return players.Select((p, i) => (p, i)).OrderBy(x => x.p.Seat == 0 ? int.MaxValue : x.p.Seat).ThenBy(x => x.i).Select(x => x.p).ToList();
        }

        /// <summary>
        /// In battle (host, once a second): who a lance Mech should belong to under the plan, or null to leave it.
        /// The planned seat's player if they're connected, else the host. A Mech whose owner has disconnected is left
        /// alone: UCU and its rejoin wait decide those, and give it back when they return.
        /// </summary>
        public static string BattleOwnerFor(string occupantOfPlannedSeat, bool occupantConnected, string hostId, string current, bool currentConnected)
        {
            if (string.IsNullOrEmpty(hostId)) return null;
            bool currentIsHost = string.Equals(current, hostId, StringComparison.Ordinal);
            if (!string.IsNullOrEmpty(current) && !currentIsHost && !currentConnected) return null;
            string want = !string.IsNullOrEmpty(occupantOfPlannedSeat) && occupantConnected ? occupantOfPlannedSeat : hostId;
            return string.Equals(want, current, StringComparison.Ordinal) ? null : want;
        }

        /// <summary>
        /// The lance split by how many players are here (MOD7-T13, owner 2026-12-12: "on a 2 player game P1 gets M1, M2 and
        /// P2 gets M3, M4; on four player every Mech is assigned to one player"): the lance in blocks, in seat order, the
        /// host first; when the Mechs don't divide evenly the lower seats get one more (three players: 1-2, 3, 4).
        /// </summary>
        public static SlotOwner[] CountPlan(IList<int> seatsHere, int slots = MinLanceSlots)
        {
            var order = (seatsHere ?? new int[0]).Where(s => s >= 1 && s <= LanceSplit.MaxPlayers).Distinct().OrderBy(s => s).ToList();
            if (!order.Contains(1)) order.Insert(0, 1);
            var plan = new SlotOwner[Math.Max(slots, LanceSplit.Plan.Length)];
            for (int i = 0; i < plan.Length; i++) plan[i] = SlotOwner.Host;
            int n = order.Count, each = slots / n, extra = slots % n, at = 0;
            for (int k = 0; k < n; k++)
                for (int j = 0; j < each + (k < extra ? 1 : 0) && at < slots; j++) plan[at++] = LanceSplit.Seat(order[k]);
            return plan;
        }

        /// <summary>The plan as text: "Player 1 Mechs 1-2, Player 2 3-4, Player 3 none, Player 4 none".</summary>
        public static string PlanText() =>
            string.Join(", ", Enumerable.Range(1, LanceSplit.MaxPlayers).Select(p => "Player " + p + (p == 1 ? " Mechs " : " ") + SlotsText(LanceSplit.Seat(p))).ToArray());

        /// <summary>The host's lance plan for the guests: "ccoop|plan|v1|HHG34..." (H = Player 1, G = Player 2, 3, 4).</summary>
        public static string EncodePlan(SlotOwner[] plan) => SyncPrefix + "plan|v1|" + PlanLetters(plan);

        /// <summary>The plan as one letter per slot: H = Player 1 (host), G = Player 2, 3, 4.</summary>
        public static string PlanLetters(SlotOwner[] plan) =>
            new string((plan ?? LanceSplit.DefaultPlan()).Select(o => o == SlotOwner.Player3 ? '3' : o == SlotOwner.Player4 ? '4' : o == SlotOwner.Guest ? 'G' : 'H').ToArray());

        /// <summary>The plan in a plan message, or null if it isn't one.</summary>
        public static SlotOwner[] DecodePlan(string payload)
        {
            const string head = SyncPrefix + "plan|v1|";
            if (payload == null || !payload.StartsWith(head, StringComparison.Ordinal)) return null;
            var plan = LanceSplit.DefaultPlan();
            string rest = payload.Substring(head.Length);
            for (int i = 0; i < plan.Length && i < rest.Length; i++)
                if (rest[i] == 'H') plan[i] = SlotOwner.Host;
                else if (rest[i] == 'G') plan[i] = SlotOwner.Guest;
                else if (rest[i] == '3') plan[i] = SlotOwner.Player3;
                else if (rest[i] == '4') plan[i] = SlotOwner.Player4;
            return plan;
        }

        /// <summary>
        /// Whether a conversation starting on the host is sent to the guest as a story conversation: UCU sends group
        /// (story) conversations; the mod adds one-on-one crew chats (MirrorCrewChats).
        /// </summary>
        public static bool MirrorAsStory(bool isGroup, bool mirrorCrewChats) => isGroup || mirrorCrewChats;

        /// <summary>
        /// What the company looks like on the ship, for telling each player what the other changed. Mechs by GUID
        /// (name and a loadout signature), pilots by GUID (callsign and a skills/injury signature), storage by item name.
        /// </summary>
        public sealed class ShipState
        {
            public readonly Dictionary<string, (string name, string loadout)> Mechs = new Dictionary<string, (string, string)>(StringComparer.Ordinal);
            public readonly Dictionary<string, (string callsign, string skills)> Pilots = new Dictionary<string, (string, string)>(StringComparer.Ordinal);
            public readonly Dictionary<string, int> Items = new Dictionary<string, int>(StringComparer.Ordinal);
        }

        /// <summary>
        /// One line per change between two looks at the ship, said as "who did it" ("GunGreenEyes hired Medusa.").
        /// Storage lines are left out when a Mech was refit (a refit moves items in and out of storage), and at most
        /// a few items are named.
        /// </summary>
        public static List<string> DescribeChanges(ShipState before, ShipState after, string who)
        {
            var lines = new List<string>();
            if (before == null || after == null) return lines;
            who = string.IsNullOrEmpty(who) ? "Your partner" : who;
            bool refit = false;
            foreach (var m in after.Mechs)
            {
                if (!before.Mechs.TryGetValue(m.Key, out var old)) lines.Add(who + " added " + m.Value.name + " to the Mech bay.");
                else if (old.loadout != m.Value.loadout) { lines.Add(who + " refit " + m.Value.name + "."); refit = true; }
                else if (old.name != m.Value.name) lines.Add(who + " renamed " + old.name + " to " + m.Value.name + ".");
            }
            foreach (var m in before.Mechs)
                if (!after.Mechs.ContainsKey(m.Key)) lines.Add(who + " removed " + m.Value.name + " from the Mech bay.");
            foreach (var p in after.Pilots)
            {
                if (!before.Pilots.TryGetValue(p.Key, out var old)) lines.Add(who + " hired " + p.Value.callsign + ".");
                else if (old.skills != p.Value.skills) lines.Add(who + " trained " + p.Value.callsign + ".");
                else if (old.callsign != p.Value.callsign) lines.Add(who + " renamed " + old.callsign + " to " + p.Value.callsign + ".");
            }
            foreach (var p in before.Pilots)
                if (!after.Pilots.ContainsKey(p.Key)) lines.Add(who + " dismissed " + p.Value.callsign + ".");
            if (!refit)
            {
                var gained = new List<string>();
                var lost = new List<string>();
                foreach (string item in after.Items.Keys.Union(before.Items.Keys).OrderBy(k => k, StringComparer.Ordinal))
                {
                    int was = before.Items.TryGetValue(item, out int b) ? b : 0, now = after.Items.TryGetValue(item, out int a) ? a : 0;
                    if (now > was) gained.Add((now - was) + "x " + item);
                    else if (now < was) lost.Add((was - now) + "x " + item);
                }
                if (gained.Count > 0) lines.Add(who + " added to storage: " + Few(gained) + ".");
                if (lost.Count > 0) lines.Add(who + " took from storage: " + Few(lost) + ".");
            }
            return lines;
        }

        static string Few(List<string> items) =>
            string.Join(", ", items.Take(4).ToArray()) + (items.Count > 4 ? " and " + (items.Count - 4) + " more" : "");

        /// <summary>
        /// Who made the change the watcher just saw, from the credits for it: (player id, name) of whoever's request made
        /// it (MOD7-T103). Host: a change made while handling a guest's request has that guest's credit; any other change
        /// is the host's own (no credits, fallback null). Guest: the credits the host sent since the last change seen;
        /// none = the host made it (fallback = the host's name). Credits for yourself are dropped; null = it was you
        /// (or nobody to name): say nothing. Several players in one look are named together ("Gun and Medusa").
        /// </summary>
        public static string ChangedBy(IEnumerable<KeyValuePair<string, string>> credits, string myId, string fallback)
        {
            var list = (credits ?? Enumerable.Empty<KeyValuePair<string, string>>()).ToList();
            if (list.Count == 0) return string.IsNullOrEmpty(fallback) ? null : fallback;
            string[] names = list.Where(c => !string.Equals(c.Key ?? "", myId ?? "", StringComparison.Ordinal))
                .Select(c => string.IsNullOrEmpty(c.Value) ? (string.IsNullOrEmpty(c.Key) ? "Another player" : c.Key) : c.Value)
                .Distinct(StringComparer.Ordinal).ToArray();
            return names.Length == 0 ? null : string.Join(" and ", names);
        }

        /// <summary>
        /// Guest: who a change came from when the host sent no credit for it: the host, unless this game sent a request
        /// in the last few seconds (a host on an older build sends no credits: the change is taken to be yours). Null = say nothing.
        /// </summary>
        public static string GuestFallback(double secondsSinceOwnRequest, string hostName) =>
            secondsSinceOwnRequest >= 0 && secondsSinceOwnRequest < 5 ? null : (string.IsNullOrEmpty(hostName) ? "The host" : hostName);

        /// <summary>Guest: how long a credit from the host waits for the change it names to show in a snapshot.</summary>
        public const double ChangeCreditSeconds = 10;

        /// <summary>Host, to every guest, after a guest's request changed the company: ccoop|by|v1|playerId|name (both escaped).</summary>
        public static string EncodeChangedBy(string playerId, string name) =>
            SyncPrefix + "by|v1|" + Uri.EscapeDataString(playerId ?? "") + "|" + Uri.EscapeDataString(name ?? "");

        /// <summary>(player id, name) from EncodeChangedBy; false if it isn't one.</summary>
        public static bool DecodeChangedBy(string payload, out string playerId, out string name)
        {
            playerId = name = null;
            const string head = SyncPrefix + "by|v1|";
            if (payload == null || !payload.StartsWith(head, StringComparison.Ordinal)) return false;
            string[] f = payload.Substring(head.Length).Split('|');
            if (f.Length != 2) return false;
            try { playerId = Uri.UnescapeDataString(f[0]); name = Uri.UnescapeDataString(f[1]); }
            catch { return false; }
            return playerId.Length > 0 || name.Length > 0;
        }

        /// <summary>The host went to the main menu with the team connected: "ccoop|status|v1|menu".</summary>
        public const string HostAtMenuMessage = SyncPrefix + "status|v1|menu";

        /// <summary>What the team is told while the host is at the main menu.</summary>
        public const string HostAtMenuText =
            "The host is at the main menu choosing the next game. Stay here: you're still in the team, and your game follows as soon as they load a Campaign or Career save or start a new one.";

        /// <summary>
        /// Host: whether to tell the team it's at the main menu now: hosting with someone connected, no campaign loaded
        /// (not mid-load), and not told yet since the last campaign was up.
        /// </summary>
        public static bool ShouldTellHostAtMenu(bool hosting, int connected, bool campaignLoaded, bool loading, bool alreadyTold) =>
            hosting && connected > 0 && !campaignLoaded && !loading && !alreadyTold;

        /// <summary>The host's hello to a guest who connects: its mod version and player id.</summary>
        public static string EncodeHello(string modVersion, string hostId) => SyncPrefix + "hello|v1|" + modVersion + "|" + hostId;

        /// <summary>The host's name and Steam id for the guests' PARTY panel (MOD7-T6, played 2026-12-12: a guest that joined
        /// by address showed P1 as "Host", Steam unknown). Its own message, so an older guest just ignores it. '|' can't
        /// be in either: a name's bars become '/'.</summary>
        public static string EncodeHost(string name, string steamId) =>
            SyncPrefix + "host|v1|" + (name ?? "").Replace('|', '/') + "|" + (steamId ?? "").Replace('|', '/');

        /// <summary>(name, steamId) from EncodeHost, or null if it isn't one; an empty part is null.</summary>
        public static string[] DecodeHost(string payload)
        {
            const string head = SyncPrefix + "host|v1|";
            if (payload == null || !payload.StartsWith(head, StringComparison.Ordinal)) return null;
            string[] parts = payload.Substring(head.Length).Split('|');
            string name = parts.Length > 0 && parts[0].Trim().Length > 0 ? parts[0].Trim() : null;
            string steam = parts.Length > 1 && parts[1].Trim().Length > 0 ? parts[1].Trim() : null;
            return new[] { name, steam };
        }

        /// <summary>(version, hostId) from a hello, or null if it isn't one. The id may be empty.</summary>
        public static string[] DecodeHello(string payload)
        {
            const string head = SyncPrefix + "hello|v1|";
            if (payload == null || !payload.StartsWith(head, StringComparison.Ordinal)) return null;
            string rest = payload.Substring(head.Length);
            int bar = rest.IndexOf('|');
            return bar < 0 ? new[] { rest, "" } : new[] { rest.Substring(0, bar), rest.Substring(bar + 1) };
        }

        /// <summary>The version the host and guest compare (hello): the build and the UCU release, "v118 (2.4.10-5B)" (the
        /// release alone matched across every build made for one UCU release); "v2.4.10-5B" when version.csv is missing.
        /// '|' can't be in it.</summary>
        public static string CoopVersionLabel(string release, string versionTxtFirstLine)
        {
            string build = (versionTxtFirstLine ?? "").Trim().Replace('|', '/');
            string ucu = (release ?? "").Replace('|', '/');
            return build.Length == 0 ? "v" + ucu : build + " (" + ucu + ")";
        }

        /// <summary>The guest's warning when the host runs another version of this mod (null when they match).</summary>
        public static string VersionMismatchText(string hostVersion, string myVersion) =>
            string.IsNullOrEmpty(hostVersion) || string.Equals(hostVersion, myVersion, StringComparison.Ordinal) ? null
            : "The host has Seamless Coop " + hostVersion + " and you have " + (string.IsNullOrEmpty(myVersion) ? "another version" : myVersion) +
              ". Install the same version on both PCs, or battles may not stay in step.";

        /// <summary>One installed BattletechUCU mod: its short name ("BattleMechs", or a Mech model folder "CAB-IS-CivilWar"), version, and imported Mechs (count and a fingerprint of their files; 0 and "" for none).</summary>
        public sealed class ModEntry
        {
            public string Name = "", Version = "", Hash = "";
            public int Mechs;
        }

        /// <summary>The host's installed mods, sent to a guest who connects: "ccoop|mods|v1|Name:version:mechs:hash;...".</summary>
        public static string EncodeModSet(IEnumerable<ModEntry> mods) =>
            SyncPrefix + "mods|v1|" + string.Join(";", mods.OrderBy(m => m.Name, StringComparer.Ordinal)
                .Select(m => Clean(m.Name) + ":" + Clean(m.Version) + ":" + m.Mechs + ":" + Clean(m.Hash)).ToArray());

        static string Clean(string s) => (s ?? "").Replace(":", "").Replace(";", "").Replace("|", "");

        /// <summary>The mods in a mods message, or null if it isn't one. Bad entries are skipped.</summary>
        public static List<ModEntry> DecodeModSet(string payload)
        {
            const string head = SyncPrefix + "mods|v1|";
            if (payload == null || !payload.StartsWith(head, StringComparison.Ordinal)) return null;
            var list = new List<ModEntry>();
            foreach (string item in payload.Substring(head.Length).Split(';'))
            {
                string[] f = item.Split(':');
                if (f.Length != 4 || f[0].Length == 0 || !int.TryParse(f[2], out int mechs)) continue;
                list.Add(new ModEntry { Name = f[0], Version = f[1], Mechs = mechs, Hash = f[3] });
            }
            return list;
        }

        /// <summary>
        /// The guest's warning when its BattletechUCU mods or imported Mechs differ from the host's (null when they match):
        /// one line per difference, then what to do. A Mech, weapon or part the guest doesn't have can hang the guest's game.
        /// </summary>
        public static string ModSetMismatchText(IList<ModEntry> host, IList<ModEntry> mine)
        {
            if (host == null || mine == null) return null;
            var lines = new List<string>();
            // One entry a name: two folders of one mod (a leftover versioned copy) would otherwise throw and lose the warning.
            host = host.Where(m => m?.Name != null).GroupBy(m => m.Name, StringComparer.Ordinal).Select(g => g.First()).ToList();
            mine = mine.Where(m => m?.Name != null).GroupBy(m => m.Name, StringComparer.Ordinal).Select(g => g.First()).ToList();
            var have = mine.ToDictionary(m => m.Name, StringComparer.Ordinal);
            var theirs = host.ToDictionary(m => m.Name, StringComparer.Ordinal);
            foreach (ModEntry h in host.OrderBy(m => m.Name, StringComparer.Ordinal))
            {
                if (!have.TryGetValue(h.Name, out ModEntry m))
                {
                    lines.Add("- " + h.Name + (IsModelFolder(h.Name) ? " (Mech models)" : "") + ": the host has it, you don't.");
                    continue;
                }
                if (h.Version != m.Version) lines.Add("- " + h.Name + ": the host has " + h.Version + ", you have " + m.Version + ".");
                if (h.Mechs != m.Mechs || h.Hash != m.Hash)
                    lines.Add("- " + h.Name + ": the host has " + MechCount(h.Mechs) + " imported, you have " + MechCount(m.Mechs) +
                              (h.Mechs == m.Mechs ? " (different files)." : "."));
            }
            foreach (ModEntry m in mine.OrderBy(x => x.Name, StringComparer.Ordinal))
                if (!theirs.ContainsKey(m.Name) && !IsModelFolder(m.Name)) lines.Add("- " + m.Name + ": you have it, the host doesn't."); // extra models do no harm
            if (lines.Count == 0) return null;
            return "Your mods don't match the host's. Your game can hang when it loads one of the host's Mechs, weapons or parts that you don't have:\n" +
                   string.Join("\n", lines.ToArray()) +
                   "\n\nInstall the same mods as the host. For imported Mechs, copy the host's BattleMechs\\imported folder into the same folder on your PC; " +
                   "Mech model folders (CAB-...) come from BattletechModders on GitHub. Then restart the game.";
        }

        /// <summary>
        /// A BattletechUCU mod's name from its game folder, the Mods.BattletechUCU. prefix already taken off: the folder is
        /// named by the mod and the UCU release (owner, 2026-12-11: "BattleMechs.2.4.6-5B"); an older install has no release.
        /// </summary>
        /// <summary>Two Local Network announcements are the same game (MOD7-T56: one arrives per network adapter): the same
        /// host player, port and creation time. A missing host id never matches.</summary>
        public static bool SameLanGame(string hostA, int portA, DateTime createdA, string hostB, int portB, DateTime createdB) =>
            !string.IsNullOrEmpty(hostA) && hostA == hostB && portA == portB && createdA == createdB;

        public static string ModFolderName(string folder)
        {
            if (string.IsNullOrEmpty(folder)) return folder ?? "";
            var m = System.Text.RegularExpressions.Regex.Match(folder, @"^(.+?)\.\d+\.\d+\.\d+-\w+$");
            return m.Success ? m.Groups[1].Value : folder;
        }

        /// <summary>A Community Asset Bundle folder in Mods (the imported Mechs' models), as the mod check lists it.</summary>
        public static bool IsModelFolder(string name) => name != null && name.StartsWith("CAB-", StringComparison.OrdinalIgnoreCase);

        static string MechCount(int n) => n == 0 ? "no Mechs" : n == 1 ? "1 Mech" : n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " Mechs";

        /// <summary>Told to a friend who accepts an invite from inside a campaign (UCU ignores it there).</summary>
        /// <summary>The popup when a Steam invite is accepted while in a game: JOIN goes to the main menu and joins by itself.</summary>
        public const string JoinInviteTitle = "JOIN YOUR FRIEND?";

        public static string JoinInviteText(bool alreadyAGuest, bool inBattle) =>
            "You accepted a Steam invite. To join, your game goes to the main menu and joins your friend from there, by itself.\n\n" +
            (alreadyAGuest
                ? "You leave the co-op game you're in now (its host keeps playing)."
                : "Your own campaign closes: anything since your last save " + (inBattle ? "(including this battle) " : "") + "is lost. Choose NOT NOW and save first if you want to keep it, then accept the invite again.");

        /// <summary>Fallback if going to the main menu fails: do it by hand.</summary>
        public static string InviteIgnoredText(bool alreadyAGuest) =>
            alreadyAGuest
                ? "You accepted an invite, but you're already in someone's co-op game. Leave it first (Esc > Quit to main menu), then accept the invite again."
                : "You accepted an invite, but you're in your own campaign. Go to the main menu (Esc > Quit to main menu, no need to save), then accept the invite again from Steam.";

        /// <summary>INVITE FRIEND when Steam's overlay isn't available (the game wasn't started through Steam, or the
        /// overlay is off): the mod opens the friends list in Steam instead.</summary>
        public const string InviteWithoutOverlayText =
            "Steam's in-game overlay isn't available, so its invite list can't open here. Your friends list is open in Steam: "
            + "right-click your friend > Invite to Game. (Start the game through Steam, with the Steam overlay on, and INVITE FRIEND opens the list in the game.)";

        /// <summary>The chat line in a battle the host plays alone: it can still be joined.</summary>
        /// <param name="dealtByCount">SplitByPlayers: the first friend to join is dealt CountPlan's share for two players
        /// (Mechs 3-4) at once, whatever the plan says while the host is alone (all P1), so the line says that.</param>
        public static string JoinableLine(bool dealtByCount = false) =>
            "Co-op: a friend can join this battle (in Steam, right-click them > Invite to Game); " +
            (dealtByCount ? FirstJoinerGetsText() : GuestGetsText(true)) + ". SEAMLESS COOP > PARTY (the button upper right) shows who controls what.";

        static string FirstJoinerGetsText()
        {
            SlotOwner[] plan = CountPlan(new[] { 1, 2 });
            var mine = Enumerable.Range(0, plan.Length).Where(i => plan[i] == LanceSplit.Seat(2)).Select(i => i + 1).ToList();
            if (mine.Count == 0) return "they watch until you give them a slot (SEAMLESS COOP > PARTY)";
            bool run = mine.Count > 1 && mine[mine.Count - 1] - mine[0] == mine.Count - 1;
            return "they take Mechs " + (run ? mine[0] + "-" + mine[mine.Count - 1] : string.Join(", ", mine.Select(m => m.ToString()).ToArray())) + " between Mech turns";
        }

        public enum LobbyStep { Nothing, Open, HandOver, Close }

        /// <summary>
        /// InviteFromMainMenu: the Steam lobby the mod opens at the main menu so Invite to Game works before a save is
        /// loaded. Opened at the main menu (no campaign, no battle, not hosting, not a guest). Kept while a campaign loads
        /// (the auto-host session takes over the same lobby, so invites already sent stay valid), handed over once hosting.
        /// Closed for anything else: joining someone as a guest, a skirmish battle, or a campaign without AutoHost.
        /// </summary>
        public static LobbyStep MenuLobby(bool open, bool campaignLoaded, bool inBattle, bool hosting, bool isGuest, bool autoHost)
        {
            bool atMenu = !campaignLoaded && !inBattle && !hosting && !isGuest;
            if (!open) return atMenu ? LobbyStep.Open : LobbyStep.Nothing;
            if (atMenu) return LobbyStep.Nothing;
            if (isGuest) return LobbyStep.Close;
            if (hosting) return LobbyStep.HandOver;
            if (campaignLoaded && autoHost) return LobbyStep.Nothing; // loading: auto-host is about to open the session
            return LobbyStep.Close;
        }

        /// <summary>What the host is told when a friend connects.</summary>
        public static string ConnectedText(string name, bool inBattle) =>
            (string.IsNullOrEmpty(name) ? "A player" : name) + " has connected." +
            " " + Capital(GuestGetsText(inBattle)) + ". Change who controls what in SEAMLESS COOP > PARTY.";

        static string Capital(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        /// <summary>Guest: whether to keep retrying a Steam host who isn't hosting yet (they're still at their main menu).</summary>
        public static bool KeepWaitingForHost(DateTime since, DateTime now, int waitSeconds) =>
            waitSeconds > 0 && since != default(DateTime) && now >= since && (now - since).TotalSeconds < waitSeconds;

        /// <summary>
        /// Everything UCU lets the host grant a guest on the ship (BattleTech.Network.CampaignPermission): MechBay 0x1,
        /// Starmap 0x2, Store 0x4, Engineering 0x8, Mechwarriors 0x10, Contracts 0x20, FullControl 0x40, Decisions 0x100.
        /// Never Host (0x80): UCU keeps that for the host's own game.
        /// </summary>
        public const int GuestShipGrant = 0x1 | 0x2 | 0x4 | 0x8 | 0x10 | 0x20 | 0x40 | 0x100;

        /// <summary>A negotiated share at the top of its slider (the game stores them as 0..1).</summary>
        public const float MaxShare = 1f;

        /// <summary>Why Player 2's conversation choice isn't taken.</summary>
        public const string WatchConversationText = "The host makes the choices in conversations; you're watching.";

        /// <summary>A guest's answer click in a conversation or ship event (MOD7-T87): it marks their pick for everyone.</summary>
        public const string PickMarkedText = "Your pick is marked for everyone; the host makes the choice.";

        /// <summary>
        /// A player's pick in a conversation ("talk") or ship event ("event"), MOD7-T87 (owner: "conversations to be led by
        /// the host but put a color square next to the speaking option that the player 2 or 3 or 4 chooses"):
        /// <c>ccoop|pick|v1|player|kind|index|label</c>; index -1 takes the pick back.
        /// </summary>
        public static string EncodePick(string player, string kind, int index, string label) =>
            SyncPrefix + "pick|v1|" + Uri.EscapeDataString(player ?? "") + "|" + Uri.EscapeDataString(kind ?? "") + "|" +
            index.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + Uri.EscapeDataString(label ?? "");

        public static bool DecodePick(string payload, out string player, out string kind, out int index, out string label)
        {
            player = kind = label = null; index = -1;
            const string head = SyncPrefix + "pick|v1|";
            if (payload == null || !payload.StartsWith(head, StringComparison.Ordinal)) return false;
            string[] f = payload.Substring(head.Length).Split('|');
            if (f.Length != 4) return false;
            try
            {
                player = Uri.UnescapeDataString(f[0]); kind = Uri.UnescapeDataString(f[1]); label = Uri.UnescapeDataString(f[3]);
                if (!int.TryParse(f[2], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out index)) return false;
            }
            catch { return false; }
            return player.Length > 0 && (kind == "talk" || kind == "event");
        }

        /// <summary>
        /// Which shown answer a pick marks (MOD7-T87): the answer with the pick's words, else the one at its index (a
        /// screen may word it slightly differently); -1 when neither is shown. labels: the answers shown now, in order.
        /// </summary>
        /// <summary>Whether a pick belongs to the answers shown now (MOD7-T103): one with words only when an answer with
        /// those words is shown. A pick that arrived after its question had moved on here was stamped with the next question
        /// and marked whatever answer sat at its index; now it waits for its words, and goes if they never show.</summary>
        public static bool PickFitsShown(IList<string> labels, string label)
        {
            if (labels == null || labels.Count == 0) return false;
            string want = PlainAnswer(label);
            return want.Length == 0 || labels.Any(l => PlainAnswer(l) == want);
        }

        public static int PickedAnswer(IList<string> labels, int index, string label)
        {
            if (labels == null || index < 0) return -1;
            string want = PlainAnswer(label);
            if (want.Length > 0)
                for (int i = 0; i < labels.Count; i++)
                    if (PlainAnswer(labels[i]) == want) return i;
            return index < labels.Count ? index : -1;
        }

        /// <summary>
        /// A story video skips only when everyone watching it skips (MOD7-T88, owner 2026-12-16: "skipping FMV, it should be
        /// a unanimous choice"): <c>ccoop|skip|v1|player|video|state</c>, state watch (playing, resent every few seconds),
        /// skip (pressed ESC) or done (it ended here).
        /// </summary>
        public static string EncodeSkip(string player, string video, string state) =>
            SyncPrefix + "skip|v1|" + Uri.EscapeDataString(player ?? "") + "|" + Uri.EscapeDataString(video ?? "") + "|" + (state ?? "");

        public static bool DecodeSkip(string payload, out string player, out string video, out string state)
        {
            player = video = state = null;
            const string head = SyncPrefix + "skip|v1|";
            if (payload == null || !payload.StartsWith(head, StringComparison.Ordinal)) return false;
            string[] f = payload.Substring(head.Length).Split('|');
            if (f.Length != 3) return false;
            try { player = Uri.UnescapeDataString(f[0]); video = Uri.UnescapeDataString(f[1]); }
            catch { return false; }
            state = f[2];
            return player.Length > 0 && video.Length > 0 && (state == "watch" || state == "skip" || state == "done");
        }

        /// <summary>The video ends early: everyone still watching it has pressed skip (one watcher alone skips at once).</summary>
        public static bool SkipNow(ICollection<string> watching, ICollection<string> skipping) =>
            watching != null && skipping != null && watching.Count > 0 && watching.All(skipping.Contains);

        /// <summary>The line over a video while a skip is wanted: who is ready and who it waits for, by seat (P1-P4).</summary>
        public static string SkipText(IEnumerable<int> ready, IEnumerable<int> waiting)
        {
            string Seats(IEnumerable<int> s) => string.Join(", ", s.OrderBy(n => n).Select(n => "P" + n).ToArray());
            string w = Seats(waiting ?? Enumerable.Empty<int>());
            return "SKIP (ESC): " + Seats(ready ?? Enumerable.Empty<int>()) + " READY" + (w.Length > 0 ? " · WAITING FOR " + w : "");
        }

        /// <summary>An answer's words without markup, case or extra spaces, for comparing screens.</summary>
        public static string PlainAnswer(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var sb = new System.Text.StringBuilder(text.Length);
            bool tag = false, space = false;
            foreach (char c in text)
            {
                if (c == '<') { tag = true; continue; }
                if (tag) { if (c == '>') tag = false; continue; }
                if (char.IsWhiteSpace(c)) { space = sb.Length > 0; continue; }
                if (space) { sb.Append(' '); space = false; }
                sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString();
        }

        /// <summary>Whether a guest's current grant (UCU's flags) lacks anything of the full ship grant.</summary>
        public static bool NeedsGuestGrant(int current) => (current & GuestShipGrant) != GuestShipGrant;

        /// <summary>The request kind the guest sends for ship actions UCU keeps for the host (expenditure, alliances, heraldry).</summary>
        public const string ShipRequestKind = "CCoop";

        /// <summary>UCU's FullControl flag: what a guest needs for the mod's ship requests.</summary>
        public const int FullControlFlag = 0x40;

        /// <summary>Whether a guest with these UCU flags may send the mod's ship requests.</summary>
        public static bool MayUseShipRequests(int flags) => (flags & FullControlFlag) != 0;

        /// <summary>
        /// A guest's ship request as UCU's request payload carries it: "op;field;field", every part escaped so it holds no
        /// '|' (UCU splits its payload on it) and no ';'.
        /// </summary>
        public static string EncodeShipRequest(string op, params string[] fields) =>
            string.Join(";", new[] { op }.Concat(fields ?? new string[0]).Select(f => Uri.EscapeDataString(f ?? "")).ToArray());

        /// <summary>Reads EncodeShipRequest's text back; false for empty or malformed text.</summary>
        public static bool TryDecodeShipRequest(string args, out string op, out string[] fields)
        {
            op = null;
            fields = new string[0];
            if (string.IsNullOrEmpty(args)) return false;
            try
            {
                string[] parts = args.Split(';').Select(Uri.UnescapeDataString).ToArray();
                if (parts[0].Length == 0) return false;
                op = parts[0];
                fields = parts.Skip(1).ToArray();
                return true;
            }
            catch (UriFormatException) { return false; }
        }

    }
}
