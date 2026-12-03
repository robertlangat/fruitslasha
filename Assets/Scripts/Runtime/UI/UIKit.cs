using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FruitSlasha
{
    /// <summary>Small helpers for building the uGUI interface from code.</summary>
    public static class UIKit
    {
        public static Font Display;
        public static Font Body;
        public static Sprite Round;
        public static Sprite White;

        public static void Init(VisualLibrary lib)
        {
            Display = Resources.Load<Font>("Fonts/ArchivoBlack-Regular");
            Body = Resources.Load<Font>("Fonts/Montserrat");
            var fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (Display == null) Display = fallback;
            if (Body == null) Body = fallback;
            Round = lib.Round;
            White = lib.White;
        }

        public static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5; // UI
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static void Stretch(RectTransform rt, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        public static void Anchor(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        public static Image MakeImage(Transform parent, string name, Sprite sprite, Color color, bool sliced = false, bool raycast = false)
        {
            var rt = NewRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = raycast;
            if (sliced && sprite != null) img.type = Image.Type.Sliced;
            return img;
        }

        public static Text MakeText(Transform parent, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleCenter, bool display = false, bool outline = false)
        {
            var rt = NewRect("Text", parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = display ? Display : Body;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.supportRichText = false;
            if (!display) t.fontStyle = FontStyle.Bold;
            if (outline)
            {
                var o = rt.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(Palette.Ink.r, Palette.Ink.g, Palette.Ink.b, 0.9f);
                o.effectDistance = new Vector2(4f, -4f);
            }
            return t;
        }

        public static LayoutElement Size(Component c, float height = -1f, float width = -1f, float flexH = -1f)
        {
            var le = c.GetComponent<LayoutElement>();
            if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
            if (height >= 0f)
            {
                le.preferredHeight = height;
                le.minHeight = height;
            }
            if (width >= 0f)
            {
                le.preferredWidth = width;
                le.minWidth = width;
            }
            if (flexH >= 0f) le.flexibleHeight = flexH;
            return le;
        }

        public static void Spacer(Transform parent, float height = -1f, float flex = 1f)
        {
            var rt = NewRect("Spacer", parent);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            if (height >= 0f) le.preferredHeight = height;
            le.flexibleHeight = flex;
        }

        public static VerticalLayoutGroup VStack(RectTransform rt, float spacing, RectOffset padding, TextAnchor align = TextAnchor.UpperCenter)
        {
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = padding;
            v.childAlignment = align;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            return v;
        }

        public static HorizontalLayoutGroup HStack(RectTransform rt, float spacing, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childAlignment = align;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = true;
            h.childForceExpandHeight = true;
            return h;
        }

        public static Button MakeButton(Transform parent, string label, Color bg, Color fg, Action onClick, int fontSize = 54, float height = 150f)
        {
            var img = MakeImage(parent, label + "Button", Round, bg, true, true);
            var go = img.gameObject;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            colors.selectedColor = Color.white;
            colors.fadeDuration = 0.05f;
            btn.colors = colors;
            var nav = btn.navigation;
            nav.mode = Navigation.Mode.None;
            btn.navigation = nav;
            btn.onClick.AddListener(() =>
            {
                if (AudioManager.Instance != null) AudioManager.Instance.Play(Sfx.Click);
                onClick?.Invoke();
            });
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
            shadow.effectDistance = new Vector2(0f, -8f);
            go.AddComponent<PressScale>();
            if (!string.IsNullOrEmpty(label))
            {
                var t = MakeText(go.transform, label, fontSize, fg, TextAnchor.MiddleCenter, true);
                Stretch(t.rectTransform, 16f, 0f, 16f, 0f);
            }
            Size(img, height);
            return btn;
        }

        /// <summary>Vertical scroll view; returns the content transform to add children to.</summary>
        public static RectTransform MakeScroll(Transform parent, out ScrollRect scroll)
        {
            var view = NewRect("Scroll", parent);
            var bg = view.gameObject.AddComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0.001f);
            view.gameObject.AddComponent<RectMask2D>();
            scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 30f;
            var content = NewRect("Content", view);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = Vector2.zero;
            content.offsetMax = Vector2.zero;
            VStack(content, 22f, new RectOffset(10, 10, 10, 40));
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = content;
            scroll.viewport = view;
            Size(view, -1f, -1f, 1f);
            return content;
        }
    }

    /// <summary>Squash feedback when a button is pressed.</summary>
    public sealed class PressScale : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        float _target = 1f;

        public void OnPointerDown(PointerEventData e) => _target = 0.94f;
        public void OnPointerUp(PointerEventData e) => _target = 1f;
        public void OnPointerExit(PointerEventData e) => _target = 1f;

        void OnDisable()
        {
            _target = 1f;
            transform.localScale = Vector3.one;
        }

        void Update()
        {
            float s = Mathf.MoveTowards(transform.localScale.x, _target, Time.unscaledDeltaTime * 2.5f);
            transform.localScale = new Vector3(s, s, 1f);
        }
    }

    /// <summary>Keeps a RectTransform inside the device safe area (notches, rounded corners, nav bars).</summary>
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        /// <summary>Extra space reserved at the bottom (pixels), e.g. for an ad banner.</summary>
        public static float ExtraBottomPixels;

        RectTransform _rt;
        Rect _last;
        Vector2Int _lastSize;
        float _lastExtra = -1f;

        void Awake()
        {
            _rt = GetComponent<RectTransform>();
            Apply();
        }

        void Update()
        {
            if (Screen.safeArea != _last || Screen.width != _lastSize.x || Screen.height != _lastSize.y ||
                !Mathf.Approximately(_lastExtra, ExtraBottomPixels)) Apply();
        }

        void Apply()
        {
            var sa = Screen.safeArea;
            _last = sa;
            _lastSize = new Vector2Int(Screen.width, Screen.height);
            _lastExtra = ExtraBottomPixels;
            if (Screen.width <= 0 || Screen.height <= 0) return;
            // Reserve room for the banner on top of any bottom system inset.
            float bottom = sa.yMin + ExtraBottomPixels;
            sa.yMin = Mathf.Min(bottom, sa.yMax - 1f);
            var min = sa.position;
            var max = sa.position + sa.size;
            min.x /= Screen.width;
            min.y /= Screen.height;
            max.x /= Screen.width;
            max.y /= Screen.height;
            _rt.anchorMin = min;
            _rt.anchorMax = max;
            _rt.offsetMin = Vector2.zero;
            _rt.offsetMax = Vector2.zero;
        }
    }
}
