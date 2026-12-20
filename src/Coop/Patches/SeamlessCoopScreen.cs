using System;
using BattleTech;
using BattleTech.Network;
using BattleTech.Network.Server;
using BattleTech.UI;
using HarmonyLib;
using HBS;
using UnityEngine;
using UnityEngine.UI;

using Mods.BattletechUCU.Shared;

namespace Mods.BattletechUCU.Coop.Patches
{
    /// <summary>
    /// SEAMLESS COOP, the mod's one window, opened and closed by the corner button (CornerButton). Laid out like the game's
    /// Settings (owner, 2026-12-15, MOD7-T68: "it needs to have a tabbed interface, copy the UI that the Settings page has
    /// with the side bars, make the UI indistinguishable from the rest of the UI"): the title over a column of tabs on
    /// the left, the chosen tab's page on the right. PARTY (PlayersOverlay: who is here, which Mech each controls, invites,
    /// kick), OPTIONS, MANUAL (MOD7-T100: back to page 1 whenever it is picked from another tab) and, for the host on the
    /// ship or in battle, CHEATS (CoopSettingsPage). CLOSE, ESC or the corner
    /// button closes it; so does a new screen or a loading screen.
    /// </summary>
    internal sealed class SeamlessCoopScreen : MonoBehaviour
    {
        static SeamlessCoopScreen _instance;
        bool _open;
        string _tab = "PARTY";
        string _openedOn;
        float _openedAt;
        GUIStyle _lookFrom;
        GameObject _catcher;
        GUIStyle _title, _tabStyle, _tabOn, _button;
        int _font;

        internal static bool IsOpen => _instance != null && _instance._open;

        /// <summary>The game takes no input while the window is open, nor the ESC that closed it until it is let go (the game
        /// acts on ESC's release): CombatInputPatches, EscapePatch.</summary>
        internal static bool BlocksGame => IsOpen || _escHeld;
        static bool _escHeld;
        static int _escUpFrame = -1;
        static float _escSince;

        void LateUpdate()
        {
            // Let go the frame after ESC came up (the game reads it on that frame), or after 2 s at most.
            if (_escHeld && ((_escUpFrame >= 0 && Time.frameCount > _escUpFrame) || Time.unscaledTime - _escSince > 2f)) { _escHeld = false; _escUpFrame = -1; }
        }

        /// <summary>Where the button and this window are: the ship and missions, and the main menu with InviteFromMainMenu (a
        /// party can form there); never over a loading screen.</summary>
        internal static bool Allowed(GameInstance game) =>
            game != null && !Unity.LoadingCurtainUp() && (game.Simulation != null || game.Combat != null || CoopCore.Settings.InviteFromMainMenu);

        /// <summary>The corner button's click.</summary>
        internal static void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        internal static void Open()
        {
            try
            {
                if (_instance == null)
                {
                    var go = new GameObject("Mods.BattletechUCU.SeamlessCoop.Screen");
                    DontDestroyOnLoad(go);
                    _instance = go.AddComponent<SeamlessCoopScreen>();
                }
                PlayersOverlay.CancelDrag();
                _instance._open = true;
                _instance._openedOn = PlayersOverlay.ScreenKey;
                _instance._openedAt = Time.unscaledTime;
                Log.Info("SEAMLESS COOP opened on " + _instance._tab);
            }
            catch (Exception e) { Log.Error("could not open SEAMLESS COOP", e); }
        }

        internal static void Close()
        {
            if (_instance == null || !_instance._open) return;
            _instance._open = false;
            _instance.Catch(false);
            PlayersOverlay.CancelDrag();
            Log.Info("SEAMLESS COOP closed");
        }

        static bool IsHost => CampaignSessionHost.Active != null || !CampaignPermissions.IsClient;

        void OnGUI()
        {
            if (_escHeld && Event.current.type == EventType.KeyUp && Event.current.keyCode == KeyCode.Escape) _escUpFrame = Time.frameCount;
            if (!_open) { Catch(false); return; }
            try
            {
                GameInstance game = UnityGameInstance.BattleTechGame;
                // The screen key is refreshed only every half second: in the first moments a change is the key catching up
                // with the screen the window was opened on, not a new screen.
                if (PlayersOverlay.ScreenKey != _openedOn && Time.unscaledTime - _openedAt < 1.5f) _openedOn = PlayersOverlay.ScreenKey;
                if (!Allowed(game) || PlayersOverlay.ScreenKey != _openedOn || GamePopupUp()) { Close(); return; } // a game popup (an invite notice) shows, not hidden under the window
                Catch(true);
                CoopLook.Begin();
                GUI.depth = -80;
                Event e = Event.current;
                int font = Mathf.RoundToInt(Mathf.Clamp(Screen.height / 55f, 13, 28));
                // Copied again when CoopLook restyles (the game's palette read, a resize): kept, they stayed the fallback colours.
                if (_title == null || _font != font || !ReferenceEquals(_lookFrom, CoopLook.Label))
                {
                    _font = font;
                    _lookFrom = CoopLook.Label;
                    _title = new GUIStyle(CoopLook.Label) { fontSize = Mathf.RoundToInt(font * 1.5f), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
                    _tabStyle = new GUIStyle(CoopLook.Label) { fontSize = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
                    _tabOn = new GUIStyle(_tabStyle) { normal = { textColor = CoopLook.Dark } };
                    _button = new GUIStyle(CoopLook.Button) { fontSize = font };
                }

                GameLook.Box(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, 0.6f)); // the game behind, dimmed
                float w = Mathf.Min(Screen.width * 0.7f, font * 60f), h = Screen.height * 0.8f;
                var panel = new Rect(Mathf.Round((Screen.width - w) / 2f), Mathf.Round((Screen.height - h) / 2f), Mathf.Round(w), Mathf.Round(h));
                GameLook.Box(panel, CoopLook.Panel);
                GameLook.Outline(panel, CoopLook.Line, 1);
                CoopLook.Corners(panel, font, 2);

                // Head: the title, CLOSE on the right, a line under them.
                float pad = font * 0.9f, bw = font * 7f, bh = font * 1.9f, headH = bh + 2 * pad;
                GUI.Label(new Rect(panel.x + pad, panel.y + pad, panel.width - 3 * pad - bw, bh), "SEAMLESS COOP", _title);
                bool close = CoopLook.Btn(new Rect(panel.xMax - pad - bw, panel.y + pad, bw, bh), "CLOSE", true, false, _button);
                GameLook.Box(new Rect(panel.x + pad, panel.y + headH - 1, panel.width - 2 * pad, 1), CoopLook.Line);

                // The tabs down the left, like the game's Settings: the chosen one lit, a gold bar at its edge.
                // A campaign or career (on the ship or in its battles; the SimGameState stays through a battle): never a
                // Skirmish, which SeamlessCoop leaves as UCU has it, so no CHEATS there.
                bool inGame = game.Simulation != null;
                string[] tabs = CoopRules.MenuTabs(IsHost, inGame);
                _tab = CoopRules.ShownTab(_tab, tabs);
                float sideW = font * 10f, tabH = Mathf.Round(font * 2.2f), top = panel.y + headH + pad;
                for (int i = 0; i < tabs.Length; i++)
                {
                    var r = new Rect(panel.x + pad, top + i * (tabH + font * 0.3f), sideW, tabH);
                    bool on = tabs[i] == _tab, over = r.Contains(e.mousePosition);
                    GameLook.Box(r, on ? CoopLook.Light : new Color(0f, 0f, 0f, over ? 0.45f : 0.25f));
                    if (on) GameLook.Box(new Rect(r.x, r.y, Mathf.Max(3f, font * 0.2f), r.height), CoopLook.Amber);
                    else GameLook.Outline(r, over ? CoopLook.Frame : CoopLook.Line, 1);
                    CoopLook.Fit(new Rect(r.x + font * 0.9f, r.y, r.width - font * 1.4f, r.height), tabs[i], on ? _tabOn : _tabStyle);
                    if (e.type == EventType.MouseDown && e.button == 0 && over && !on)
                    {
                        e.Use();
                        PlayersOverlay.CancelDrag();
                        CoopSettingsPage.ManualPage = CoopRules.ManualPageAfterTab(_tab, tabs[i], CoopSettingsPage.ManualPage);
                        _tab = tabs[i];
                    }
                }
                float divX = panel.x + pad + sideW + pad;
                GameLook.Box(new Rect(divX, top, 1, panel.yMax - pad - top), CoopLook.Line);

                var body = new Rect(divX + pad, top, panel.xMax - pad - (divX + pad), panel.yMax - pad - top);
                if (_tab == "PARTY") PlayersOverlay.Draw(body, Mathf.RoundToInt(font * PanelOptions.TextScale));
                else if (_tab == "CHEATS") CoopSettingsPage.DrawCheats(body, font, e);
                else if (_tab == "MANUAL") CoopSettingsPage.DrawManual(body, font, e);
                else CoopSettingsPage.DrawOptions(body, font, e);

                // The corner button stays clickable over the window (the click catcher keeps the game's UI from the mouse).
                if (CornerButton.Area.width > 0 && CornerButton.DrawIcon(CornerButton.Area)) close = true;
                if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape) { e.Use(); close = true; _escHeld = true; _escUpFrame = -1; _escSince = Time.unscaledTime; }
                if (e.isMouse || e.type == EventType.ScrollWheel) e.Use(); // nothing under the window takes the mouse
                if (close) Close();
            }
            catch (Exception ex)
            {
                _open = false;
                Catch(false);
                Log.Error("SEAMLESS COOP failed and closed", ex);
            }
        }

        internal static bool GamePopupUp()
        {
            try { return LazySingletonBehavior<UIManager>.HasInstance && LazySingletonBehavior<UIManager>.Instance.GetFirstModule<GenericPopup>() != null; }
            catch { return false; }
        }

        /// <summary>
        /// A full-screen, invisible uGUI image while the window is open: IMGUI's Event.Use stops only IMGUI, so without it a
        /// click on the window also pressed the game's button under it.
        /// </summary>
        void Catch(bool on)
        {
            try
            {
                if (_catcher == null && on)
                {
                    _catcher = new GameObject("Mods.BattletechUCU.SeamlessCoop.Screen.ClickCatcher");
                    DontDestroyOnLoad(_catcher);
                    Canvas canvas = _catcher.AddComponent<Canvas>();
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    canvas.sortingOrder = 31998; // under the game's popups
                    _catcher.AddComponent<GraphicRaycaster>();
                    var area = new GameObject("Area");
                    area.transform.SetParent(_catcher.transform, false);
                    Image image = area.AddComponent<Image>();
                    image.color = new Color(0, 0, 0, 0);
                    image.raycastTarget = true;
                    RectTransform rt = image.rectTransform;
                    rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
                }
                if (_catcher != null && _catcher.activeSelf != on) _catcher.SetActive(on);
            }
            catch (Exception e) { Log.Error("SEAMLESS COOP: could not keep clicks off the game", e); }
        }
    }

    /// <summary>
    /// In battle the game reads the mouse and keys itself (CombatSelectionHandler raycasts only its own UI root; the camera
    /// reads BTInput), so the window's click catcher alone let a click on a tab also confirm a move or pick a target, and
    /// the wheel zoom the camera. While SEAMLESS COOP is open the battle's input step is skipped and the camera takes none.
    /// </summary>
    [HarmonyPatch(typeof(CombatSelectionHandler), "ProcessInput")]
    internal static class CombatInputPatch
    {
        static bool Prefix() => !SeamlessCoopScreen.BlocksGame;
    }

    [HarmonyPatch(typeof(CombatSelectionHandler), nameof(CombatSelectionHandler.CombatInputBlocked), MethodType.Getter)]
    internal static class CombatInputBlockedPatch
    {
        static void Postfix(ref bool __result) { if (SeamlessCoopScreen.BlocksGame) __result = true; }
    }

    [HarmonyPatch(typeof(CameraControl), nameof(CameraControl.IsInputAllowed), MethodType.Getter)]
    internal static class CameraInputPatch
    {
        static void Postfix(ref bool __result) { if (SeamlessCoopScreen.BlocksGame) __result = false; }
    }

    /// <summary>The ESC that closes SEAMLESS COOP doesn't also open the game's menu or back out of a selection.</summary>
    [HarmonyPatch(typeof(UIManager), "HandleEscapeKeypress", new Type[0])]
    internal static class EscapePatch
    {
        static bool Prefix() => !SeamlessCoopScreen.BlocksGame;
    }
}
