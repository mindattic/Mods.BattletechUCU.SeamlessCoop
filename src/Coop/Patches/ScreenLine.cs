using System;
using System.Collections.Generic;
using System.Linq;
using BattleTech;
using TMPro;
using UnityEngine;
using Mods.BattletechUCU.Shared;

namespace Mods.BattletechUCU.Coop.Patches
{
    /// <summary>
    /// The mod's lines across the screen (the joining line at the top of a battle, the video-skip line at the foot of a
    /// story video) as TextMeshPro labels in the game's own font, white with a black outline, on a canvas of the mod's
    /// above the game's (MOD7-T90). They were IMGUI labels before, and IMGUI can only draw a Unity font: the game's
    /// TextMeshPro fonts carry none in the build, so they came out in Unity's default font.
    /// </summary>
    internal static class ScreenLine
    {
        static Canvas _canvas;
        static readonly Dictionary<string, TextMeshProUGUI> Lines = new Dictionary<string, TextMeshProUGUI>();
        static TMP_FontAsset _font;
        static Material _material;

        /// <summary>Every frame (Invite.Tick): each line shown while its owner has words for it.</summary>
        internal static void Tick(GameInstance game)
        {
            Set("joining", WaitingRoom.ShownBanner(game), 0.085f);
            Set("video skip", game?.Combat == null && game?.Simulation != null ? VideoSkip.ShownLine : null, 0.9f);
        }

        /// <summary>Shows text centred across the screen, its top yFromTop of the screen's height down; null hides it.</summary>
        static void Set(string key, string text, float yFromTop)
        {
            Lines.TryGetValue(key, out TextMeshProUGUI label);
            if (string.IsNullOrEmpty(text))
            {
                if (label != null && label.gameObject.activeSelf) label.gameObject.SetActive(false);
                return;
            }
            if (label == null)
            {
                label = Make(key);
                if (label == null) return; // no game font loaded yet: try again next frame
                Lines[key] = label;
            }
            float size = Mathf.Max(12, Screen.height / 55f) * 1.15f;
            var rt = (RectTransform)label.transform;
            rt.sizeDelta = new Vector2(Screen.width * 0.9f, size * 1.6f);
            rt.anchoredPosition = new Vector2(0f, -Screen.height * yFromTop);
            if (!Mathf.Approximately(label.fontSize, size)) { label.fontSizeMax = size; label.fontSize = size; label.fontSizeMin = size * 0.6f; }
            if (label.text != text) label.SetText(text);
            if (!label.gameObject.activeSelf) label.gameObject.SetActive(true);
        }

        static TextMeshProUGUI Make(string key)
        {
            if (!GameFont()) return null;
            if (_canvas == null)
            {
                var root = new GameObject("SeamlessCoopScreenLines", typeof(RectTransform));
                UnityEngine.Object.DontDestroyOnLoad(root);
                _canvas = root.AddComponent<Canvas>();
                _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                _canvas.sortingOrder = 32000; // over the game's own canvases, the video player's included
                Lines.Clear();
            }
            var go = new GameObject("SeamlessCoopLine " + key, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(_canvas.transform, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            var label = go.AddComponent<TextMeshProUGUI>();
            label.font = _font;
            if (_material != null) label.fontSharedMaterial = _material;
            label.richText = true; // the lines colour each player's name
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis; // shrinks to 60%, then "…" (never scrolls)
            label.enableAutoSizing = true;
            label.alignment = TextAlignmentOptions.Center;
            label.color = Color.white;
            Material m = label.fontMaterial;
            if (m != null && m.HasProperty(ShaderUtilities.ID_OutlineWidth))
            {
                label.outlineWidth = 0.25f;
                label.outlineColor = new Color32(0, 0, 0, 230);
            }
            return label;
        }

        /// <summary>The TextMeshPro font the game's labels use most, and the material they draw it with.</summary>
        static bool GameFont()
        {
            if (_font != null) return true;
            var uses = new Dictionary<TMP_FontAsset, int>();
            var material = new Dictionary<TMP_FontAsset, Material>();
            foreach (TMP_Text t in Resources.FindObjectsOfTypeAll<TMP_Text>())
            {
                if (t == null || t.font == null || t.name.StartsWith("SeamlessCoop", StringComparison.Ordinal)) continue;
                uses[t.font] = uses.TryGetValue(t.font, out int n) ? n + 1 : 1;
                if (!material.ContainsKey(t.font) && t.fontSharedMaterial != null) material[t.font] = t.fontSharedMaterial;
            }
            if (uses.Count == 0) return false;
            _font = uses.OrderByDescending(p => p.Value).First().Key;
            material.TryGetValue(_font, out _material);
            Log.Info("COOP screen lines: the game's font " + _font.name + " (" + uses[_font] + " labels)");
            return true;
        }
    }
}
