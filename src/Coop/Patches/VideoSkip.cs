using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using BattleTech;
using BattleTech.Network;
using BattleTech.Network.Client;
using BattleTech.Network.Server;
using BattleTech.UI;
using HarmonyLib;
using UnityEngine;

using Mods.BattletechUCU.Shared;

namespace Mods.BattletechUCU.Coop.Patches
{
    /// <summary>
    /// A story video the party watches ends early only when everyone watching it skips (MOD7-T88, owner 2026-12-16:
    /// "what about skipping FMV, it should be a unanimous choice"). UCU plays the host's video on every guest's screen
    /// (CampaignStoryMirror, CampaignStoryClient), each game its own copy, and ESC (SGVideoPlayer.HandleEscapeKeypress)
    /// stopped only that copy. In co-op ESC is now a vote: each game watching a video says so (<c>ccoop|skip|</c> watch,
    /// every few seconds, the host relaying), a press says skip, and every game stops its own copy once everyone still
    /// watching has said skip (CoopRules.SkipNow). Meanwhile a line over the video says who is ready and who it waits for.
    /// A guest whose game holds the video back until they finish what they are doing isn't watching yet, so doesn't hold
    /// the others up; a dropped player's game stops saying "watch" and drops out of the count.
    /// </summary>
    internal static class VideoSkip
    {
        const float Resend = 4f, Forget = 12f;
        sealed class Watcher { internal string Video; internal bool Skipping; internal float Seen; }

        static readonly ConcurrentQueue<string[]> Inbox = new ConcurrentQueue<string[]>();
        static readonly Dictionary<string, Watcher> Others = new Dictionary<string, Watcher>(StringComparer.Ordinal);
        static string _video, _line;
        static bool _skipping, _stopped, _failed;
        static float _sentAt;
        static GUIStyle _style;

        /// <summary>A story video started playing on this screen (the host's PlayVideo, a guest's replay).</summary>
        internal static void Started(string video)
        {
            _video = string.IsNullOrEmpty(video) ? "video" : video;
            _skipping = _stopped = false;
            _sentAt = -Resend; // say so at once
        }

        /// <summary>Any thread: a watch/skip/done message from the network.</summary>
        internal static bool Receive(string payload)
        {
            if (!CoopRules.DecodeSkip(payload, out string player, out string video, out string state)) return false;
            Inbox.Enqueue(new[] { player, video, state });
            return true;
        }

        /// <summary>True while other players are connected: ESC is a vote then, not a skip.</summary>
        static bool Together()
        {
            CampaignSessionHost host = CampaignSessionHost.Active;
            if (host != null) return FixedLanceSplitPatch.Clients(host).Count > 0;
            return CampaignPermissions.IsClient;
        }

        /// <summary>ESC over a playing story video in co-op: this player's vote. False: the game skips as it always did.</summary>
        internal static bool Vote()
        {
            if (_failed || _video == null || !Together()) return false;
            if (!_skipping)
            {
                _skipping = true;
                Send("skip");
                Log.Info("video skip: this player wants to skip " + _video);
            }
            return !Decide(); // everyone else already skipped: this press ends it as usual
        }

        /// <summary>Every frame (Invite.Tick).</summary>
        internal static void Tick(GameInstance game)
        {
            if (_failed) return;
            try
            {
                bool hosting = CampaignSessionHost.Active != null;
                while (Inbox.TryDequeue(out string[] m))
                {
                    string player = m[0], video = m[1], state = m[2];
                    if (hosting) PlayerIntents.SendToEveryone(CoopRules.EncodeSkip(player, video, state)); // relay
                    if (player == CoopMenu.LocalId) continue;
                    if (state == "done") { Others.Remove(player); continue; }
                    Others[player] = new Watcher { Video = video, Skipping = state == "skip", Seen = Time.unscaledTime };
                }
                foreach (string gone in Others.Where(o => Time.unscaledTime - o.Value.Seen > Forget).Select(o => o.Key).ToList())
                    Others.Remove(gone); // dropped, or their video ended without a word

                SimGameState sim = game?.Simulation;
                if (_video != null && (sim == null || !sim.VideoPlayerActive))
                {
                    if (Together()) Send("done");
                    _video = null; _line = null;
                    return;
                }
                if (_video == null) return;
                if (Time.unscaledTime - _sentAt >= Resend && Together()) Send(_skipping ? "skip" : "watch");
                if (_skipping && !_stopped && Decide())
                {
                    _stopped = true;
                    Log.Info("video skip: everyone watching skipped " + _video);
                    sim.GetVideoPlayer()?.StopVideo();
                }
                _line = Line();
            }
            catch (Exception e) { _failed = true; _line = null; Log.Error("unanimous video skip failed and is off for this session", e); }
        }

        static void Send(string state)
        {
            PlayerIntents.SendToEveryone(CoopRules.EncodeSkip(CoopMenu.LocalId, _video, state));
            _sentAt = Time.unscaledTime;
        }

        static IEnumerable<KeyValuePair<string, Watcher>> Watching() => Others.Where(o => o.Value.Video == _video);

        /// <summary>Everyone watching this video, this player included, has pressed skip.</summary>
        static bool Decide()
        {
            var watching = new List<string> { CoopMenu.LocalId };
            var skipping = new List<string>();
            if (_skipping) skipping.Add(CoopMenu.LocalId);
            foreach (var o in Watching()) { watching.Add(o.Key); if (o.Value.Skipping) skipping.Add(o.Key); }
            return CoopRules.SkipNow(watching, skipping);
        }

        /// <summary>The line over the video once anyone wants to skip; null while nobody does.</summary>
        static string Line()
        {
            var ready = new List<int>();
            var waiting = new List<int>();
            void Add(string id, bool skip) { int seat = Math.Max(1, Seats.NumberOf(id)); (skip ? ready : waiting).Add(seat); }
            Add(CoopMenu.LocalId, _skipping);
            foreach (var o in Watching()) Add(o.Key, o.Value.Skipping);
            return ready.Count == 0 ? null : CoopRules.SkipText(ready, waiting);
        }

        /// <summary>OnGUI, on repaint (CornerButton): the line across the foot of the video.</summary>
        internal static void Draw()
        {
            if (_line == null || _video == null) return;
            int size = Mathf.Max(12, Screen.height / 55);
            if (_style == null || _style.fontSize != size)
                _style = new GUIStyle(CoopLook.Label) { alignment = TextAnchor.MiddleCenter, fontSize = size, wordWrap = false };
            var r = new Rect(0, Screen.height * 0.9f, Screen.width, size * 1.6f);
            _style.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
            GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), _line, _style);
            _style.normal.textColor = Color.white;
            GUI.Label(r, _line, _style);
        }
    }

    /// <summary>The host's story videos (SimGameState.PlayVideo) and a guest's replays of them (PlayStoryVideo).</summary>
    [HarmonyPatch]
    internal static class StoryVideoStartPatch
    {
        static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(SimGameState), nameof(SimGameState.PlayVideo), new[] { typeof(string) });
            yield return AccessTools.Method(typeof(SimGameState), nameof(SimGameState.PlayStoryVideo), new[] { typeof(string) });
        }

        static void Postfix(string video)
        {
            try { VideoSkip.Started(video); }
            catch (Exception e) { Log.Error("video skip: a video start was missed", e); }
        }
    }

    /// <summary>ESC over a story video in co-op is a vote to skip (VideoSkip); alone, or once everyone agrees, it skips.</summary>
    [HarmonyPatch(typeof(SGVideoPlayer), nameof(SGVideoPlayer.HandleEscapeKeypress))]
    internal static class VideoSkipVotePatch
    {
        static bool Prefix(SGVideoPlayer __instance, ref bool __result)
        {
            try
            {
                if (__instance.Status != SGVideoPlayer.VideoStatus.PLAYING || !VideoSkip.Vote()) return true;
                __result = true; // the key is taken; the video plays on until everyone skips
                return false;
            }
            catch (Exception e) { Log.Error("video skip vote failed; ESC skips as usual", e); return true; }
        }
    }
}
