using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class CompanionScribble : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler, ISubmitHandler
{
    enum Motion { Still, Back, Confirm, Hear, Customize, Left, Right, Tone }

    [SerializeField] RawImage fill;
    [SerializeField] RawImage ring;
    [SerializeField] Texture2D compactFill;
    [SerializeField] Texture2D compactRing;
    [SerializeField] Texture2D[] fillFrames;
    [SerializeField] Texture2D[] ringFrames;
    [SerializeField] Motion motion;
    [SerializeField] bool alwaysInk;
    [SerializeField] Image idleOutline;
    [SerializeField] Image idleTint;
    [SerializeField] RectTransform icon;
    [SerializeField] Image[] effects;
    [SerializeField] Image[] soundWaves;

    Button button;
    RectTransform rect;
    Vector2 rest;
    Vector2 iconRest;
    bool pointer;
    bool focused;
    bool pressed;
    bool picked;
    bool below;
    float ink;
    float hoverStart;
    float pressStart = -10f;
    float drawComplete;
    readonly Vector2[] splatter = { new(120, 46), new(-118, 40), new(150, -18), new(-150, -22),
        new(60, 62), new(-60, 60), new(96, -52), new(-94, -54) };

    void Awake()
    {
        button = GetComponent<Button>();
        rect = (RectTransform)transform;
        rest = rect.anchoredPosition;
        if (icon != null) iconRest = icon.anchoredPosition;
    }

    void OnEnable()
    {
        ink = alwaysInk || picked ? 10f : 0f;
        drawComplete = Time.unscaledTime - 0.42f;
        Render();
    }

    void OnDisable()
    {
        pointer = focused = pressed = false;
        pressStart = -10f;
        if (rect != null)
        {
            rect.anchoredPosition = rest;
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;
        }
    }

    public void SetTone(bool selected, bool passed)
    {
        if (selected && !picked) pressStart = Time.unscaledTime;
        picked = selected;
        below = passed;
    }

    public void Redraw()
    {
        ink = 0;
        drawComplete = Time.unscaledTime + 0.42f;
    }

    void Update()
    {
        bool active = button == null || button.IsInteractable();
        bool hover = active && (pointer || focused);
        float target = alwaysInk || picked || hover ? 10f : 0f;
        float previous = ink;
        ink = Mathf.MoveTowards(ink, target, Time.unscaledDeltaTime * (target > previous ? 24f : 24f * 2.2f));
        if (previous < 10f && ink == 10f) drawComplete = Time.unscaledTime;
        Render();
        Animate(hover);
    }

    void Render()
    {
        int drawn = Mathf.RoundToInt(ink);
        float elapsed = Time.unscaledTime - pressStart;
        bool stamp = motion == Motion.Confirm && elapsed < 0.52f;
        bool pressFrame = pressed || stamp;
        int ringFrame = drawn == 10 ? 10 + Mathf.FloorToInt(Mathf.Max(0, Time.unscaledTime - drawComplete) * 8f) % 3 : drawn;
        SetFrame(fill, compactFill, fillFrames, 12, pressFrame ? 11 : drawn);
        SetFrame(ring, compactRing, ringFrames, 13, ringFrame);
        if (idleOutline != null) idleOutline.enabled = drawn == 0 && !pressFrame;
        if (idleTint != null) idleTint.enabled = below && drawn == 0 && !pressFrame;
    }

    static void SetFrame(RawImage image, Texture2D strip, Texture2D[] frames, int count, int frame)
    {
        image.enabled = frame > 0;
        if (frame == 0) return;
        if (strip != null)
        {
            image.texture = strip;
            float inset = 0.5f / strip.width;
            image.uvRect = new Rect((float)frame / count + inset, 0, 1f / count - 2f * inset, 1);
        }
        else image.texture = frames[frame - 1];
    }

    void Animate(bool hover)
    {
        float now = Time.unscaledTime;
        float hovered = now - hoverStart;
        float elapsed = now - pressStart;
        Vector2 offset = pressed ? Vector2.down * 3 : Vector2.zero;
        Vector3 scale = pressed ? Vector3.one * .98f : Vector3.one;
        float angle = 0f;
        if (motion == Motion.Left || motion == Motion.Right)
        {
            float direction = motion == Motion.Left ? -1 : 1;
            if (elapsed < .4f)
            {
                float kick = Mathf.Sin(elapsed / .4f * Mathf.PI);
                offset.x += direction * 30 * kick;
                scale = new Vector3(1 - .15f * kick, 1 + .1f * kick, 1);
            }
            else if (hover)
                offset.x += direction * 11 * Pulse(hovered, .8f);
        }
        else if (motion == Motion.Tone)
        {
            if (picked)
            {
                float t = Mathf.Clamp01(elapsed / .5f);
                Vector3 stretch = new(1.34f, .8f, 1);
                Vector3 squash = new(.94f, 1.16f, 1);
                scale = t < .3f ? Vector3.Lerp(Vector3.one, stretch, t / .3f)
                    : t < .6f ? Vector3.Lerp(stretch, squash, (t - .3f) / .3f)
                    : Vector3.Lerp(squash, new Vector3(1.2f, 1.2f, 1), (t - .6f) / .4f);
                angle = -2 * Mathf.InverseLerp(.6f, 1f, t);
            }
            else if (hover)
            {
                scale = Vector3.one * 1.07f;
                angle = 4;
            }
        }
        else if (motion == Motion.Confirm)
        {
            if (elapsed < .4f)
            {
                float t = elapsed / .4f;
                float impact = Mathf.Sin(t * Mathf.PI);
                scale = Vector3.one * (Mathf.Lerp(1.04f, 1f, t) - .18f * impact);
                angle = 3 * impact;
            }
            else if (hover)
            {
                scale = Vector3.one * Mathf.Lerp(1f, 1.04f, Mathf.Clamp01(hovered / .75f));
                if (hovered < .75f) angle = 3f * Mathf.Sin(hovered * 32f);
            }
        }
        rect.anchoredPosition = rest + offset;
        rect.localScale = scale;
        rect.localRotation = Quaternion.Euler(0, 0, angle);
        AnimateIcon(hover, hovered);
        AnimateEffects(elapsed);
    }

    void AnimateIcon(bool hover, float elapsed)
    {
        if (icon == null) return;
        float pull = motion == Motion.Back ? (pressed ? 1.65f : hover ? Pulse(elapsed, .8f) : 0) : 0;
        float pencil = motion == Motion.Customize && hover ? Mathf.Sin(elapsed * 12.57f) : 0;
        icon.anchoredPosition = iconRest + new Vector2(-9 * pull + 3 * pencil, -2 * pencil);
        icon.localRotation = Quaternion.Euler(0, 0, 10 * pull + 12 * pencil);
        if (motion != Motion.Hear) return;
        icon.localScale = Vector3.one * (hover ? 1 + .12f * Pulse(elapsed, .45f) : 1f);
        for (int i = 0; i < soundWaves.Length; i++)
        {
            Color c = soundWaves[i].color;
            c.a = hover ? 1f - .85f * Pulse(Mathf.Max(0, elapsed - i * .2f), .9f) : 1f;
            soundWaves[i].color = c;
        }
    }

    void AnimateEffects(float elapsed)
    {
        for (int i = 0; i < effects.Length; i++)
        {
            Image effect = effects[i];
            float t = motion == Motion.Hear ? (elapsed - i * .18f) / .9f : elapsed / .55f;
            effect.enabled = t >= 0 && t < 1;
            if (!effect.enabled) continue;
            float eased = 1 - (1 - t) * (1 - t);
            Color c = effect.color;
            c.a = .9f * (1 - eased);
            effect.color = c;
            effect.rectTransform.localScale = Vector3.one *
                (motion == Motion.Hear ? Mathf.Lerp(.6f, 4.2f, eased) : Mathf.Lerp(.3f, 1.1f, eased));
            if (motion == Motion.Confirm) effect.rectTransform.anchoredPosition = splatter[i] * eased;
        }
    }

    static float Pulse(float time, float period) => .5f - .5f * Mathf.Cos(time * 2f * Mathf.PI / period);

    public void PlayPress() => pressStart = Time.unscaledTime;
    public void OnPointerEnter(PointerEventData _) { pointer = true; hoverStart = Time.unscaledTime; }
    public void OnPointerExit(PointerEventData _) { pointer = false; }
    public void OnPointerDown(PointerEventData e)
    {
        if (e.button == PointerEventData.InputButton.Left && button != null && button.IsInteractable())
            pressed = true;
    }
    public void OnPointerUp(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) pressed = false; }
    public void OnSelect(BaseEventData _) { focused = !pointer; hoverStart = Time.unscaledTime; }
    public void OnDeselect(BaseEventData _) { focused = false; }
    public void OnSubmit(BaseEventData _) { if (button != null && button.IsInteractable()) PlayPress(); }
}
