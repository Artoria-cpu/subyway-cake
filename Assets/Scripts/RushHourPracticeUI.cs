using UnityEngine;
using Label = UnityEngine.UI.Text;
using RawImage = UnityEngine.UI.RawImage;

// The practice strip and the damage caption use the same ink as the reaction panels.
internal sealed partial class RushHourScreens
{
    RectTransform lesson, keycap, direction, lossTag;
    CanvasGroup lessonOpacity, lossOpacity;
    Font practiceFont;
    Material practiceInk, damageInk;
    RawImage print, keyFace;
    readonly RawImage[] stops = new RawImage[3];
    Label prompt, key, damage;
    float entered, struck, damageAt = float.NegativeInfinity, damageDuration;
    int shownStep, shownSide, lost;
    bool withKeys;

    void BuildPractice(RectTransform screen)
    {
        var shader = Resources.Load<Shader>("PracticeInk");
        practiceFont = Font.CreateDynamicFontFromOSFont(new[] { "Impact", "Arial Black", "Liberation Sans" }, 76);
        practiceInk = new Material(shader);
        damageInk = new Material(shader);
        damageInk.SetFloat("_Damage", 1f);

        // Centre the pivot so a hit can tilt the whole strip without shifting its baseline.
        lesson = Area(screen, "Practice", 0, 540, 1120, 178);
        lesson.pivot = new Vector2(.5f, .5f);
        lesson.anchorMin = lesson.anchorMax = new Vector2(.5f, 1f);
        lessonOpacity = lesson.gameObject.AddComponent<CanvasGroup>();
        print = Box(lesson, "Printed frame", 0, 540, 1120, 178, Mint);
        print.material = practiceInk;
        Text(lesson, "Mode", "PRACTICE", 113, 512, 166, 27, Paper, TextAnchor.MiddleCenter);
        Box(lesson, "Practice route", 128, 560, 114, 5, Paper);
        for (int i = 0; i < stops.Length; i++)
        {
            var stop = Box(lesson, "Stop " + (i + 1), 0, 564, 40, 40, Paper, disc);
            stop.rectTransform.pivot = new Vector2(.5f, .5f);
            stop.rectTransform.anchoredPosition = new Vector2(128 + i * 57, -20);
            Text(stop.transform, "Step", (i + 1).ToString(), 0, 539, 40, 26, Ink, TextAnchor.MiddleCenter);
            stops[i] = stop;
        }

        prompt = Text(lesson, "Instruction", "", 0, 532, 700, 76, Ink, TextAnchor.MiddleCenter);
        prompt.font = practiceFont;
        prompt.fontStyle = FontStyle.Italic;
        prompt.horizontalOverflow = HorizontalWrapMode.Overflow;
        direction = WayfindingArrow(lesson, "Elbow direction", 0, 540, 0).rectTransform;
        direction.GetComponent<RawImage>().color = Ink;
        direction.sizeDelta = new Vector2(82, 82);

        keycap = Area(lesson, "Keyboard", 0, 540, 78, 78);
        keycap.pivot = new Vector2(.5f, .5f);
        Box(keycap, "Key shadow", 3, 546, 78, 78, Ink);
        Box(keycap, "Key outline", 0, 540, 78, 78, Ink);
        keyFace = Box(keycap, "Key face", 5, 540, 68, 68, Mint);
        key = Text(keycap, "Key", "", 0, 537, 78, 52, Ink, TextAnchor.MiddleCenter);
        key.font = practiceFont;
        key.fontStyle = FontStyle.Normal;

        var tag = Box(screen, "Cake damage", 0, 540, 310, 100, Orange);
        tag.material = damageInk;
        lossTag = tag.rectTransform;
        lossTag.pivot = new Vector2(.5f, .5f);
        lossOpacity = tag.gameObject.AddComponent<CanvasGroup>();
        damage = Text(lossTag, "Cake loss", "", 45, 531, 220, 46, Ink, TextAnchor.MiddleCenter);
        damage.font = practiceFont;
        damage.fontStyle = FontStyle.Italic;
        HidePractice();
    }

    void HidePractice()
    {
        damageAt = float.NegativeInfinity;
        shownStep = 0;
        if (lesson) lesson.gameObject.SetActive(false);
        if (lossTag) lossTag.gameObject.SetActive(false);
    }

    void SetMessage(int step, int side, bool keyboard)
    {
        shownStep = step;
        shownSide = side;
        withKeys = keyboard;
        bool elbow = step == 1;
        var accent = elbow ? (side < 0 ? Mint : Gold) : (step == 2 ? Orange : Coral);
        print.color = keyFace.color = accent;
        for (int i = 0; i < stops.Length; i++)
            stops[i].color = i + 1 == step ? accent : Paper;

        direction.gameObject.SetActive(elbow);
        keycap.gameObject.SetActive(keyboard);
        key.text = side < 0 ? "A" : "D";
        prompt.text = step switch
        {
            1 => side < 0 ? "LEFT ELBOW!" : "RIGHT ELBOW!",
            2 => "BUMPS HURT THE CAKE!",
            _ => "HARD ELBOWS CRUSH THE CAKE!"
        };
        float width = elbow ? (keyboard ? 402 : 508) : 624;
        float center = 660 - (elbow ? side * (keyboard ? 112 : 62) : 0);
        prompt.rectTransform.sizeDelta = new Vector2(width, 110);
        prompt.rectTransform.anchoredPosition = new Vector2(center - width / 2f, 8);
        // Fit a single line even when the OS substitutes a wider display face.
        var layout = prompt.GetGenerationSettings(new Vector2(2000, 110));
        layout.resizeTextForBestFit = false;
        layout.fontSize = 76;
        float needed = prompt.cachedTextGeneratorForLayout.GetPreferredWidth(prompt.text, layout) / prompt.pixelsPerUnit;
        prompt.fontSize = Mathf.FloorToInt(76 * Mathf.Min(1f, width / Mathf.Max(1, needed)));
        prompt.resizeTextForBestFit = false;
        direction.localRotation = Quaternion.Euler(0, 0, side < 0 ? 180 : 0);
        keycap.anchoredPosition = new Vector2(660 + side * 173, 4);
    }

    void DrawPractice(RushHourTutorial tutorial, float now)
    {
        int step = tutorial.Step, side = tutorial.Side;
        bool show = tutorial.Active && (step != 1 || tutorial.Ready || tutorial.Hit);
        lesson.gameObject.SetActive(show);
        if (!show)
        {
            shownStep = 0;
            return;
        }

        // Left and right share a step. A pad reconnect only changes the key hint.
        bool arriving = step != shownStep || side != shownSide;
        bool keyboard = step == 1 && (!pads || !pads.IsConnected);
        if (arriving)
        {
            entered = now;
            struck = float.PositiveInfinity;
        }
        if (arriving || keyboard != withKeys) SetMessage(step, side, keyboard);
        if (tutorial.Hit && struck > now) struck = now;

        float age = now - entered;
        float hitAge = now - struck;
        float punch = hitAge < 0f ? 0f : 1f - Mathf.SmoothStep(0, 1, hitAge / .19f);
        float exit = step == 1 ? Mathf.SmoothStep(0, 1, (hitAge - .46f) / .19f) : 0;
        lessonOpacity.alpha = 1f - exit;
        // Slide from the incoming side, overshoot once, then leave the words still.
        float wind = 1f - Mathf.Clamp01(age / .29f);
        float slide = wind * wind * (2.55f * wind - 1.55f);
        float travel = step == 1 ? side * (230f * slide + 155f * exit) : 0f;
        float drop = step == 1 ? -12 * slide : 79 * slide;
        lesson.anchoredPosition = new Vector2(travel, -112 + drop - 7 * punch);
        float scale = 1f + .055f * punch - .12f * exit;
        lesson.localScale = new Vector3(scale + .13f * slide, scale - .28f * slide, 1f);
        lesson.localRotation = Quaternion.Euler(0, 0, 1.3f - side * (4.5f * slide + 2f * punch));
        stops[step - 1].transform.localScale = Vector3.one * (1.2f + .3f * wind + .16f * punch);
        if (step == 1)
        {
            float nudge = tutorial.Ready ? 10f * Mathf.Sin(age * 6f) : 0f;
            direction.anchoredPosition = new Vector2(660 + side * ((keyboard ? 267 : 234) + nudge + 18 * punch), 3);
            keycap.localScale = Vector3.one * (1f - .22f * punch);
        }
    }

    public void ShowDamage(int amount, bool practice)
    {
        float now = Time.unscaledTime;
        lost = now - damageAt < .22f ? lost + amount : amount;
        damageAt = now;
        damageDuration = practice ? 2f : .75f;
        damage.text = "CAKE  -" + lost + "%";
    }

    public void DrawRide(RushHourTutorial tutorial, Vector3 cake)
    {
        float now = Time.unscaledTime;
        float elapsed = now - damageAt;
        bool showLoss = elapsed < damageDuration && camera;
        bool visible = tutorial.Active || showLoss;
        if (canvas.gameObject.activeSelf != visible) canvas.gameObject.SetActive(visible);
        if (!visible) return;
        DrawPractice(tutorial, now);
        lossTag.gameObject.SetActive(showLoss);
        if (!showLoss) return;

        var anchor = camera.WorldToViewportPoint(cake);
        lossTag.anchorMin = lossTag.anchorMax = new Vector2(anchor.x, anchor.y);
        float pop = Mathf.SmoothStep(0, 1, elapsed / .08f);
        float settle = Mathf.SmoothStep(0, 1, (elapsed - .08f) / .14f);
        float fade = Mathf.SmoothStep(0, 1, (damageDuration - elapsed) / .18f);
        lossTag.anchoredPosition = new Vector2(0, -103f - 18f * elapsed / damageDuration);
        lossTag.localScale = Vector3.one * (.78f + .36f * pop - .14f * settle);
        lossTag.localRotation = Quaternion.Euler(0, 0, 6 - 12 * pop + 3 * settle);
        lossOpacity.alpha = fade;
    }
}
