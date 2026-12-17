using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BattleTech;
using BattleTech.Network;
using BattleTech.Network.Client;
using BattleTech.Network.Server;
using BattleTech.UI;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

using Mods.BattletechUCU.Shared;

namespace Mods.BattletechUCU.Coop.Patches
{
    /// <summary>
    /// Everyone takes part in conversations (MOD7-T87, owner 2026-12-16: "conversations to be led by the host but put a
    /// color square next to the speaking option that the player 2 or 3 or 4 chooses so that everyone participates in
    /// conversations"). The host still answers (GuestConversationClickPatch, GuestEventChoicePatch); a guest's click on an
    /// answer, in a conversation or a ship event, is their pick: it goes to everyone as <c>ccoop|pick|</c> (the host
    /// relays), and every screen shows a small square in that player's colour at the right end of the answer, in seat
    /// order. One pick per player, a new click moves it; the picks go when the question does (another set of answers, or
    /// none, on this screen).
    /// </summary>
    internal static class ConversationPicks
    {
        sealed class Pick { internal string Player, Kind, Label; internal int Index; internal string Question; internal float At; }

        static readonly ConcurrentQueue<Pick> Inbox = new ConcurrentQueue<Pick>();
        static readonly Dictionary<string, Pick> Picks = new Dictionary<string, Pick>(StringComparer.Ordinal);
        static readonly Dictionary<Component, List<Image>> Squares = new Dictionary<Component, List<Image>>();
        static readonly FieldInfo EventOptions = AccessTools.Field(typeof(SGEventPanel), "optionsList");
        internal static readonly FieldInfo EventIndex = AccessTools.Field(typeof(SGEventOption), "cmp14Index");
        static object _session;
        static float _next;
        static bool _failed, _reported;

        /// <summary>Any thread: a pick from the network.</summary>
        internal static bool Receive(string payload)
        {
            if (!CoopRules.DecodePick(payload, out string player, out string kind, out int index, out string label)) return false;
            Inbox.Enqueue(new Pick { Player = player, Kind = kind, Index = index, Label = label });
            return true;
        }

        /// <summary>This guest picked an answer: marked here at once and sent to everyone.</summary>
        internal static void Mine(string kind, int index, string label)
        {
            string me = CoopMenu.LocalId;
            if (string.IsNullOrEmpty(me)) return;
            Picks[me] = new Pick { Kind = kind, Index = index, Label = label, At = Time.unscaledTime };
            PlayerIntents.SendToEveryone(CoopRules.EncodePick(me, kind, index, label));
            _next = 0f;
            Log.Info("conversation picks: picked answer " + (index + 1) + " in a " + (kind == "talk" ? "conversation" : "ship event"));
        }

        /// <summary>Every frame (Invite.Tick).</summary>
        internal static void Tick(GameInstance game)
        {
            if (_failed) return;
            try
            {
                bool hosting = CampaignSessionHost.Active != null;
                object session = hosting ? (object)CampaignSessionHost.Active : CampaignSessionClient.Current;
                if (!ReferenceEquals(session, _session)) { Picks.Clear(); _session = session; }
                while (Inbox.TryDequeue(out Pick p))
                {
                    string player = p.Player;
                    if (player == CoopMenu.LocalId) continue;
                    p.At = Time.unscaledTime;
                    if (p.Index < 0) Picks.Remove(player); else Picks[player] = p;
                    if (hosting) PlayerIntents.SendToEveryone(CoopRules.EncodePick(player, p.Kind, p.Index, p.Label)); // relay
                    _next = 0f;
                }
                if (Time.unscaledTime < _next) return;
                _next = Time.unscaledTime + 0.25f;
                if (session == null || game?.Simulation == null || game.Combat != null) { Picks.Clear(); HideAll(); return; }
                Draw();
            }
            catch (Exception e) { _failed = true; HideAll(); Log.Error("conversation picks failed and are off for this session", e); }
        }

        /// <summary>The answers shown now: a conversation's (SGDialogOption, by its index) or a ship event's (the panel's list).</summary>
        static List<KeyValuePair<Component, string>> Shown(string kind)
        {
            var shown = new List<KeyValuePair<Component, string>>();
            if (kind == "talk")
            {
                foreach (SGDialogOption o in UnityEngine.Object.FindObjectsByType<SGDialogOption>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                             .OrderBy(o => o.Index))
                    shown.Add(new KeyValuePair<Component, string>(o, o.CMP1ResponseLabel));
                return shown;
            }
            SGEventPanel panel = UnityEngine.Object.FindFirstObjectByType<SGEventPanel>(FindObjectsInactive.Exclude);
            if (panel != null && EventOptions?.GetValue(panel) is List<SGEventOption> options)
                foreach (SGEventOption o in options)
                    if (o != null && o.isActiveAndEnabled) shown.Add(new KeyValuePair<Component, string>(o, o.CMP14Text));
            return shown;
        }

        static void Draw()
        {
            var marks = new Dictionary<Component, List<Color>>();
            foreach (string kind in new[] { "talk", "event" })
            {
                List<KeyValuePair<Component, string>> shown = Shown(kind);
                string question = string.Join("\n", shown.Select(s => CoopRules.PlainAnswer(s.Value)).ToArray());
                var labels = shown.Select(s => s.Value).ToList();
                // Seat order, so the squares keep their places as picks come and go.
                foreach (var pick in Picks.Where(p => p.Value.Kind == kind).OrderBy(p => Seats.NumberOf(p.Key)).ToList())
                {
                    Pick p = pick.Value;
                    if (p.Question == null)
                    {
                        // A pick waits up to 10 s for its question to show here (the host's screen leads the replay): until
                        // an answer with its words is shown, never the next question's answer at the same place.
                        if (!CoopRules.PickFitsShown(labels, p.Label)) { if (Time.unscaledTime - p.At > 10f) Picks.Remove(pick.Key); continue; }
                        p.Question = question;
                    }
                    else if (p.Question != question) { Picks.Remove(pick.Key); continue; } // the question moved on
                    int at = CoopRules.PickedAnswer(labels, p.Index, p.Label);
                    if (at < 0) continue;
                    int seat = Seats.NumberOf(pick.Key);
                    float[] rgb = CoopRules.Rgb(CoopMenu.ColourOf(pick.Key, Math.Max(0, seat - 1)));
                    Component answer = shown[at].Key;
                    if (!marks.TryGetValue(answer, out List<Color> colours)) marks[answer] = colours = new List<Color>();
                    colours.Add(new Color(rgb[0], rgb[1], rgb[2], 1f));
                }
            }
            foreach (Component gone in Squares.Keys.Where(k => k == null).ToList()) Squares.Remove(gone);
            foreach (var entry in Squares) if (!marks.ContainsKey(entry.Key)) Show(entry.Key, null);
            foreach (var mark in marks) Show(mark.Key, mark.Value);
        }

        static void HideAll()
        {
            foreach (var entry in Squares) if (entry.Key != null) Show(entry.Key, null);
        }

        /// <summary>How far in from the answer's right end the squares start: clear of the game's "&gt;" arrow there (a
        /// conversation answer's is about two squares wide, played 2026-12-16); an event answer has none.</summary>
        static float ArrowRoom(RectTransform box, float size) =>
            box != null && box.GetComponent<SGDialogOption>() != null ? size * 2.4f : size * 0.35f;

        /// <summary>The answer's squares: one per colour, right to left from just inside its right end, the rest hidden.</summary>
        static void Show(Component answer, List<Color> colours)
        {
            int count = colours?.Count ?? 0;
            Squares.TryGetValue(answer, out List<Image> squares);
            if (squares == null)
            {
                if (count == 0) return;
                Squares[answer] = squares = new List<Image>();
            }
            var box = answer.transform as RectTransform;
            float size = box == null ? 16f : Mathf.Clamp(box.rect.height * 0.42f, 10f, 26f), gap = size * 0.35f;
            while (squares.Count < count)
            {
                var go = new GameObject("SeamlessCoopPick", typeof(RectTransform));
                var rt = (RectTransform)go.transform;
                rt.SetParent(answer.transform, false);
                rt.anchorMin = rt.anchorMax = new Vector2(1f, 0.5f);
                rt.pivot = new Vector2(1f, 0.5f);
                go.AddComponent<LayoutElement>().ignoreLayout = true; // the answer's layout group would squeeze it to nothing
                var image = go.AddComponent<Image>();
                image.raycastTarget = false; // the answer stays clickable
                var edge = go.AddComponent<Outline>(); // black edge, as the mod's labels have
                edge.effectColor = Color.black;
                edge.effectDistance = new Vector2(1.5f, -1.5f);
                squares.Add(image);
                if (!_reported)
                {
                    _reported = true;
                    Log.Info("conversation picks: answers show each player's pick as a square in their colour (" + answer.name +
                             " " + (box == null ? "no rect" : box.rect.size.ToString()) + ", square " + size + " px)");
                }
            }
            for (int i = 0; i < squares.Count; i++)
            {
                Image square = squares[i];
                if (square == null) continue;
                bool on = i < count;
                if (square.gameObject.activeSelf != on) square.gameObject.SetActive(on);
                if (!on) continue;
                var rt = (RectTransform)square.transform;
                rt.sizeDelta = new Vector2(size, size);
                rt.anchoredPosition = new Vector2(-ArrowRoom(box, size) - i * (size + gap), 0f);
                rt.SetAsLastSibling(); // over the button's own art
                square.color = colours[i];
            }
        }
    }

    /// <summary>
    /// A guest's click on a ship event's answer is their pick (MOD7-T87), not a request the host would refuse: marked for
    /// everyone, with a short note. The host's own clicks, and a guest's with GuestWatchesConversations off, go to UCU.
    /// </summary>
    [HarmonyPatch(typeof(SGEventOption), "OnClicked")]
    internal static class GuestEventPickPatch
    {
        static DateTime _toldAt = DateTime.MinValue;

        static bool Prefix(SGEventOption __instance)
        {
            try
            {
                if (!CoopCore.Settings.GuestWatchesConversations || !CampaignPermissions.IsClient || __instance.CMP14RemoteClick == null) return true;
                int index = ConversationPicks.EventIndex?.GetValue(__instance) is int i ? i : -1;
                if (index < 0) return true;
                ConversationPicks.Mine("event", index, __instance.CMP14Text);
                DateTime now = DateTime.UtcNow;
                if ((now - _toldAt).TotalSeconds > 4)
                {
                    _toldAt = now;
                    GuestConversationClickPatch.Toast?.Invoke(null, new object[] { CoopRules.PickMarkedText, new object[0] });
                }
                return false;
            }
            catch (Exception e) { Log.Error("event pick failed; UCU takes the click", e); return true; }
        }
    }
}
