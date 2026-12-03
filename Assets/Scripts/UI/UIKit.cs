using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

// Shared helpers for building the game's UI from code (main menu, pause menu, HUD).
// Shapes (circles, rings, rounded boxes) are generated here, so no image files are needed.
public static class UIKit
{
    // sunny toy town
    public static readonly Color Ink = Hex("1D1A2B");       // dark text
    public static readonly Color PanelDark = new Color(0.11f, 0.10f, 0.16f, 0.92f);
    public static readonly Color PanelMid = Hex("2B2740");
    public static readonly Color Cream = Hex("FFF6E5");
    public static readonly Color Sun = Hex("FFC845");
    public static readonly Color Orange = Hex("FF8A3D");
    public static readonly Color Red = Hex("F2545B");
    public static readonly Color Green = Hex("7BD389");
    public static readonly Color Teal = Hex("3FC1C9");
    public static readonly Color Muted = Hex("9A95AD");

    // font
    private static Font font;
    public static Font Font
    {
        get
        {
            if (font != null) return font;
            try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { font = null; }
            if (font == null) font = Font.CreateDynamicFontFromOSFont("Arial", 32);
            return font;
        }
    }

    // generated sprites
    private static Sprite circle, ring, thinRing, rounded, vignette, square;
    public static Sprite Circle => circle != null ? circle : (circle = MakeDisc(256, 0f));
    public static Sprite Ring => ring != null ? ring : (ring = MakeDisc(256, 0.80f));
    public static Sprite ThinRing => thinRing != null ? thinRing : (thinRing = MakeDisc(256, 0.93f));
    public static Sprite Rounded => rounded != null ? rounded : (rounded = MakeRounded(64, 18));
    public static Sprite Vignette => vignette != null ? vignette : (vignette = MakeVignette(256));
    public static Sprite Square => square != null ? square : (square = MakeRounded(8, 0));

    // A disc (innerRatio 0) or ring (innerRatio > 0) with soft edges
    private static Sprite MakeDisc(int size, float innerRatio)
    {
        var tex = NewTexture(size, size);
        var px = new Color32[size * size];
        float r = size * 0.5f, inner = r * innerRatio;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x + 0.5f - r) * (x + 0.5f - r) + (y + 0.5f - r) * (y + 0.5f - r));
                float a = Mathf.Clamp01(r - d);                         // soft outer edge
                if (innerRatio > 0f) a *= Mathf.Clamp01(d - inner);     // soft inner edge
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Sprite MakeRounded(int size, int radius)
    {
        var tex = NewTexture(size, size);
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                float a = radius > 0 ? Mathf.Clamp01(radius - d + 0.5f) : 1f;
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        tex.SetPixels32(px);
        tex.Apply();
        float b = Mathf.Max(radius, 1);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
    }

    // Clear in the middle, solid at the edges (used for the red "you got hit" flash)
    private static Sprite MakeVignette(int size)
    {
        var tex = NewTexture(size, size);
        var px = new Color32[size * size];
        float r = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x + 0.5f - r) * (x + 0.5f - r) + (y + 0.5f - r) * (y + 0.5f - r)) / (r * 1.414f);
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, d));
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    /// Vertical gradient (top color to bottom color), used for menu backgrounds
    public static Sprite MakeGradient(Color top, Color bottom)
    {
        const int h = 256;
        var tex = NewTexture(4, h);
        var px = new Color32[4 * h];
        for (int y = 0; y < h; y++)
        {
            Color c = Color.Lerp(bottom, top, y / (h - 1f));
            for (int x = 0; x < 4; x++) px[y * 4 + x] = c;
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, 4, h), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Texture2D NewTexture(int w, int h)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        return tex;
    }

    // building blocks
    public static Canvas CreateCanvas(string name, int sortingOrder)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        EnsureEventSystem();
        return canvas;
    }

    // Menus need an EventSystem for mouse/keyboard input
    public static void EnsureEventSystem()
    {
        if (UnityEngine.Object.FindFirstObjectByType<EventSystem>() != null) return;
        var go = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
        go.AddComponent<InputSystemUIInputModule>();
#else
        go.AddComponent<StandaloneInputModule>();
#endif
    }

    public static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    // Anchor + pivot at the same point, then offset by pos
    public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    public static RectTransform Center(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    public static RectTransform Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return rt;
    }

    public static Image Img(Transform parent, string name, Sprite sprite, Color color)
    {
        var rt = NewRect(name, parent);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        if (sprite != null && sprite.border != Vector4.zero) img.type = Image.Type.Sliced;
        return img;
    }

    public static Text Label(Transform parent, string text, int size, Color color,
                             TextAnchor align = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Bold)
    {
        var rt = NewRect("Text", parent);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = Font;
        t.text = text;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;
        t.alignment = align;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    // Text with a soft dark shadow so it reads on any background
    public static Text ShadowLabel(Transform parent, string text, int size, Color color,
                                   TextAnchor align = TextAnchor.MiddleCenter)
    {
        Text t = Label(parent, text, size, color, align);
        var sh = t.gameObject.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.45f);
        sh.effectDistance = new Vector2(3f, -3f);
        return t;
    }

    // Big rounded menu button
    public static Button MakeButton(Transform parent, string label, UnityAction onClick, float width = 460f, float height = 76f)
    {
        var rt = NewRect(label + " Button", parent);
        rt.sizeDelta = new Vector2(width, height);
        var le = rt.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = width;
        le.preferredHeight = height;

        var bg = rt.gameObject.AddComponent<Image>();
        bg.sprite = Rounded;
        bg.type = Image.Type.Sliced;
        bg.color = Color.white;

        var button = rt.gameObject.AddComponent<Button>();
        button.targetGraphic = bg;
        ColorBlock cb = button.colors;
        cb.normalColor = Cream;
        cb.highlightedColor = Sun;
        cb.selectedColor = Sun;
        cb.pressedColor = Orange;
        cb.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.5f);
        cb.colorMultiplier = 1f;
        cb.fadeDuration = 0.08f;
        button.colors = cb;
        if (onClick != null) button.onClick.AddListener(onClick);

        Text t = Label(rt, label.ToUpper(), 34, Ink);
        Stretch(t.rectTransform);

        rt.gameObject.AddComponent<UIButtonPop>();
        return button;
    }

    public static RectTransform Column(Transform parent, string name, float spacing)
    {
        var rt = NewRect(name, parent);
        var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = spacing;
        v.childAlignment = TextAnchor.MiddleCenter;
        v.childControlWidth = false;
        v.childControlHeight = false;
        v.childForceExpandWidth = false;
        v.childForceExpandHeight = false;
        return rt;
    }

    // A labeled slider row: "MASTER VOLUME  [=====o----]  80%"
    public static Slider MakeSlider(Transform parent, string label, float value, UnityAction<float> onChange)
    {
        var row = NewRect(label + " Row", parent);
        row.sizeDelta = new Vector2(760, 70);
        var le = row.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = 760; le.preferredHeight = 70;

        Text name = Label(row, label.ToUpper(), 28, Cream, TextAnchor.MiddleLeft);
        Place(name.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(300, 70));

        var sliderRt = NewRect("Slider", row);
        Place(sliderRt, new Vector2(1f, 0.5f), new Vector2(-110, 0), new Vector2(330, 36));
        var track = sliderRt.gameObject.AddComponent<Image>();
        track.sprite = Rounded; track.type = Image.Type.Sliced; track.color = PanelMid;

        var fillArea = NewRect("Fill Area", sliderRt);
        Stretch(fillArea);
        var fill = Img(fillArea, "Fill", Rounded, Sun);
        Stretch(fill.rectTransform);

        var handleArea = NewRect("Handle Area", sliderRt);
        Stretch(handleArea);
        handleArea.offsetMin = new Vector2(18, 0); handleArea.offsetMax = new Vector2(-18, 0);
        var handle = Img(handleArea, "Handle", Circle, Cream);
        handle.raycastTarget = true;
        handle.rectTransform.sizeDelta = new Vector2(44, 0);

        var slider = sliderRt.gameObject.AddComponent<Slider>();
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f; slider.maxValue = 1f;
        slider.value = value;
        ColorBlock cb = slider.colors;
        cb.highlightedColor = Sun; cb.selectedColor = Sun; cb.pressedColor = Orange;
        slider.colors = cb;

        Text valueText = Label(row, Mathf.RoundToInt(value * 100) + "%", 28, Sun, TextAnchor.MiddleRight);
        Place(valueText.rectTransform, new Vector2(1f, 0.5f), Vector2.zero, new Vector2(90, 70));

        slider.onValueChanged.AddListener(v =>
        {
            valueText.text = Mathf.RoundToInt(v * 100) + "%";
            onChange?.Invoke(v);
        });
        return slider;
    }

    // A row with a button that cycles through options when pressed: "SPEED UNITS   < KM/H >"
    public static Button MakeChoice(Transform parent, string label, string[] options, int index, Action<int> onChange)
    {
        var row = NewRect(label + " Row", parent);
        row.sizeDelta = new Vector2(760, 70);
        var le = row.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = 760; le.preferredHeight = 70;

        Text name = Label(row, label.ToUpper(), 28, Cream, TextAnchor.MiddleLeft);
        Place(name.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(300, 70));

        int current = Mathf.Clamp(index, 0, options.Length - 1);
        Button b = MakeButton(row, options[current], null, 330, 56);
        Place((RectTransform)b.transform, new Vector2(1f, 0.5f), new Vector2(-110, 0), new Vector2(330, 56));
        Text bText = b.GetComponentInChildren<Text>();
        bText.fontSize = 26;
        bText.text = "<  " + options[current].ToUpper() + "  >";

        b.onClick.AddListener(() =>
        {
            current = (current + 1) % options.Length;
            bText.text = "<  " + options[current].ToUpper() + "  >";
            onChange?.Invoke(current);
        });
        return b;
    }

    // Selects a button so keyboard/controller navigation works right away
    public static void Select(Selectable s)
    {
        if (s == null || EventSystem.current == null) return;
        EventSystem.current.SetSelectedGameObject(null);
        EventSystem.current.SetSelectedGameObject(s.gameObject);
    }

    // Keyboard helpers 
    public static bool EscapePressed()
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        var k = Keyboard.current;
        return k != null && k.escapeKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Escape);
#endif
    }

    public static bool PausePressed()
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        var k = Keyboard.current;
        return k != null && (k.escapeKey.wasPressedThisFrame || k.pKey.wasPressedThisFrame);
#else
        return Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P);
#endif
    }

    public static bool EnterPressed()
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        var k = Keyboard.current;
        return k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame);
#else
        return Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
#endif
    }

    public static bool AnyKeyOrClick()
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        bool key = Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame;
        bool click = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        return key || click;
#else
        return Input.anyKeyDown;
#endif
    }

    public static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out Color c);
        return c;
    }

    public static Color WithAlpha(Color c, float a) { c.a = a; return c; }
}
