using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public partial class SygilUI
{
    enum MenuTab { Loadout, Items, Stats, Board, Options }
    static readonly string[] TabNames = { "LOADOUT", "ITEMS", "STATS", "BOARD", "OPTIONS" };

    CanvasGroup menuGroup;
    RectTransform menuColumn;
    RectTransform pageRoot;
    TMP_Text toastText;
    float toastTimer;
    readonly List<Image> tabImages = new List<Image>();
    readonly List<TMP_Text> tabLabels = new List<TMP_Text>();
    readonly List<MenuDropTarget> dropTargets = new List<MenuDropTarget>();
    Image ghost;
    DragPayload drag;
    bool dragging;
    bool menuOpen;
    bool menuDirty;
    MenuTab tab = MenuTab.Loadout;
    SigilInstance selSigil;
    RuneItem selRune;
    float bagScroll;
    bool optFlash = true;
    bool optTimer = true;
    List<LeaderboardRow> boardRows;
    bool boardStale = true;
    readonly LeaderboardFilter boardFilter = new LeaderboardFilter();
    float boardScroll;
    string lastExportPath;

    public DragPayload CurrentDrag { get { return drag; } }

    static void TL(RectTransform rt, float x, float y, float w, float h)
    {
        Place(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -y), new Vector2(w, h));
    }

    static Color Dim(float a = 0.75f)
    {
        Color c = SygilPalette.Cream;
        c.a = a;
        return c;
    }

    static bool PointerHeld()
    {
        Mouse m = Mouse.current;
        if (m != null && m.leftButton.isPressed) return true;
        Touchscreen t = Touchscreen.current;
        return t != null && t.primaryTouch.press.isPressed;
    }

    Button MakeClickable(Image img, UnityAction onClick)
    {
        img.raycastTarget = true;
        Button b = img.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        b.transition = Selectable.Transition.None;
        b.navigation = new Navigation { mode = Navigation.Mode.None };
        b.onClick.AddListener(onClick);
        return b;
    }

    MenuDragSource AddDrag(Image img, RuneItem rune, SigilInstance sigil)
    {
        MenuDragSource d = img.gameObject.AddComponent<MenuDragSource>();
        d.ui = this;
        d.rune = rune;
        d.sigil = sigil;
        return d;
    }

    MenuDropTarget AddDrop(Image img, Color baseColor, Color highlight,
                           System.Func<DragPayload, string> check, System.Action<DragPayload> onDrop)
    {
        img.raycastTarget = true;
        MenuDropTarget t = img.gameObject.AddComponent<MenuDropTarget>();
        t.ui = this;
        t.border = img;
        t.baseColor = baseColor;
        t.highlightColor = highlight;
        t.check = check;
        t.onDrop = onDrop;
        dropTargets.Add(t);
        return t;
    }

    public void BeginDrag(MenuDragSource src, PointerEventData e)
    {
        drag = new DragPayload { rune = src.rune, sigil = src.sigil };
        dragging = true;
        Color c;
        Sprite sp;
        if (drag.rune != null) { c = drag.rune.Def.color; sp = Markings.Get(drag.rune.Name); }
        else { c = drag.sigil.def.color; sp = Markings.Get(drag.sigil.def.name); }

        Vector2 mid = new Vector2(0.5f, 0.5f);
        ghost = NewImage("DragGhost", menuGroup.transform, circleSprite, c, false);
        Place(ghost.rectTransform, mid, mid, Vector2.zero, new Vector2(130f, 130f));
        Image gi = NewImage("Glyph", ghost.transform, sp, Plum, false);
        gi.preserveAspect = true;
        Stretch(gi.rectTransform, 22f, 22f, 22f, 22f);
        DragMove(e);
        foreach (MenuDropTarget t in dropTargets)
            if (t != null) t.SetHighlight(t.Check(drag) == null);
    }

    public void DragMove(PointerEventData e)
    {
        if (ghost == null) return;
        Vector2 lp;
        RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)menuGroup.transform, e.position, null, out lp);
        ghost.rectTransform.anchoredPosition = lp;
    }

    public void EndDrag()
    {
        dragging = false;
        drag = new DragPayload();
        if (ghost != null) Destroy(ghost.gameObject);
        ghost = null;
        foreach (MenuDropTarget t in dropTargets)
            if (t != null) t.SetHighlight(false);
    }

    public void Toast(string message)
    {
        if (toastText == null) return;
        toastText.text = message;
        toastTimer = 2.2f;
    }

    void BuildMenuButton(RectTransform hud)
    {
        Image btn = NewImage("MenuButton", hud, circleSprite, Dusk, false);
        Place(btn.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -150f), new Vector2(112f, 112f));
        Image icon = NewImage("Icon", btn.transform, Markings.Get("Menu"), SygilPalette.Cream, false);
        Stretch(icon.rectTransform, 20f, 20f, 20f, 20f);
        icon.preserveAspect = true;
        MakeClickable(btn, ToggleMenu);
    }

    void BuildMenu(RectTransform canvas)
    {
        Image bg = NewImage("MenuOverlay", canvas, null, new Color(Plum.r, Plum.g, Plum.b, 0.97f), false);
        bg.raycastTarget = true;
        Stretch(bg.rectTransform);
        menuGroup = bg.gameObject.AddComponent<CanvasGroup>();
        menuGroup.alpha = 0f;
        menuGroup.interactable = false;
        menuGroup.blocksRaycasts = false;

        RectTransform safe = NewRect("MenuSafe", bg.transform);
        Rect sa = Screen.safeArea;
        safe.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
        safe.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
        safe.offsetMin = Vector2.zero;
        safe.offsetMax = Vector2.zero;

        menuColumn = NewRect("Column", safe);
        Place(menuColumn, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1000f, 1800f));

        TMP_Text title = NewText("MenuTitle", menuColumn, "PAUSED", 72, SygilPalette.Butter, TextAlignmentOptions.MidlineLeft, true);
        TL(title.rectTransform, 0f, 40f, 600f, 100f);

        Image close = NewImage("Close", menuColumn, circleSprite, Dusk, false);
        TL(close.rectTransform, 890f, 38f, 110f, 110f);
        Image closeIcon = NewImage("Icon", close.transform, Markings.Get("Close"), SygilPalette.Cream, false);
        closeIcon.preserveAspect = true;
        Stretch(closeIcon.rectTransform, 22f, 22f, 22f, 22f);
        MakeClickable(close, CloseMenu);

        for (int i = 0; i < TabNames.Length; i++)
        {
            int index = i;
            Image t = NewImage("Tab" + TabNames[i], menuColumn, smallSprite, Dusk, true);
            TL(t.rectTransform, i * 202f, 170f, 190f, 84f);
            TMP_Text label = NewText("Label", t.transform, TabNames[i], 32, SygilPalette.Cream, TextAlignmentOptions.Center, true);
            Stretch(label.rectTransform, 6f, 0f, 6f, 0f);
            label.enableAutoSizing = true;
            label.fontSizeMin = 18f;
            label.fontSizeMax = 32f;
            MakeClickable(t, () => SetTab((MenuTab)index));
            tabImages.Add(t);
            tabLabels.Add(label);
        }

        pageRoot = NewRect("Page", menuColumn);
        TL(pageRoot, 0f, 290f, 1000f, 1500f);

        toastText = NewText("Toast", safe, "", 34, SygilPalette.Butter, TextAlignmentOptions.Center, true);
        Place(toastText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(960f, 60f));
    }

    void ToggleMenu()
    {
        if (menuOpen) CloseMenu();
        else OpenMenu();
    }

    void OpenMenu()
    {
        if (open || menuOpen) return;
        menuOpen = true;
        boardStale = true;
        Time.timeScale = 0f;
        menuGroup.interactable = true;
        menuGroup.blocksRaycasts = true;
        menuDirty = true;
    }

    void CloseMenu()
    {
        if (!menuOpen) return;
        if (dragging) EndDrag();
        menuOpen = false;
        menuGroup.interactable = false;
        menuGroup.blocksRaycasts = false;
        Time.timeScale = open ? 0f : 1f;
        menuDirty = true;
    }

    void MenuUpdate(float dt)
    {
        menuGroup.alpha = Mathf.MoveTowards(menuGroup.alpha, menuOpen ? 1f : 0f, dt * 8f);
        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.escapeKey.wasPressedThisFrame) ToggleMenu();
            if (menuOpen)
            {
                if (kb.digit1Key.wasPressedThisFrame) SetTab(MenuTab.Loadout);
                if (kb.digit2Key.wasPressedThisFrame) SetTab(MenuTab.Items);
                if (kb.digit3Key.wasPressedThisFrame) SetTab(MenuTab.Stats);
                if (kb.digit4Key.wasPressedThisFrame) SetTab(MenuTab.Board);
                if (kb.digit5Key.wasPressedThisFrame) SetTab(MenuTab.Options);
            }
        }
        Gamepad pad = Gamepad.current;
        if (pad != null && pad.startButton.wasPressedThisFrame) ToggleMenu();

        if (dragging && !PointerHeld()) EndDrag();
        if (menuDirty && !dragging)
        {
            menuDirty = false;
            RebuildMenu();
        }

        if (toastTimer > 0f) toastTimer -= dt;
        Color tc = SygilPalette.Butter;
        tc.a = Mathf.Clamp01(toastTimer / 0.4f);
        toastText.color = tc;
    }

    void OnCasterChanged()
    {
        if (menuOpen) menuDirty = true;
    }

    void RefreshMenu()
    {
        menuDirty = true;
    }

    void SetTab(MenuTab t)
    {
        tab = t;
        if (t == MenuTab.Board) boardStale = true;
        selRune = null;
        menuDirty = true;
    }

    void RebuildMenu()
    {
        if (pageRoot == null) return;
        dropTargets.Clear();
        for (int i = 0; i < tabImages.Count; i++)
        {
            bool on = (int)tab == i;
            tabImages[i].color = on ? SygilPalette.Butter : Dusk;
            tabLabels[i].color = on ? Plum : SygilPalette.Cream;
        }
        for (int i = pageRoot.childCount - 1; i >= 0; i--)
        {
            GameObject g = pageRoot.GetChild(i).gameObject;
            g.SetActive(false);
            Destroy(g);
        }
        if (!menuOpen) return;
        switch (tab)
        {
            case MenuTab.Loadout: BuildLoadoutPage(); break;
            case MenuTab.Items: BuildItemsPage(); break;
            case MenuTab.Stats: BuildStatsPage(); break;
            case MenuTab.Board: BuildBoardPage(); break;
            default: BuildOptionsPage(); break;
        }
    }

    TMP_Text PageText(string text, float x, float y, float w, float h, float size, Color color,
                      TextAlignmentOptions align, bool bold, Transform parent = null)
    {
        TMP_Text t = NewText("Text", parent != null ? parent : pageRoot, text, size, color, align, bold);
        TL(t.rectTransform, x, y, w, h);
        return t;
    }

    Image Panel(float x, float y, float w, float h, Color color, Transform parent = null)
    {
        Image p = NewImage("Panel", parent != null ? parent : pageRoot, cardSprite, color, true);
        TL(p.rectTransform, x, y, w, h);
        return p;
    }

    Image ActionBtn(Transform parent, string label, float x, float y, float w, float h, bool enabled,
                    Color bg, Color fg, UnityAction onClick)
    {
        float a = enabled ? 1f : 0.35f;
        bg.a = a;
        fg.a = a;
        Image img = NewImage(label + "Btn", parent, cardSprite, bg, true);
        TL(img.rectTransform, x, y, w, h);
        TMP_Text t = NewText("Label", img.transform, label, 32, fg, TextAlignmentOptions.Center, true);
        Stretch(t.rectTransform, 12f, 0f, 12f, 0f);
        t.enableAutoSizing = true;
        t.fontSizeMin = 16f;
        t.fontSizeMax = 32f;
        if (enabled) MakeClickable(img, onClick);
        return img;
    }

    void ValidateSelection()
    {
        if (selSigil != null && !caster.Owned.Contains(selSigil)) selSigil = null;
        if (selSigil == null && caster.Owned.Count > 0) selSigil = caster.Owned[0];
        if (selRune != null && !caster.RuneBag.Contains(selRune) && caster.OwnerOf(selRune) == null) selRune = null;
    }

    static bool HasRuneKind(SigilInstance s, RuneKind kind)
    {
        foreach (RuneItem r in s.runes) if (r.kind == kind) return true;
        return false;
    }

    string EquipCheck(RuneItem r, SigilInstance target)
    {
        if (r == null || target == null) return "Drop runes on a sigil";
        if (caster.OwnerOf(r) == target) return "Already on this sigil";
        if (target.runes.Count >= target.RuneSlots) return target.def.name + " has no free rune slot";
        if (HasRuneKind(target, r.kind)) return target.def.name + " already has " + r.Name;
        return null;
    }

    void DoEquip(RuneItem r, SigilInstance target)
    {
        SigilInstance owner = caster.OwnerOf(r);
        if (owner != null) caster.Unequip(r, owner);
        caster.Equip(r, target);
        selSigil = target;
        selRune = r;
    }

    void SigilTile(SigilInstance s, float x, float y, float w, float h)
    {
        bool sel = s == selSigil;
        Color baseCol = sel ? s.def.color : new Color(1f, 1f, 1f, 0.12f);
        Image border = NewImage("SigilTile", pageRoot, cardSprite, baseCol, true);
        TL(border.rectTransform, x, y, w, h);
        Image inner = NewImage("Inner", border.transform, cardSprite, Dusk, true);
        Stretch(inner.rectTransform, 5f, 5f, 5f, 5f);

        float gs = w * 0.58f;
        Image badge = NewImage("Badge", inner.transform, circleSprite, s.def.color, false);
        Place(badge.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(gs, gs));
        Image glyph = NewImage("Glyph", badge.transform, Markings.Get(s.def.name), Plum, false);
        glyph.preserveAspect = true;
        Stretch(glyph.rectTransform, gs * 0.16f, gs * 0.16f, gs * 0.16f, gs * 0.16f);

        TMP_Text lv = NewText("Lv", inner.transform, "Lv " + s.level, 28, SygilPalette.Cream, TextAlignmentOptions.Center, true);
        Place(lv.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(w, 36f));

        int slots = s.RuneSlots;
        float pip = 16f, gap = 6f;
        float total = slots * pip + (slots - 1) * gap;
        for (int i = 0; i < slots; i++)
        {
            Color pc = i < s.runes.Count ? s.runes[i].Def.color : new Color(1f, 1f, 1f, 0.22f);
            Image dot = NewImage("Pip", inner.transform, circleSprite, pc, false);
            Place(dot.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                  new Vector2(-total * 0.5f + pip * 0.5f + i * (pip + gap), 58f), new Vector2(pip, pip));
        }
        MakeClickable(border, () => { selSigil = s; RefreshMenu(); });
        AddDrag(border, null, s);
        AddDrop(border, baseCol, SygilPalette.Butter,
            p => p.rune != null ? EquipCheck(p.rune, s) : (p.sigil == s ? "Same sigil" : null),
            p =>
            {
                if (p.rune != null) DoEquip(p.rune, s);
                else caster.Swap(p.sigil, s);
            });
    }

    void EmptyTile(float x, float y, float w, float h)
    {
        Image b = NewImage("EmptyTile", pageRoot, cardSprite, new Color(1f, 1f, 1f, 0.07f), true);
        TL(b.rectTransform, x, y, w, h);
        TMP_Text t = NewText("Text", b.transform, "empty", 26, Dim(0.35f), TextAlignmentOptions.Center, false);
        Stretch(t.rectTransform);
    }

    void RuneTile(Transform parent, RuneItem r, float x, float y, float size, bool inBag)
    {
        bool sel = r == selRune;
        Color c = r.Def.color;
        Color baseCol = sel ? c : new Color(1f, 1f, 1f, 0.12f);
        Image border = NewImage("RuneTile", parent, cardSprite, baseCol, true);
        TL(border.rectTransform, x, y, size, size);
        Image inner = NewImage("Inner", border.transform, cardSprite, Dusk, true);
        Stretch(inner.rectTransform, 5f, 5f, 5f, 5f);
        Image glyph = NewImage("Glyph", inner.transform, Markings.Get(r.Name), c, false);
        glyph.preserveAspect = true;
        Stretch(glyph.rectTransform, size * 0.14f, size * 0.26f, size * 0.14f, size * 0.1f);
        for (int i = 0; i < RuneLibrary.MaxLevel; i++)
        {
            Image dot = NewImage("Pip", inner.transform, circleSprite, i < r.level ? c : new Color(1f, 1f, 1f, 0.2f), false);
            Place(dot.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                  new Vector2((i - 1) * 20f, size * 0.09f), new Vector2(13f, 13f));
        }
        MakeClickable(border, () => { selRune = r; RefreshMenu(); });
        AddDrag(border, r, null);
        if (!inBag) return;
        AddDrop(border, baseCol, SygilPalette.Butter,
            p =>
            {
                if (p.rune == null) return "Only runes combine";
                if (p.rune == r) return "That is the same rune";
                if (caster.OwnerOf(p.rune) != null) return "Drop it in the bag first";
                if (p.rune.kind != r.kind || p.rune.level != r.level) return "Needs the same rune at the same level";
                if (r.level >= RuneLibrary.MaxLevel) return "Already max level";
                return null;
            },
            p =>
            {
                caster.CombineInto(r, p.rune);
                selRune = r;
            });
    }

    void EmptySlot(Transform parent, float x, float y, float size)
    {
        Image b = NewImage("EmptySlot", parent, cardSprite, new Color(1f, 1f, 1f, 0.07f), true);
        TL(b.rectTransform, x, y, size, size);
        TMP_Text t = NewText("Plus", b.transform, "+", 54, Dim(0.3f), TextAlignmentOptions.Center, true);
        Stretch(t.rectTransform);
    }

    string StatLine(SigilInstance s)
    {
        SigilKind k = s.def.kind;
        List<string> parts = new List<string>();
        if (k != SigilKind.Veil && k != SigilKind.Reprise && k != SigilKind.MagicCircle)
            parts.Add("Damage " + caster.DamageOf(s).ToString("0.0"));
        if (k != SigilKind.Spirit)
            parts.Add("Every " + caster.CooldownOf(s).ToString("0.0") + "s");
        int count = caster.CountOf(s);
        if (count > 1) parts.Add("Count " + count);
        return string.Join("    ", parts);
    }

    void BuildLoadoutPage()
    {
        ValidateSelection();
        PageText("SIGIL BAR", 0f, 0f, 300f, 36f, 26f, Dim(), TextAlignmentOptions.MidlineLeft, true);

        int n = Mathf.Max(1, caster.MaxSigils);
        float gap = 20f;
        float tw = Mathf.Min(150f, (1000f - gap * (n - 1)) / n);
        float x0 = (1000f - (tw * n + gap * (n - 1))) * 0.5f;
        for (int i = 0; i < n; i++)
        {
            float x = x0 + i * (tw + gap);
            if (i < caster.Owned.Count) SigilTile(caster.Owned[i], x, 44f, tw, 180f);
            else EmptyTile(x, 44f, tw, 180f);
            if (i == 0) continue;
            Color lc = Dim(0.3f);
            float lh = 8f;
            if (i < caster.Owned.Count)
            {
                if (caster.LinkedByConduit(i - 1, i)) { lc = SygilPalette.Mint; lh = 12f; }
                else if (caster.LinkedByChain(i - 1)) { lc = SygilPalette.Butter; lh = 12f; }
            }
            Image link = NewImage("Link", pageRoot, smallSprite, lc, true);
            TL(link.rectTransform, x - gap, 44f + 90f - lh * 0.5f, gap, lh);
        }

        float y = 242f;
        if (selSigil != null)
        {
            BuildSigilPanel(y);
            y += 610f + 14f;
        }

        var bag = new List<RuneItem>(caster.RuneBag);
        bag.Sort((a, b) => a.kind != b.kind ? a.kind.CompareTo(b.kind) : b.level.CompareTo(a.level));
        int count = bag.Count;
        PageText("RUNES  " + count, 0f, y, 250f, 36f, 26f, Dim(), TextAlignmentOptions.MidlineLeft, true);
        bool anyPair = false;
        foreach (RuneItem r in bag) if (caster.CombinePartner(r) != null) anyPair = true;
        ActionBtn(pageRoot, "Combine all pairs", 700f, y - 8f, 300f, 52f, anyPair, SygilPalette.Butter, Plum,
                  () => Toast("Combined " + caster.CombineAll() + " pairs"));

        const int cols = 7;
        const float pitchX = 138f, pitchY = 126f;
        int totalRows = Mathf.Max(1, (count + cols - 1) / cols);
        int viewRows = Mathf.Clamp(totalRows, 1, 3);
        float viewH = viewRows * pitchY + 14f;
        float contentH = totalRows * pitchY + 12f;

        Image area = NewImage("BagArea", pageRoot, cardSprite, new Color(1f, 1f, 1f, 0.04f), true);
        TL(area.rectTransform, -8f, y + 44f, 1016f, viewH);
        AddDrop(area, new Color(1f, 1f, 1f, 0.04f), new Color(1f, 1f, 1f, 0.16f),
            p => (p.rune != null && caster.OwnerOf(p.rune) != null) ? null : "Drag equipped runes here to unequip",
            p => caster.Unequip(p.rune, caster.OwnerOf(p.rune)));

        RectTransform viewport = NewRect("Viewport", area.transform);
        Stretch(viewport, 8f, 4f, 48f, 4f);
        viewport.gameObject.AddComponent<RectMask2D>();
        RectTransform content = NewRect("Content", viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0f, 1f);
        content.sizeDelta = new Vector2(0f, contentH);
        content.anchoredPosition = new Vector2(0f, 0f);

        if (count == 0)
            PageText("Empty", 12f, 12f, 920f, 50f, 28f, Dim(0.45f), TextAlignmentOptions.MidlineLeft, false, content);
        for (int i = 0; i < count; i++)
            RuneTile(content, bag[i], (i % cols) * pitchX, 8f + (i / cols) * pitchY, 112f, true);

        Image track = NewImage("ScrollTrack", area.transform, smallSprite, new Color(1f, 1f, 1f, 0.10f), true);
        track.raycastTarget = true;
        RectTransform trt = track.rectTransform;
        trt.anchorMin = new Vector2(1f, 0f);
        trt.anchorMax = new Vector2(1f, 1f);
        trt.pivot = new Vector2(1f, 0.5f);
        trt.sizeDelta = new Vector2(24f, -16f);
        trt.anchoredPosition = new Vector2(-12f, 0f);
        RectTransform slide = NewRect("SlidingArea", trt);
        Stretch(slide, 0f, 0f, 0f, 0f);
        Image handle = NewImage("Handle", slide, smallSprite, count > cols * 3 ? SygilPalette.Butter : Dim(0.25f), true);
        handle.raycastTarget = true;
        handle.rectTransform.anchorMin = Vector2.zero;
        handle.rectTransform.anchorMax = Vector2.one;
        handle.rectTransform.offsetMin = Vector2.zero;
        handle.rectTransform.offsetMax = Vector2.zero;
        Scrollbar bar = track.gameObject.AddComponent<Scrollbar>();
        bar.handleRect = handle.rectTransform;
        bar.targetGraphic = handle;
        bar.direction = Scrollbar.Direction.BottomToTop;
        bar.transition = Selectable.Transition.None;
        bar.navigation = new Navigation { mode = Navigation.Mode.None };

        ScrollRect sr = area.gameObject.AddComponent<ScrollRect>();
        sr.viewport = viewport;
        sr.content = content;
        sr.horizontal = false;
        sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Clamped;
        sr.inertia = false;
        sr.scrollSensitivity = 45f;
        sr.verticalScrollbar = bar;
        sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

        float maxScroll = Mathf.Max(0f, contentH - (viewH - 8f));
        bagScroll = Mathf.Clamp(bagScroll, 0f, maxScroll);
        content.anchoredPosition = new Vector2(0f, bagScroll);
        if (maxScroll > 0f) bar.value = 1f - bagScroll / maxScroll;
        sr.onValueChanged.AddListener(v => { bagScroll = content.anchoredPosition.y; });

        BuildRunePanel(y + 44f + viewH + 20f);
    }

    void BuildSigilPanel(float y)
    {
        SigilInstance cur = selSigil;
        SigilDef d = cur.def;
        Image panel = Panel(0f, y, 1000f, 610f, Dusk);
        AddDrop(panel, Dusk, new Color32(0x3E, 0x32, 0x6E, 0xFF),
            p => p.rune != null ? EquipCheck(p.rune, cur) : "Drop runes here to equip them",
            p => { if (p.rune != null) DoEquip(p.rune, cur); });

        Image badge = NewImage("Badge", panel.transform, circleSprite, d.color, false);
        TL(badge.rectTransform, 28f, 24f, 124f, 124f);
        Image glyph = NewImage("Glyph", badge.transform, Markings.Get(d.name), Plum, false);
        glyph.preserveAspect = true;
        Stretch(glyph.rectTransform, 20f, 20f, 20f, 20f);

        PageText(d.name, 176f, 18f, 560f, 70f, 54f, SygilPalette.Cream, TextAlignmentOptions.MidlineLeft, true, panel.transform);
        PageText("Lv " + cur.level + " / " + SigilInstance.MaxLevel, 740f, 26f, 232f, 54f, 36f, d.color,
                 TextAlignmentOptions.MidlineRight, true, panel.transform);
        PageText(d.description, 176f, 86f, 790f, 84f, 28f, Dim(0.8f), TextAlignmentOptions.TopLeft, false, panel.transform);
        PageText(StatLine(cur), 28f, 176f, 944f, 36f, 26f, SygilPalette.Butter, TextAlignmentOptions.MidlineLeft, true, panel.transform);

        PageText("RUNE SLOTS", 28f, 224f, 400f, 32f, 24f, Dim(), TextAlignmentOptions.MidlineLeft, true, panel.transform);
        int slots = cur.RuneSlots;
        for (int i = 0; i < slots; i++)
        {
            float sx = 28f + i * 128f;
            if (i < cur.runes.Count) RuneTile(panel.transform, cur.runes[i], sx, 262f, 110f, false);
            else EmptySlot(panel.transform, sx, 262f, 110f);
        }
        if (cur.level < SigilInstance.MaxLevel && 1 + (cur.level + 2) / 2 > slots)
            PageText("+1 slot at next level", 28f, 378f, 500f, 28f, 21f, Dim(0.5f), TextAlignmentOptions.MidlineLeft, false, panel.transform);

        PageText("UPGRADES", 560f, 224f, 410f, 32f, 24f, Dim(), TextAlignmentOptions.MidlineLeft, true, panel.transform);
        for (int lv = 2; lv <= SigilInstance.MaxLevel; lv++)
        {
            SigilUpgrade up = SigilUpgrades.Get(d.kind, lv);
            bool got = cur.level >= lv;
            bool next = cur.level + 1 == lv;
            Color col = got ? SygilPalette.Cream : next ? SygilPalette.Butter : Dim(0.4f);
            string label = "Lv" + lv + "  " + (up != null ? up.title : "-");
            PageText(label, 560f, 262f + (lv - 2) * 34f, 410f, 34f, 24f, col, TextAlignmentOptions.MidlineLeft, got || next, panel.transform);
        }

        PageText("ACTIVE RUNE EFFECTS", 28f, 410f, 500f, 30f, 22f, Dim(), TextAlignmentOptions.MidlineLeft, true, panel.transform);
        List<string> effects = caster.RuneSummary(cur);
        string effectText = effects.Count > 0 ? string.Join("\n", effects) : "None";
        TMP_Text et = PageText(effectText, 28f, 442f, 944f, 84f, 24f, effects.Count > 0 ? SygilPalette.Cream : Dim(0.45f),
                               TextAlignmentOptions.TopLeft, false, panel.transform);
        et.enableAutoSizing = true;
        et.fontSizeMin = 15f;
        et.fontSizeMax = 24f;

        int idx = caster.Owned.IndexOf(cur);
        ActionBtn(panel.transform, "< Move", 28f, 536f, 200f, 60f, idx > 0, SygilPalette.Cream, Plum, () => caster.Move(cur, -1));
        ActionBtn(panel.transform, "Move >", 244f, 536f, 200f, 60f, idx < caster.Owned.Count - 1, SygilPalette.Cream, Plum, () => caster.Move(cur, 1));
        ActionBtn(panel.transform, "Unequip all", 460f, 536f, 260f, 60f, cur.runes.Count > 0, Dusk, SygilPalette.Cream, () =>
        {
            foreach (RuneItem r in new List<RuneItem>(cur.runes)) caster.Unequip(r, cur);
        });
    }

    void BuildRunePanel(float y)
    {
        Image panel = Panel(0f, y, 1000f, 260f, Dusk);
        if (selRune == null)
        {
            PageText("No rune selected", 28f, 22f, 944f, 60f, 28f, Dim(0.45f), TextAlignmentOptions.TopLeft, false, panel.transform);
            return;
        }
        RuneItem r = selRune;
        Color c = r.Def.color;
        Image badge = NewImage("Badge", panel.transform, circleSprite, c, false);
        TL(badge.rectTransform, 28f, 20f, 100f, 100f);
        Image glyph = NewImage("Glyph", badge.transform, Markings.Get(r.Name), Plum, false);
        glyph.preserveAspect = true;
        Stretch(glyph.rectTransform, 16f, 16f, 16f, 16f);

        PageText(r.Name + "  Lv " + r.level, 150f, 10f, 820f, 52f, 44f, SygilPalette.Cream, TextAlignmentOptions.MidlineLeft, true, panel.transform);
        PageText(r.Text, 150f, 62f, 820f, 66f, 28f, Dim(0.85f), TextAlignmentOptions.TopLeft, false, panel.transform);
        if (r.level < RuneLibrary.MaxLevel)
        {
            Color nc = c;
            nc.a = 0.85f;
            PageText("Lv " + (r.level + 1) + ": " + r.Def.levels[r.level], 150f, 124f, 820f, 56f, 24f, nc,
                     TextAlignmentOptions.TopLeft, false, panel.transform);
        }

        SigilInstance owner = caster.OwnerOf(r);
        SigilInstance target = selSigil;
        if (owner != null)
        {
            ActionBtn(panel.transform, "Unequip from " + owner.def.name, 28f, 192f, 470f, 58f, true,
                      SygilPalette.Cream, Plum, () => caster.Unequip(r, owner));
        }
        else
        {
            string why = EquipCheck(r, target);
            string label = target == null ? "Select a sigil" : why == null ? "Equip on " + target.def.name : why;
            ActionBtn(panel.transform, label, 28f, 192f, 470f, 58f, why == null, SygilPalette.Cream, Plum, () => DoEquip(r, target));
        }

        RuneItem partner = caster.CombinePartner(r);
        string combine;
        if (r.level >= RuneLibrary.MaxLevel) combine = "Max level";
        else if (partner != null) combine = "Combine into Lv " + (r.level + 1);
        else combine = "Need a twin to combine";
        ActionBtn(panel.transform, combine, 520f, 192f, 452f, 58f, partner != null, c, Plum, () => caster.Combine(r));
    }

    void BuildItemsPage()
    {
        PageText("ITEMS", 0f, 0f, 500f, 36f, 26f, Dim(), TextAlignmentOptions.MidlineLeft, true);
        PageText("Gold: " + ItemSystem.Gold, 500f, 0f, 500f, 36f, 26f, SygilPalette.Butter, TextAlignmentOptions.MidlineRight, true);
        List<ItemRow> owned = new List<ItemRow>();
        foreach (KeyValuePair<string, int> kv in ItemSystem.Owned)
        {
            ItemRow it = GameData.Item(kv.Key);
            if (it != null && it.itemType != "currency") owned.Add(it);
        }
        for (int i = 0; i < 12; i++)
        {
            float x = (i % 4) * 255f;
            float y = 50f + (i / 4) * 250f;
            if (i < owned.Count)
            {
                ItemRow it = owned[i];
                Color rc = ItemSystem.RarityColor(it.rarity);
                Image border = NewImage("ItemSlot", pageRoot, cardSprite, rc, true);
                TL(border.rectTransform, x, y, 235f, 230f);
                Image inner = NewImage("Inner", border.transform, cardSprite, Dusk, true);
                Stretch(inner.rectTransform, 5f, 5f, 5f, 5f);
                Image gem = NewImage("Gem", inner.transform, PropSprites.Gem, rc, false);
                gem.preserveAspect = true;
                Place(gem.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(64f, 64f));
                TMP_Text nm = PageText(it.name, 8f, 96f, 214f, 40f, 28f, SygilPalette.Cream, TextAlignmentOptions.Center, true, inner.transform);
                nm.enableAutoSizing = true; nm.fontSizeMin = 16f; nm.fontSizeMax = 28f;
                int have = ItemSystem.Count(it.itemKey);
                PageText(have > 1 ? "x" + have : it.rarity, 8f, 134f, 214f, 30f, 22f, rc, TextAlignmentOptions.Center, false, inner.transform);
                TMP_Text ds = PageText(it.description, 10f, 164f, 210f, 56f, 20f, Dim(0.6f), TextAlignmentOptions.Top, false, inner.transform);
                ds.enableAutoSizing = true; ds.fontSizeMin = 13f; ds.fontSizeMax = 20f;
                continue;
            }
            Image slot = NewImage("ItemSlot", pageRoot, cardSprite, new Color(1f, 1f, 1f, 0.06f), true);
            TL(slot.rectTransform, x, y, 235f, 230f);
            Image lockIcon = NewImage("Lock", slot.transform, Markings.Get("Lock"), Dim(0.25f), false);
            lockIcon.preserveAspect = true;
            Stretch(lockIcon.rectTransform, 62f, 62f, 62f, 62f);
        }
    }

    void BuildStatsPage()
    {
        int equipped = 0;
        foreach (SigilInstance s in caster.Owned) equipped += s.runes.Count;
        int sec = (int)elapsed;
        string[] labels =
        {
            "Level", "Time survived", "Health", "Regeneration", "Damage", "Cast speed", "Size and area",
            "Extra count", "Extra pierce", "Move speed", "Pickup range", "Sigils", "Runes", "Rerolls left", "Skips left"
        };
        string[] values =
        {
            xp.Level.ToString(),
            sec / 60 + ":" + (sec % 60).ToString("00"),
            Mathf.CeilToInt(health.Current) + " / " + Mathf.CeilToInt(health.Max),
            health.RegenPerSecond.ToString("0.0") + " / s",
            "x" + caster.DamageMultiplier.ToString("0.00"),
            "x" + (1f / Mathf.Max(0.05f, caster.CooldownMultiplier)).ToString("0.00"),
            "x" + caster.AreaMultiplier.ToString("0.00"),
            "+" + caster.CountBonus,
            "+" + caster.BonusPierce,
            "x" + mover.SpeedMultiplier.ToString("0.00"),
            xp.PickupRange.ToString("0.0"),
            caster.Owned.Count + " / " + caster.MaxSigils,
            equipped + " equipped, " + caster.RuneBag.Count + " in bag",
            refreshCharges.ToString(),
            skipCharges.ToString()
        };
        PageText("PASSIVES AND STATS", 0f, 0f, 700f, 36f, 26f, Dim(), TextAlignmentOptions.MidlineLeft, true);
        float h = labels.Length * 58f + 40f;
        Image panel = Panel(0f, 50f, 1000f, h, Dusk);
        TMP_Text left = PageText(string.Join("\n", labels), 36f, 20f, 460f, h - 20f, 36f,
                                 Dim(0.8f), TextAlignmentOptions.TopLeft, false, panel.transform);
        TMP_Text right = PageText(string.Join("\n", values), 480f, 20f, 484f, h - 20f, 36f,
                                  SygilPalette.Cream, TextAlignmentOptions.TopRight, true, panel.transform);
        left.lineSpacing = 22f;
        right.lineSpacing = 22f;
    }

    static string FormatTime(int seconds)
    {
        return seconds / 60 + ":" + (seconds % 60).ToString("00");
    }

    void BoardFilterChanged()
    {
        boardStale = true;
        boardScroll = 0f;
        RefreshMenu();
    }

    void FilterChip(int slot, string label, bool active, UnityAction onClick)
    {
        ActionBtn(pageRoot, label, slot * 253f, 52f, 241f, 54f, true,
                  active ? SygilPalette.Butter : Dusk, active ? Plum : SygilPalette.Cream, onClick);
    }

    void ExportBoard(LeaderboardExport.Format format)
    {
        string path;
        Toast(LeaderboardExport.Save(boardRows, format, boardFilter, out path));
        if (path != null) lastExportPath = path;
        RefreshMenu();
    }

    RectTransform BuildScrollView(float x, float y, float w, float h, float contentH, float savedScroll, System.Action<float> onScroll)
    {
        Image area = NewImage("ScrollArea", pageRoot, cardSprite, new Color(1f, 1f, 1f, 0.04f), true);
        area.raycastTarget = true;
        TL(area.rectTransform, x, y, w, h);

        RectTransform viewport = NewRect("Viewport", area.transform);
        Stretch(viewport, 0f, 4f, 54f, 4f);
        viewport.gameObject.AddComponent<RectMask2D>();
        RectTransform content = NewRect("Content", viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0f, 1f);
        content.sizeDelta = new Vector2(0f, contentH);
        content.anchoredPosition = Vector2.zero;

        Image track = NewImage("ScrollTrack", area.transform, smallSprite, new Color(1f, 1f, 1f, 0.10f), true);
        track.raycastTarget = true;
        RectTransform trt = track.rectTransform;
        trt.anchorMin = new Vector2(1f, 0f);
        trt.anchorMax = new Vector2(1f, 1f);
        trt.pivot = new Vector2(1f, 0.5f);
        trt.sizeDelta = new Vector2(22f, -16f);
        trt.anchoredPosition = new Vector2(-12f, 0f);
        RectTransform slide = NewRect("SlidingArea", trt);
        Stretch(slide, 0f, 0f, 0f, 0f);
        float maxScroll = Mathf.Max(0f, contentH - (h - 8f));
        Image handle = NewImage("Handle", slide, smallSprite, maxScroll > 0f ? SygilPalette.Butter : Dim(0.25f), true);
        handle.raycastTarget = true;
        handle.rectTransform.anchorMin = Vector2.zero;
        handle.rectTransform.anchorMax = Vector2.one;
        handle.rectTransform.offsetMin = Vector2.zero;
        handle.rectTransform.offsetMax = Vector2.zero;
        Scrollbar bar = track.gameObject.AddComponent<Scrollbar>();
        bar.handleRect = handle.rectTransform;
        bar.targetGraphic = handle;
        bar.direction = Scrollbar.Direction.BottomToTop;
        bar.transition = Selectable.Transition.None;
        bar.navigation = new Navigation { mode = Navigation.Mode.None };

        ScrollRect sr = area.gameObject.AddComponent<ScrollRect>();
        sr.viewport = viewport;
        sr.content = content;
        sr.horizontal = false;
        sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Clamped;
        sr.inertia = false;
        sr.scrollSensitivity = 45f;
        sr.verticalScrollbar = bar;
        sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

        float scroll = Mathf.Clamp(savedScroll, 0f, maxScroll);
        content.anchoredPosition = new Vector2(0f, scroll);
        if (maxScroll > 0f) bar.value = 1f - scroll / maxScroll;
        sr.onValueChanged.AddListener(v => onScroll(content.anchoredPosition.y));
        return content;
    }

    void BuildBoardPage()
    {
        if (boardStale)
        {
            boardRows = RunRecorder.GetLeaderboard(boardFilter);
            boardStale = false;
        }
        int n = boardRows != null ? boardRows.Count : 0;

        PageText("LEADERBOARD", 0f, 0f, 260f, 38f, 26f, Dim(), TextAlignmentOptions.MidlineLeft, true);
        PageText(n + " runs", 260f, 0f, 200f, 38f, 22f, Dim(0.45f), TextAlignmentOptions.MidlineLeft, false);
        ActionBtn(pageRoot, "Refresh", 810f, -2f, 190f, 44f, true, Dusk, SygilPalette.Sky, () => { boardStale = true; RefreshMenu(); });

        FilterChip(0, "Result: " + boardFilter.OutcomeLabel, boardFilter.outcome != "",
                   () => { boardFilter.CycleOutcome(); BoardFilterChanged(); });
        FilterChip(1, "Player: " + (boardFilter.mineOnly ? "Me" : "All"), boardFilter.mineOnly,
                   () => { boardFilter.mineOnly = !boardFilter.mineOnly; BoardFilterChanged(); });
        FilterChip(2, "Period: " + boardFilter.DaysLabel, boardFilter.days != 0,
                   () => { boardFilter.CycleDays(); BoardFilterChanged(); });
        FilterChip(3, "Sort: " + boardFilter.SortLabel, boardFilter.sort != 0,
                   () => { boardFilter.CycleSort(); BoardFilterChanged(); });

        Image headerBg = Panel(0f, 118f, 1000f, 38f, new Color(0.11f, 0.08f, 0.20f, 0.95f));
        PageText("RANK", 12f, 0f, 80f, 38f, 19f, Dim(0.55f), TextAlignmentOptions.Center, true, headerBg.transform);
        PageText("PLAYER", 98f, 0f, 256f, 38f, 19f, Dim(0.55f), TextAlignmentOptions.MidlineLeft, true, headerBg.transform);
        PageText("TIME", 360f, 0f, 100f, 38f, 19f, Dim(0.55f), TextAlignmentOptions.Center, true, headerBg.transform);
        PageText("LEVEL", 464f, 0f, 90f, 38f, 19f, Dim(0.55f), TextAlignmentOptions.Center, true, headerBg.transform);
        PageText("KILLS", 558f, 0f, 90f, 38f, 19f, Dim(0.55f), TextAlignmentOptions.Center, true, headerBg.transform);
        PageText("BROKEN", 652f, 0f, 100f, 38f, 19f, Dim(0.55f), TextAlignmentOptions.Center, true, headerBg.transform);
        PageText("RESULT", 756f, 0f, 174f, 38f, 19f, Dim(0.55f), TextAlignmentOptions.Center, true, headerBg.transform);

        const float areaY = 162f, rowW = 942f, rowH = 104f, pitch = 112f;
        float viewH;
        if (n == 0)
        {
            viewH = 300f;
            Image box = Panel(0f, areaY, 1000f, viewH, Dusk);
            PageText(RunRecorder.BoardError ?? "No finished runs yet", 30f, 20f, 940f, 260f, 28f, Dim(0.65f),
                     TextAlignmentOptions.Center, false, box.transform);
        }
        else
        {
            float contentH = n * pitch + 8f;
            viewH = Mathf.Clamp(contentH + 8f, 360f, 780f);
            RectTransform content = BuildScrollView(0f, areaY, 1000f, viewH, contentH, boardScroll, v => boardScroll = v);

            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string me = RunRecorder.PlayerName;
            Color alt = Color.Lerp(Dusk, Plum, 0.28f);
            Color you = Color.Lerp(Dusk, SygilPalette.Butter, 0.18f);

            for (int i = 0; i < n; i++)
            {
                LeaderboardRow row = boardRows[i];
                bool mine = row.username == me;
                Color bgCol = mine ? you : (i % 2 == 0 ? Dusk : alt);
                Image card = Panel(0f, 6f + i * pitch, rowW, rowH, bgCol, content);

                Color rankCol = row.rank == 1 ? SygilPalette.Butter : row.rank == 2 ? SygilPalette.Sky
                              : row.rank == 3 ? SygilPalette.Mint : Dim(0.65f);
                if (row.rank <= 3 || mine)
                {
                    Image bar = NewImage("Accent", card.transform, smallSprite, row.rank <= 3 ? rankCol : SygilPalette.Butter, true);
                    TL(bar.rectTransform, 0f, 8f, 6f, rowH - 16f);
                }

                PageText("#" + row.rank, 12f, 2f, 80f, 56f, 30f, rankCol, TextAlignmentOptions.Center, true, card.transform);
                TMP_Text nm = PageText(mine ? row.username + " (you)" : row.username, 98f, 2f, 256f, 56f, 29f,
                                       mine ? SygilPalette.Butter : SygilPalette.Cream, TextAlignmentOptions.MidlineLeft, true, card.transform);
                nm.enableAutoSizing = true;
                nm.fontSizeMin = 16f;
                nm.fontSizeMax = 29f;
                PageText(FormatTime(row.durationSeconds), 360f, 2f, 100f, 56f, 29f, SygilPalette.Cream, TextAlignmentOptions.Center, true, card.transform);
                PageText("Lv " + row.playerLevel, 464f, 2f, 90f, 56f, 25f, Dim(0.85f), TextAlignmentOptions.Center, false, card.transform);
                PageText(row.enemiesKilled.ToString(), 558f, 2f, 90f, 56f, 25f, Dim(0.85f), TextAlignmentOptions.Center, false, card.transform);
                PageText(row.destroyablesBroken.ToString(), 652f, 2f, 100f, 56f, 25f, Dim(0.85f), TextAlignmentOptions.Center, false, card.transform);
                bool won = row.outcome == "won";
                PageText(won ? "WON" : row.outcome == "quit" ? "Quit" : "Died", 756f, 2f, 174f, 56f, 25f,
                         won ? SygilPalette.Mint : row.outcome == "quit" ? Dim(0.5f) : SygilPalette.Coral,
                         TextAlignmentOptions.Center, true, card.transform);

                Image sep = NewImage("Sep", card.transform, smallSprite, new Color(1f, 1f, 1f, 0.07f), true);
                TL(sep.rectTransform, 18f, 60f, rowW - 36f, 2f);

                string info = "HP " + row.maxHealth.ToString("0.#", inv) + "  |  " + row.sigilCount + " sigils, " + row.runeCount + " runes";
                if (!string.IsNullOrEmpty(row.sigils)) info += "  |  " + row.sigils;
                TMP_Text dt = PageText(info, 18f, 64f, 710f, 34f, 19f, Dim(0.58f), TextAlignmentOptions.MidlineLeft, false, card.transform);
                dt.enableAutoSizing = true;
                dt.fontSizeMin = 13f;
                dt.fontSizeMax = 19f;
                PageText(row.startedAt.ToString("MMM dd, HH:mm", inv), 736f, 64f, 188f, 34f, 18f, Dim(0.45f),
                         TextAlignmentOptions.MidlineRight, false, card.transform);
            }
        }

        float ey = areaY + viewH + 22f;
        PageText("EXPORT", 0f, ey, 200f, 32f, 24f, Dim(0.6f), TextAlignmentOptions.MidlineLeft, true);
        string[] names = { "TXT", "CSV", "XML", "JSON", "BIN" };
        for (int i = 0; i < names.Length; i++)
        {
            LeaderboardExport.Format fmt = (LeaderboardExport.Format)i;
            ActionBtn(pageRoot, names[i], i * 203f, ey + 38f, 188f, 68f, n > 0, Dusk, SygilPalette.Mint, () => ExportBoard(fmt));
        }
        if (!string.IsNullOrEmpty(lastExportPath))
        {
            TMP_Text lp = PageText("Saved: " + lastExportPath, 0f, ey + 114f, 1000f, 56f, 19f, Dim(0.55f), TextAlignmentOptions.TopLeft, false);
            lp.enableAutoSizing = true;
            lp.fontSizeMin = 12f;
            lp.fontSizeMax = 19f;
        }
    }

    void BuildOptionsPage()
    {
        PageText("OPTIONS", 0f, 0f, 500f, 36f, 26f, Dim(), TextAlignmentOptions.MidlineLeft, true);
        ActionBtn(pageRoot, "Resume", 0f, 50f, 1000f, 100f, true, SygilPalette.Butter, Plum, CloseMenu);
        ActionBtn(pageRoot, "Damage flash: " + (optFlash ? "ON" : "OFF"), 0f, 164f, 1000f, 90f, true, Dusk, SygilPalette.Cream,
                  () => { optFlash = !optFlash; RefreshMenu(); });
        ActionBtn(pageRoot, "Show timer: " + (optTimer ? "ON" : "OFF"), 0f, 268f, 1000f, 90f, true, Dusk, SygilPalette.Cream,
                  () => { optTimer = !optTimer; timerText.gameObject.SetActive(optTimer); RefreshMenu(); });
        ActionBtn(pageRoot, "Rune model tint: " + (caster.ShowRuneFx ? "ON" : "OFF"), 0f, 372f, 1000f, 90f, true, Dusk, SygilPalette.Cream,
                  () => { caster.ShowRuneFx = !caster.ShowRuneFx; RefreshMenu(); });
        ActionBtn(pageRoot, "Restart run", 0f, 490f, 1000f, 90f, true, SygilPalette.Coral, Plum, RestartRun);
        ActionBtn(pageRoot, "Quit game", 0f, 594f, 1000f, 90f, true, Dusk, SygilPalette.Cream, QuitGame);

        PageText("DEV TOOLS", 0f, 716f, 1000f, 36f, 24f, Dim(0.6f), TextAlignmentOptions.MidlineLeft, true);
        ActionBtn(pageRoot, "Give one of every rune", 0f, 762f, 490f, 80f, true, Dusk, SygilPalette.Mint, () =>
        {
            foreach (RuneKind k in System.Enum.GetValues(typeof(RuneKind))) caster.AddRune(k);
            Toast("Added " + RuneLibrary.KindCount + " runes to the bag");
        });
        ActionBtn(pageRoot, "Trigger a level-up", 510f, 762f, 490f, 80f, true, Dusk, SygilPalette.Mint, () =>
        {
            CloseMenu();
            HandleLevelUp(xp.Level);
        });
        ActionBtn(pageRoot, "Learn every sigil", 0f, 856f, 490f, 80f, true, Dusk, SygilPalette.Mint, () =>
        {
            foreach (SigilKind k in System.Enum.GetValues(typeof(SigilKind))) caster.Learn(k);
            Toast("Sigil bar filled");
        });
        ActionBtn(pageRoot, "Max out every sigil", 510f, 856f, 490f, 80f, true, Dusk, SygilPalette.Mint, () =>
        {
            foreach (SigilInstance s in new List<SigilInstance>(caster.Owned))
                while (caster.Upgrade(s.def.kind)) { }
            Toast("All owned sigils at max level");
        });
        PageText("DATABASE", 0f, 976f, 1000f, 36f, 24f, Dim(0.6f), TextAlignmentOptions.MidlineLeft, true);
        ActionBtn(pageRoot, "Save run to database", 0f, 1022f, 490f, 80f, true, Dusk, SygilPalette.Sky, () => Toast(RunRecorder.SaveNow()));
        ActionBtn(pageRoot, "Load last save", 510f, 1022f, 490f, 80f, true, Dusk, SygilPalette.Sky, () => { Toast(RunRecorder.LoadLast()); RefreshMenu(); });
        ActionBtn(pageRoot, "Delete last save", 0f, 1116f, 490f, 80f, true, Dusk, SygilPalette.Coral, () => Toast(RunRecorder.DeleteLastSave()));
        ActionBtn(pageRoot, "Test database CRUD", 510f, 1116f, 490f, 80f, true, Dusk, SygilPalette.Mint, () => Toast(RunRecorder.CrudTest()));
    }

    void RestartRun()
    {
        RunRecorder.EndRun("quit");
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}