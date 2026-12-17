using System;
using System.Collections.Generic;
using BattleTech;
using BattleTech.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

using Mods.BattletechUCU.Shared;

namespace Mods.BattletechUCU.Coop.Patches
{
    /// <summary>
    /// The mod's one button (owner, 2026-12-15, MOD7-T68: "merge the Party and Settings buttons into one button and make that
    /// the one button to the left of the two other buttons, same size same transparency"; "always visible, no more hidden
    /// buttons"). It is a copy of the game's own button in the upper-right corner (the smallest of that row), so it looks,
    /// fades and lights up exactly like them, with the mod's icon (CoopRules.CoopMarkCoverage) in place of the game's and
    /// the game's click and tooltip taken off. Where the game has no button in the corner (the main menu) it is drawn
    /// there instead. A click opens or closes SEAMLESS COOP (SeamlessCoopScreen). On the ship, in missions and on the main
    /// menu (SeamlessCoopScreen.Allowed); never over a loading screen.
    /// </summary>
    internal sealed class CornerButton : MonoBehaviour
    {
        static CornerButton _instance;
        static bool _failed;
        static readonly System.Reflection.FieldInfo StateChange = HarmonyLib.AccessTools.Field(typeof(HBSButtonBase), "onStateChange");
        static Texture2D _iconTexture;
        static Sprite _iconSprite;

        GameObject _copy;          // our copy of the game's button
        HBSButtonBase _copyButton;
        RectTransform _model;      // the game button it copies
        RectTransform _first;      // the row's leftmost button: ours sits left of it
        Graphic _followColour;     // the game icon our icon replaced, when it could not be swapped in place
        Image _ourIcon;
        float _nextScan;
        bool _shownOpen;
        // A failed copy (often one frame of a scene being torn down) is tried again 10 s later; after 3 failures the drawn
        // button stays for the session (owner, 2026-12-17, MOD7-T103: one error used to give up on the game's look for good).
        int _copyFailures;
        float _copyRetryAt;
        const int CopyTries = 3;
        bool CopyOnHold => _copyFailures >= CopyTries || Time.unscaledTime < _copyRetryAt;
        Rect _drawnArea;           // where the drawn button goes when there is no copy
        readonly List<CoopRules.Box> _obstacles = new List<CoopRules.Box>(); // solid panels on the row's line (ship: FUNDS)

        /// <summary>Where the button is on screen (GUI pixels), for SeamlessCoopScreen to keep it clickable while open.</summary>
        internal static Rect Area { get; private set; }

        internal static void Ensure()
        {
            if (_instance != null || _failed || !CoopCore.Settings.ShowPlayersOverlay) return;
            try
            {
                var go = new GameObject("Mods.BattletechUCU.SeamlessCoop.CornerButton");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<CornerButton>();
            }
            catch (Exception e) { _failed = true; Log.Error("could not create the corner button", e); }
        }

        /// <summary>The icon, white, 64x64 (point sized down by the game's own icon rect).</summary>
        internal static Texture2D Icon
        {
            get
            {
                if (_iconTexture != null) return _iconTexture;
                const int size = 64;
                var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                        px[(size - 1 - y) * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(CoopRules.CoopMarkCoverage(x, y, size) * 255f));
                t.SetPixels32(px);
                t.Apply(false, false);
                return _iconTexture = t;
            }
        }

        static Sprite IconSprite => _iconSprite != null ? _iconSprite : (_iconSprite = Sprite.Create(Icon, new Rect(0, 0, Icon.width, Icon.height), new Vector2(0.5f, 0.5f), 100f));

        void LateUpdate()
        {
            if (_failed) return;
            try
            {
                bool allowed = SeamlessCoopScreen.Allowed(UnityGameInstance.BattleTechGame);
                if (!allowed) { Hide(); return; }
                if (Time.unscaledTime >= _nextScan || (_copy != null && (!Valid(_model) || !Valid(_first))))
                {
                    _nextScan = Time.unscaledTime + 1f;
                    Scan();
                }
                if (_copy == null) { Area = _drawnArea.width > 0 ? _drawnArea : Fallback(); return; }
                if (!_copy.activeSelf) _copy.SetActive(true);
                Place();
                if (_followColour != null && _ourIcon != null) _ourIcon.color = _followColour.color;
                bool open = SeamlessCoopScreen.IsOpen;
                if (open != _shownOpen && _copyButton != null) { _shownOpen = open; _copyButton.SetState(open ? ButtonState.Selected : ButtonState.Enabled); }
            }
            catch (Exception e)
            {
                Drop();
                _copyFailures++;
                _copyRetryAt = Time.unscaledTime + 10f;
                Log.Error("the corner button could not copy the game's: drawing its own instead" +
                          (_copyFailures >= CopyTries ? " for this session" : ", trying again in 10 s (" + _copyFailures + " of " + CopyTries + ")"), e);
            }
        }

        static bool Valid(RectTransform rt) => rt != null && rt.gameObject.activeInHierarchy;

        void Hide()
        {
            if (_copy != null && _copy.activeSelf) _copy.SetActive(false);
            Area = Rect.zero;
        }

        /// <summary>Finds the game's corner row and copies its smallest button, if it changed.</summary>
        void Scan()
        {
            var buttons = new List<RectTransform>();
            var boxes = new List<CoopRules.Box>();
            foreach (HBSButtonBase b in FindObjectsOfType<HBSButtonBase>())
            {
                if (b == null || b.gameObject == _copy || !b.gameObject.activeInHierarchy || !(b.transform is RectTransform rt)) continue;
                if (_copy != null && b.transform.IsChildOf(_copy.transform)) continue;
                Rect r = ScreenRect(rt);
                buttons.Add(rt);
                boxes.Add(new CoopRules.Box(r.x, r.y, r.width, r.height));
            }
            List<CoopRules.Box> row = CoopRules.CornerRow(boxes, Screen.width, Screen.height);
            // Copied only on the ship and in battle, where the corner holds the game's two small buttons. At the main menu
            // it holds the profile panel: the button is drawn left of that instead (a copy would be a second profile shield).
            GameInstance game = UnityGameInstance.BattleTechGame;
            bool gameCorner = game != null && (game.Combat != null || game.Simulation != null);
            if (row.Count == 0 || !gameCorner || CopyOnHold)
            {
                Drop();
                CoopRules.Box d = row.Count == 0 ? CoopRules.CornerFallback(Screen.width, Screen.height) : CoopRules.LeftOfPanel(row[0], Screen.height);
                _drawnArea = new Rect(d.X, d.Y, d.W, d.H);
                return;
            }
            RectTransform first = buttons[boxes.IndexOf(row[0])], model = first;
            float least = float.MaxValue;
            foreach (CoopRules.Box b in row)
                if (b.W * b.H < least) { least = b.W * b.H; model = buttons[boxes.IndexOf(b)]; }
            if (model != _model || _copy == null) { Drop(); Copy(model); }
            _first = first; // after Drop, which clears it
            FindObstacles(row);
        }

        /// <summary>The game's solid panels level with the row, left of it (raycast targets: what a click would hit), so the
        /// copy never sits under one. Not the row's buttons, not our copy, nothing a quarter of the screen wide.</summary>
        void FindObstacles(List<CoopRules.Box> row)
        {
            _obstacles.Clear();
            float top = float.MaxValue, bottom = float.MinValue;
            foreach (CoopRules.Box b in row) { top = Mathf.Min(top, b.Y); bottom = Mathf.Max(bottom, b.Bottom); }
            Canvas canvas = _first.GetComponentInParent<Canvas>();
            canvas = canvas != null ? canvas.rootCanvas : null;
            if (canvas == null) return;
            foreach (Graphic g in canvas.GetComponentsInChildren<Graphic>(false))
            {
                if (g == null || !g.raycastTarget || !g.isActiveAndEnabled || g.color.a <= 0.01f) continue;
                Transform t = g.transform;
                if ((_copy != null && t.IsChildOf(_copy.transform)) || t.IsChildOf(_first) || t.IsChildOf(_model)) continue;
                Rect r = ScreenRect(g.rectTransform);
                if (r.width > Screen.width * 0.25f || r.height > Screen.height * 0.15f || r.yMax <= top || r.y >= bottom || r.x >= row[0].X) continue;
                _obstacles.Add(new CoopRules.Box(r.x, r.y, r.width, r.height));
            }
        }

        /// <summary>Copies the game's button beside it: our icon in place of the game's, the game's click and tooltip off.</summary>
        void Copy(RectTransform model)
        {
            _model = model;
            _copy = Instantiate(model.gameObject, model.parent, false);
            _copy.name = "Mods.BattletechUCU.SeamlessCoop.Button";
            foreach (Component c in _copy.GetComponentsInChildren<Component>(true))
                if (c != null && c.GetType().Name.IndexOf("Tooltip", StringComparison.Ordinal) >= 0) Destroy(c);
            LayoutElement layout = _copy.GetComponent<LayoutElement>();
            if (layout == null) layout = _copy.AddComponent<LayoutElement>();
            layout.ignoreLayout = true;
            foreach (HBSButtonBase b in _copy.GetComponentsInChildren<HBSButtonBase>(true))
            {
                b.OnClicked = new UnityEvent();
                b.OnDoubleClicked = new UnityEvent();
                // Its saved hover/press listeners that reach outside the copy (the game's real panel) are switched off.
                if (StateChange?.GetValue(b) is UnityEventBase changed)
                    for (int i = 0; i < changed.GetPersistentEventCount(); i++)
                    {
                        UnityEngine.Object target = changed.GetPersistentTarget(i);
                        Transform at = (target as Component)?.transform ?? (target as GameObject)?.transform;
                        if (target != null && (at == null || !at.IsChildOf(_copy.transform))) changed.SetPersistentListenerState(i, UnityEventCallState.Off);
                    }
            }
            _copyButton = _copy.GetComponent<HBSButtonBase>();
            if (_copyButton == null) throw new InvalidOperationException("the copied button has no HBSButtonBase");
            _copyButton.OnClicked.AddListener(SeamlessCoopScreen.Toggle);
            _shownOpen = false;
            _copyButton.SetState(ButtonState.Enabled);

            // Its text off; its icon (the smallest picture under it) swapped for ours.
            Graphic icon = null;
            float least = float.MaxValue;
            var pictures = new List<Graphic>();
            foreach (Graphic g in _copy.GetComponentsInChildren<Graphic>(true))
            {
                if (g.GetType().Name.IndexOf("Text", StringComparison.Ordinal) >= 0) { g.enabled = false; continue; }
                pictures.Add(g);
            }
            foreach (Graphic g in pictures)
            {
                if (pictures.Count > 1 && g.gameObject == _copy) continue; // the root is the button's back
                float area = g.rectTransform.rect.width * g.rectTransform.rect.height;
                if (area < least) { least = area; icon = g; }
            }
            if (icon is Image image)
            {
                image.sprite = IconSprite;
                image.type = Image.Type.Simple;
                image.preserveAspect = true;
                _ourIcon = image;
            }
            else if (icon != null)
            {
                // An SVG or other picture: hidden, ours on top in the same place, following its colour (hover and press).
                icon.enabled = false;
                var go = new GameObject("Icon", typeof(RectTransform));
                go.transform.SetParent(icon.transform.parent, false);
                go.transform.SetSiblingIndex(icon.transform.GetSiblingIndex() + 1);
                var rt = (RectTransform)go.transform;
                RectTransform from = icon.rectTransform;
                rt.anchorMin = from.anchorMin; rt.anchorMax = from.anchorMax; rt.pivot = from.pivot;
                rt.anchoredPosition = from.anchoredPosition; rt.sizeDelta = from.sizeDelta; rt.localScale = from.localScale; rt.localRotation = from.localRotation;
                _ourIcon = go.AddComponent<Image>();
                _ourIcon.sprite = IconSprite;
                _ourIcon.preserveAspect = true;
                _ourIcon.raycastTarget = false;
                _followColour = icon;
                _ourIcon.color = icon.color;
            }
            _copy.SetActive(true);
            Log.Info("corner button: a copy of the game's " + model.name);
        }

        /// <summary>Puts the copy left of the row's first button, in screen pixels, through the canvas's own camera.</summary>
        void Place()
        {
            var row = new List<CoopRules.Box>();
            Rect mr = ScreenRect(_model), fr = ScreenRect(_first);
            row.Add(new CoopRules.Box(fr.x, fr.y, fr.width, fr.height));
            if (_model != _first) row.Add(new CoopRules.Box(mr.x, mr.y, mr.width, mr.height));
            CoopRules.Box target = CoopRules.LeftOfRow(row);
            float gutter = fr.x - target.Right; // the row's own gutter, kept past FUNDS and the like
            target = CoopRules.PastObstacles(target, gutter, _obstacles);
            var copyRt = (RectTransform)_copy.transform;
            Rect now = ScreenRect(copyRt);
            float dx = target.X - now.x, dy = target.Y - now.y;
            if (Mathf.Abs(dx) > 0.5f || Mathf.Abs(dy) > 0.5f)
            {
                Camera cam = CameraOf(copyRt);
                Vector2 sp = RectTransformUtility.WorldToScreenPoint(cam, copyRt.position) + new Vector2(dx, -dy); // GUI y runs down
                if (copyRt.parent is RectTransform parent && RectTransformUtility.ScreenPointToWorldPointInRectangle(parent, sp, cam, out Vector3 world))
                    copyRt.position = world;
                now = ScreenRect(copyRt);
            }
            Area = now;
        }

        void Drop()
        {
            if (_copy != null) Destroy(_copy);
            _copy = null; _copyButton = null; _model = null; _first = null; _followColour = null; _ourIcon = null;
        }

        static Rect Fallback()
        {
            CoopRules.Box b = CoopRules.CornerFallback(Screen.width, Screen.height);
            return new Rect(b.X, b.Y, b.W, b.H);
        }

        void OnGUI()
        {
            try
            {
                GameInstance game = UnityGameInstance.BattleTechGame;
                if (game?.Combat != null && Event.current.type == EventType.Repaint) { CoopLook.Begin(); PlayerIntents.DrawTargets(); }
                if (_copy != null || SeamlessCoopScreen.IsOpen || Area.width <= 0) return; // the open window draws it itself
                GUI.depth = -50;
                if (DrawIcon(Area)) SeamlessCoopScreen.Toggle();
            }
            catch (Exception e)
            {
                _failed = true; enabled = false;
                try { Drop(); } catch (Exception) { } // the copied button goes too: never left on screen, still opening the window
                Log.Error("the corner button failed and is off for this session", e);
            }
        }

        /// <summary>Draws the icon in r as the game's corner buttons look (dim until pointed at); true on a left click.</summary>
        internal static bool DrawIcon(Rect r)
        {
            Event e = Event.current;
            bool over = r.Contains(e.mousePosition);
            Color was = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, over ? 1f : 0.75f);
            GUI.DrawTexture(r, Icon, ScaleMode.ScaleToFit, true);
            GUI.color = was;
            if (e.type == EventType.MouseDown && e.button == 0 && over) { e.Use(); return true; }
            return false;
        }

        static Camera CameraOf(RectTransform rt)
        {
            Canvas canvas = rt.GetComponentInParent<Canvas>();
            canvas = canvas != null ? canvas.rootCanvas : null;
            return canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        }

        /// <summary>A uGUI element's rectangle on screen, in GUI coordinates (y down).</summary>
        internal static Rect ScreenRect(RectTransform rt)
        {
            Camera cam = CameraOf(rt);
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
            foreach (Vector3 c in corners)
            {
                Vector2 sp = RectTransformUtility.WorldToScreenPoint(cam, c);
                float gy = Screen.height - sp.y;
                x0 = Mathf.Min(x0, sp.x); x1 = Mathf.Max(x1, sp.x); y0 = Mathf.Min(y0, gy); y1 = Mathf.Max(y1, gy);
            }
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }
    }
}
