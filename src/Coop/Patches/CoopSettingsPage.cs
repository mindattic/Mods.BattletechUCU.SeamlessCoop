using System;
using System.Collections.Generic;
using BattleTech;
using BattleTech.Network;
using UnityEngine;

using Mods.BattletechUCU.Shared;

namespace Mods.BattletechUCU.Coop.Patches
{
    /// <summary>
    /// The OPTIONS, MANUAL and CHEATS tabs of SEAMLESS COOP (SeamlessCoopScreen). OPTIONS: TEXT SIZE, YOUR COLOUR, SKIP
    /// INTROS; kept in PlayerPrefs at once. MANUAL (MOD7-T100): one CoopRules.InfoPages section a page, BACK and NEXT.
    /// CHEATS (the host's, on the ship or in battle), three a row, one click each:
    /// REPAIR ALL on the ship; KILL ON HIT (a switch), WIN MISSION and RESTOCK ALL AMMO in battle.
    /// </summary>
    internal static class CoopSettingsPage
    {
        static float _scroll, _total;
        static GUIStyle _section, _label, _chip, _page, _dim, _count;
        static int _styledFont;

        static void Style(int font)
        {
            if (_label != null && _styledFont == font) return;
            _styledFont = font;
            _label = new GUIStyle { font = GameLook.Font, fontSize = Mathf.RoundToInt(font * 0.9f), alignment = TextAnchor.MiddleLeft, normal = { textColor = GameLook.Text } };
            _section = new GUIStyle(_label) { fontStyle = FontStyle.Bold, normal = { textColor = CoopLook.Amber } };
            _chip = new GUIStyle(_label) { alignment = TextAnchor.MiddleCenter };
            _page = new GUIStyle(_label) { alignment = TextAnchor.UpperLeft, wordWrap = true, richText = false };
            _count = new GUIStyle(_label) { alignment = TextAnchor.MiddleRight };
            _dim = new GUIStyle(_label) { alignment = TextAnchor.MiddleCenter, normal = { textColor = GameLook.Line } };
        }

        static bool Clicked(Event e, Rect r) => e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition);

        /// <summary>A framed chip; lit (gold, dark text) when on.</summary>
        static void Chip(Rect r, string text, bool on, bool hot = false)
        {
            bool over = r.Contains(Event.current.mousePosition);
            GameLook.Box(r, on ? CoopLook.Amber : new Color(0, 0, 0, over ? 0.5f : 0.3f));
            GameLook.Outline(r, on || over ? CoopLook.Frame : hot ? CoopLook.Amber : GameLook.Line, 1);
            _chip.normal.textColor = on ? CoopLook.Dark : hot ? CoopLook.Amber : GameLook.Text;
            CoopLook.Fit(new Rect(r.x + 4, r.y, r.width - 8, r.height), text, _chip);
        }

        internal static void DrawOptions(Rect area, int font, Event e)
        {
            Style(font);
            if (e.type == EventType.ScrollWheel && area.Contains(e.mousePosition))
            {
                _scroll = Mathf.Clamp(_scroll + e.delta.y * font * 1.2f, 0, Mathf.Max(0, _total - area.height));
                e.Use();
            }
            if (area.width < 60 || area.height <= 0) return;
            float rowH = Mathf.Ceil(font * 1.9f), labelW = Mathf.Min(area.width * 0.42f, font * 12f);
            GUI.BeginGroup(area);
            try
            {
                float y = -_scroll;
                void Section(string t)
                {
                    GUI.Label(new Rect(0, y, area.width, rowH), t, _section);
                    GameLook.Box(new Rect(0, y + rowH - 2, area.width, 1), CoopLook.Line);
                    y += rowH + font * 0.3f;
                }
                void Check(string name, bool on, Action flip)
                {
                    var row = new Rect(0, y, labelW + rowH, rowH);
                    var box = new Rect(labelW, y + rowH * 0.2f, rowH * 0.6f, rowH * 0.6f);
                    GUI.Label(new Rect(0, y, labelW, rowH), name, _label);
                    GameLook.Box(box, on ? CoopLook.Amber : new Color(0, 0, 0, 0.3f));
                    GameLook.Outline(box, on ? CoopLook.Frame : GameLook.Line, 1);
                    if (Clicked(e, row)) { e.Use(); flip(); }
                    y += rowH;
                }

                Section("DISPLAY");
                GUI.Label(new Rect(0, y, labelW, rowH), "TEXT SIZE", _label);
                int[] sizes = CoopRules.TextSizeSteps;
                int chosen = CoopRules.NearestTextSizeStep(PanelOptions.TextSize);
                float cw = Mathf.Max(font * 3f, (area.width - labelW) / sizes.Length - 4);
                for (int i = 0; i < sizes.Length; i++)
                {
                    var r = new Rect(labelW + i * (cw + 4), y + 3, cw, rowH - 6);
                    Chip(r, sizes[i] + "%", i == chosen);
                    if (Clicked(e, r)) { e.Use(); PanelOptions.TextSize = sizes[i]; }
                }
                y += rowH + font * 0.6f;

                // Your colour (MOD7-T80): twenty, ten a row; one another player has is dimmed and can't be picked.
                GUI.Label(new Rect(0, y, labelW, rowH), "YOUR COLOUR", _label);
                int mine = PlayerColours.Mine(), seat = PlayerColours.MySeat();
                HashSet<int> taken = CoopRules.OtherSeatColours(CoopMenu.ChosenColours, Mathf.Max(1, seat));
                int perRow = 10;
                float cell = Mathf.Min(rowH - 6, (area.width - labelW) / perRow - 4);
                for (int i = 0; i < CoopRules.ColourHex.Length; i++)
                {
                    var r = new Rect(labelW + (i % perRow) * (cell + 4), y + 3 + (i / perRow) * (cell + 4), cell, cell);
                    Color c = GameLook.Hex(CoopRules.ColourHex[i], Color.white);
                    bool off = taken.Contains(i);
                    GameLook.Box(r, off ? new Color(c.r, c.g, c.b, 0.25f) : c);
                    GameLook.Outline(r, i == mine ? CoopLook.Frame : r.Contains(e.mousePosition) && !off ? GameLook.Text : GameLook.Line, i == mine ? 2 : 1);
                    if (!off && Clicked(e, r)) { e.Use(); PlayerColours.Pick(i); }
                }
                y += 2 * (cell + 4) + 6;
                GUI.Label(new Rect(labelW, y, area.width - labelW, rowH * 0.8f), CoopRules.ColourNames[mine], _label);
                y += rowH + font * 0.6f;

                Section("GAME");
                Check("SKIP INTROS", SkipIntros.On, () => SkipIntros.On = !SkipIntros.On);
                _total = y + _scroll;
            }
            finally { GUI.EndGroup(); }
        }

        /// <summary>The MANUAL page shown (0 = page 1); SeamlessCoopScreen sets it back to 0 when MANUAL is picked from another
        /// tab (CoopRules.ManualPageAfterTab).</summary>
        internal static int ManualPage;

        /// <summary>The MANUAL tab: the section's name and "n / N" on top, its text, BACK on the left and NEXT on the right
        /// (none before page 1 or after the last), "Seamless Coop v..." between them. The text shrinks to fit, never scrolls.</summary>
        internal static void DrawManual(Rect area, int font, Event e)
        {
            Style(font);
            var pages = CoopRules.InfoPages(CoopCore.ModVersion);
            if (pages.Count == 0 || area.width < 60 || area.height <= 0) return;
            ManualPage = CoopRules.ManualStep(ManualPage, 0, pages.Count);
            var (title, text) = pages[ManualPage];
            float rowH = Mathf.Ceil(font * 1.9f), bw = Mathf.Min(font * 8f, area.width / 3f);

            GUI.Label(new Rect(area.x, area.y, area.width, rowH), title, _section);
            GUI.Label(new Rect(area.x, area.y, area.width, rowH), (ManualPage + 1) + " / " + pages.Count, _count);
            GameLook.Box(new Rect(area.x, area.y + rowH - 2, area.width, 1), CoopLook.Line);

            var textArea = new Rect(area.x, area.y + rowH + font * 0.6f, area.width, area.height - 2 * rowH - font * 1.2f);
            int size = Mathf.RoundToInt(font * 0.95f);
            _page.fontSize = size;
            while (size > font * 0.6f && _page.CalcHeight(new GUIContent(text), textArea.width) > textArea.height) _page.fontSize = --size;
            GUI.Label(textArea, text, _page);

            float by = area.yMax - rowH;
            GUI.Label(new Rect(area.x + bw, by, area.width - 2 * bw, rowH), CoopRules.ManualTitle(string.IsNullOrEmpty(UcuLine.Release) ? CoopCore.ModVersion : UcuLine.Release), _dim); // the release running (2.x or 3.x)
            if (ManualPage > 0)
            {
                var back = new Rect(area.x, by + 2, bw, rowH - 4);
                Chip(back, "BACK", false);
                if (Clicked(e, back)) { e.Use(); ManualPage = CoopRules.ManualStep(ManualPage, -1, pages.Count); }
            }
            if (ManualPage < pages.Count - 1)
            {
                var next = new Rect(area.xMax - bw, by + 2, bw, rowH - 4);
                Chip(next, "NEXT", false);
                if (Clicked(e, next)) { e.Use(); ManualPage = CoopRules.ManualStep(ManualPage, 1, pages.Count); }
            }
        }

        internal static void DrawCheats(Rect area, int font, Event e)
        {
            Style(font);
            GameInstance game = UnityGameInstance.BattleTechGame;
            if (game == null || area.width < 60) return;
            var cheats = new List<(string name, bool on, bool keepOpen, Action run)>();
            if (game.Combat != null)
            {
                CombatGameState combat = game.Combat;
                cheats.Add(("KILL ON HIT: " + (KillOnHit.On ? "ON" : "OFF"), KillOnHit.On, true, () => KillOnHit.Toggle(combat)));
                cheats.Add(("WIN MISSION", false, false, () => WinMission.Win(combat, "SEAMLESS COOP")));
                cheats.Add(("RESTOCK ALL AMMO", false, false, () => RestockAmmo.Run(combat)));
            }
            else if (game.Simulation != null) cheats.Add(("REPAIR ALL", false, false, RepairAll.Run));
            float rowH = Mathf.Ceil(font * 1.9f), gap = font * 0.8f, bw = (area.width - 2 * gap) / 3f;
            GUI.Label(new Rect(area.x, area.y, area.width, rowH), "HOST ONLY", _section);
            GameLook.Box(new Rect(area.x, area.y + rowH - 2, area.width, 1), CoopLook.Line);
            float top = area.y + rowH + font * 0.6f;
            for (int i = 0; i < cheats.Count; i++)
            {
                var (name, on, keepOpen, run) = cheats[i];
                var r = new Rect(area.x + (i % 3) * (bw + gap), top + (i / 3) * (rowH + gap * 0.5f), bw, rowH - 4);
                Chip(r, name, false, on);
                if (!Clicked(e, r)) continue;
                e.Use();
                if (!keepOpen) SeamlessCoopScreen.Close(); // the result shows on the game's screen
                run();
            }
        }
    }

    /// <summary>OPTIONS > YOUR COLOUR (MOD7-T80): the host (or a player alone) sets their seat's colour at once; a guest asks
    /// the host, who keeps it and sends it to everyone (CoopMenu.SetSeatColour).</summary>
    internal static class PlayerColours
    {
        internal static string MyId =>
            UnityGameInstance.BattleTechGame?.Combat?.NetworkGameInstance?.CoopUnitMap?.LocalPlayerId ?? CoopMenu.LocalId;

        internal static int MySeat() => CampaignPermissions.IsClient ? Seats.NumberOf(MyId) : 1;

        internal static int Mine() => CoopMenu.ColourOf(MyId, Math.Max(0, MySeat() - 1));

        internal static void Pick(int colour)
        {
            if (!CampaignPermissions.IsClient) { CoopMenu.SetSeatColour(1, colour, "you"); return; }
            PlayerIntents.SendToEveryone(CoopRules.EncodeColourPick(MyId, colour));
            Log.Info("asked the host for colour " + CoopRules.ColourNames[colour]);
        }
    }

    /// <summary>PARTY's TEXT SIZE (OPTIONS), in percent of the game's, kept in PlayerPrefs.</summary>
    internal static class PanelOptions
    {
        const string SizePref = "Mods.BattletechUCU.Coop.PanelTextSize";

        internal static int TextSize
        {
            get
            {
                try { if (PlayerPrefs.HasKey(SizePref)) return Mathf.Clamp(PlayerPrefs.GetInt(SizePref), 50, 200); }
                catch (Exception e) { Log.Error("could not read the text size", e); }
                return 100;
            }
            set
            {
                try { PlayerPrefs.SetInt(SizePref, Mathf.Clamp(value, 50, 200)); PlayerPrefs.Save(); }
                catch (Exception e) { Log.Error("could not save the text size", e); }
            }
        }

        internal static float TextScale => TextSize / 100f;
    }
}
