using System;
using BattleTech;
using BattleTech.Network.Server;
using BattleTech.UI;
using HarmonyLib;

using Mods.BattletechUCU.Shared;

namespace Mods.BattletechUCU.Coop.Patches
{
    /// <summary>
    /// A popup that explains co-op, using the game's own popup (GenericPopupBuilder), shown once per battle when the
    /// first Mech activates in a co-op battle or the solo test (ShowCoopHelp). Any patch can call CoopHelp.Show.
    /// It is only a window on this player's screen: nothing in the battle changes.
    /// </summary>
    internal static class CoopHelp
    {
        static CombatGameState _shownFor;
        static readonly System.Reflection.MethodInfo AddButton = AccessTools.Method(typeof(GenericPopupBuilder), "AddButton");

        internal static void Show(string title, string body)
        {
            try
            {
                GenericPopupBuilder popup = GenericPopupBuilder.Create(title, CoopRules.LeftAligned(body));
                // AddButton(content, onPress, closeOnPress, hotkey): its last parameter is an InControl type, so by reflection.
                AddButton?.Invoke(popup, new object[] { "OK", null, true, null });
                popup.CancelOnEscape().AddFader().Render();
            }
            catch (Exception e)
            {
                Log.Error("could not show the co-op popup: " + title, e);
            }
        }

        internal static void OnActivate(MessageCenterMessage message)
        {
            try
            {
                CombatGameState combat = UnityGameInstance.BattleTechGame?.Combat;
                if (combat == null || ReferenceEquals(combat, _shownFor)) return;
                int role;
                if (combat.NetworkGameInstance != null && combat.NetworkGameInstance.IsCoopCombat)
                    role = CampaignSessionHost.Active != null ? 1 : Math.Max(2, Seats.NumberOf(CoopMenu.LocalId));
                else return;
                _shownFor = combat;
                bool waiting = role == 1 && Player2Seat.IsOpen(CampaignSessionHost.Active) && FixedLanceSplitPatch.ClientCount(CampaignSessionHost.Active) == 0;
                var s = CoopCore.Settings;
                if (waiting)
                {
                    // Hosting alone (every battle is joinable now): no popup in a single-player-feeling game, one chat line.
                    combat.MessageCenter.PublishMessage(new ChatMessage("Co-op", CoopRules.JoinableLine(), localOrigin: false) { LocalOnly = true, SystemMessage = true });
                    Log.Info("co-op battle alone: joinable line posted");
                    return;
                }
                if (SkipManual.On)
                {
                    // A popup pauses the battle for everyone, and on a drop-in it opens mid-battle (played 2026-12-12: the
                    // host's game sat at timeScale 0 behind it after Player 2 rejoined). SKIP MANUAL: one chat line.
                    combat.MessageCenter.PublishMessage(new ChatMessage("Co-op", CoopRules.PlanText(), localOrigin: false) { LocalOnly = true, SystemMessage = true });
                    Log.Info("co-op help skipped (SKIP MANUAL): the plan posted as a chat line");
                    return;
                }
                Show("Co-op", CoopRules.HelpText(role, waiting, Math.Max(2, CoopMenu.Players().Count)));
                Log.Info("co-op help shown (role " + role + (waiting ? ", waiting for Player 2" : "") + ")");
            }
            catch (Exception e)
            {
                Log.Error("co-op help failed", e);
            }
        }
    }

    /// <summary>
    /// The MANUAL (owner, 2026-12-12: "the manual has to go back to the main menu screen as a multipage popup"): the game's
    /// own popup, one section of CoopRules.InfoPages a page, BACK / NEXT / CLOSE. It shows by itself when the game begins
    /// (owner, 2026-12-12: the first time the main menu appears after each start of the game); OPEN MANUAL in SEAMLESS COOP
    /// open it again.
    /// </summary>
    internal static class CoopManual
    {
        static readonly System.Reflection.MethodInfo AddButton = AccessTools.Method(typeof(GenericPopupBuilder), "AddButton");
        static bool _checked;

        internal static void Show(int page = 0)
        {
            try
            {
                var pages = CoopRules.InfoPages(CoopCore.ModVersion);
                if (pages.Count == 0) return;
                page = Math.Max(0, Math.Min(page, pages.Count - 1));
                var (title, text) = pages[page];
                GenericPopupBuilder popup = GenericPopupBuilder.Create(CoopRules.ManualTitle(CoopCore.ModVersion), CoopRules.LeftAligned(title + "  (" + (page + 1) + "/" + pages.Count + ")\n\n" + text));
                // AddButton(content, onPress, closeOnPress, hotkey): its last parameter is an InControl type, so by reflection.
                // BACK on the left, NEXT on the right; the last page's right button is CLOSE; no CLOSE in the middle (owner,
                // 2026-12-12, MOD7-T55). UCU spreads two buttons to the edges and centres one, so page 1 gets a hidden
                // placeholder on the left to keep NEXT on the right.
                int at = page;
                bool first = at == 0, last = at == pages.Count - 1;
                if (!(first && last))
                {
                    if (first) AddButton?.Invoke(popup, new object[] { "BACK", null, false, null }); // hidden below
                    else AddButton?.Invoke(popup, new object[] { "BACK", (Action)(() => Show(at - 1)), true, null });
                }
                if (last) AddButton?.Invoke(popup, new object[] { "CLOSE", null, true, null });
                else AddButton?.Invoke(popup, new object[] { "NEXT", (Action)(() => Show(at + 1)), true, null });
                GenericPopup shown = popup.CancelOnEscape().AddFader().Render();
                if (first && !last) HideFirstButton(shown);
            }
            catch (Exception e) { Log.Error("could not show the MANUAL", e); }
        }

        /// <summary>The placeholder on page 1: kept in the layout (so NEXT stays right), but unseen and not clickable.</summary>
        static void HideFirstButton(GenericPopup popup)
        {
            try
            {
                var buttons = AccessTools.Field(typeof(GenericPopup), "buttons")?.GetValue(popup) as System.Collections.Generic.List<HBSButton>;
                if (buttons == null || buttons.Count == 0) return;
                UnityEngine.GameObject go = buttons[0].gameObject;
                UnityEngine.CanvasGroup g = go.GetComponent<UnityEngine.CanvasGroup>() ?? go.AddComponent<UnityEngine.CanvasGroup>();
                g.alpha = 0f; g.interactable = false; g.blocksRaycasts = false;
            }
            catch (Exception e) { Log.Error("could not hide the MANUAL's placeholder button", e); }
        }

        /// <summary>When the game begins: the first time the main menu appears, the MANUAL opens by itself.</summary>
        internal static void TickMainMenu()
        {
            if (_checked) return;
            GameInstance game = UnityGameInstance.BattleTechGame;
            if (game == null || game.Simulation != null || game.Combat != null || Unity.LoadingCurtainUp()) return;
            if (!(UnityEngine.Object.FindObjectOfType<BattleTech.UI.MainMenu>() is BattleTech.UI.MainMenu menu) || !menu.isActiveAndEnabled) return;
            _checked = true;
            if (SkipManual.On) { Log.Info("main menu: the MANUAL stays shut (SKIP MANUAL)"); return; }
            Log.Info("main menu: the MANUAL opens (the game began)");
            Show();
        }
    }

    [HarmonyPatch(typeof(CombatSelectionHandler), "Init")]
    internal static class CoopHelpPatch
    {
        static void Postfix(CombatGameState Combat)
        {
            if (!CoopCore.Settings.ShowCoopHelp || Combat?.MessageCenter == null) return;
            Combat.MessageCenter.RemoveSubscriber(MessageCenterMessageType.OnTurnActorActivate, CoopHelp.OnActivate);
            Combat.MessageCenter.AddSubscriber(MessageCenterMessageType.OnTurnActorActivate, CoopHelp.OnActivate);
        }
    }
}
