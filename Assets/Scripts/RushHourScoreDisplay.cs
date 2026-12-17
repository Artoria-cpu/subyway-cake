using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
public sealed class RushHourScoreDisplay : MonoBehaviour
{
    static readonly Color Glass = new Color32(10, 15, 18, 255);
    static readonly Color Paper = new Color32(250, 249, 239, 255);
    static readonly Color Express = new Color32(0, 95, 201, 255);
    static readonly Color Amber = new Color32(255, 185, 66, 255);
    static readonly Color Red = new Color32(255, 83, 54, 255);
    static readonly Color Track = new Color32(74, 87, 94, 255);
    static readonly Color Travelled = new Color32(63, 176, 255, 255);
    static readonly Color Ahead = new Color32(95, 112, 121, 255);
    const float RouteStart = -.52f, RouteEnd = .326f, RouteY = -.059f;

    RushHourGame game;
    Font font;
    Board left, middle, right;
    TextMesh comboLabel, destination, rushNotice;
    Sprite strip, disc;
    Sprite[] glyphs;
    SpriteRenderer[] score, combo, clock, condition;
    readonly SpriteRenderer[] bars = new SpriteRenderer[10];
    readonly SpriteRenderer[] route = new SpriteRenderer[13];
    SpriteRenderer train;
    int currentSection = -1;
    Transform exit;
    long shownScore = -1;
    int shownCombo = -1, shownDurability = -1, shownSeconds = -1;
    bool shownOver, visible;

    sealed class Board
    {
        public readonly Transform face;
        readonly MeshRenderer backing;
        readonly MaterialPropertyBlock original = new MaterialPropertyBlock();
        readonly MaterialPropertyBlock glass = new MaterialPropertyBlock();

        public Board(MeshRenderer panel)
        {
            backing = panel;
            panel.GetPropertyBlock(original);
            glass.SetTexture("_BaseMap", Texture2D.whiteTexture);
            glass.SetColor("_BaseColor", Glass);
            glass.SetColor("_EmissionColor", Color.black);
            glass.SetFloat("_Smoothness", .32f);
            face = new GameObject("Passenger display").transform;
            face.SetParent(panel.transform, false);
            var size = panel.transform.localScale;
            face.localScale = new Vector3(1f / size.x, 1f / size.y, 1f);
            face.localPosition = new Vector3(0, 0, -.004f);
        }

        public void Show(bool show)
        {
            backing.SetPropertyBlock(show ? glass : original);
            face.gameObject.SetActive(show);
        }

        public void Dispose()
        {
            if (backing) backing.SetPropertyBlock(original);
            if (face) Object.Destroy(face.gameObject);
        }
    }

    void Start()
    {
        game = GetComponent<RushHourGame>();
        var signs = GameObject.Find("Passenger information");
        MeshRenderer scorePanel = null, cakePanel = null, routePanel = null;
        if (signs)
        {
            foreach (Transform sign in signs.transform)
            {
                if (sign.name == "Next stop" && Mathf.Abs(sign.localPosition.x) < .1f)
                    routePanel = sign.GetComponent<MeshRenderer>();
                if (sign.name != "Uptown A express") continue;
                if (sign.localPosition.x < 0f) scorePanel = sign.GetComponent<MeshRenderer>();
                else cakePanel = sign.GetComponent<MeshRenderer>();
            }
        }
        if (!game || !scorePanel || !cakePanel || !routePanel)
        {
            enabled = false;
            return;
        }

        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        MakeSprites();
        left = new Board(scorePanel);
        middle = new Board(routePanel);
        right = new Board(cakePanel);
        foreach (var board in new[] {left, middle, right})
            Bar(board.face, "Enamel rule", Paper, 0f, .081f, 1.445f, .007f);

        Label(left.face, "Score", -.546f, -.004f, .32f, .103f);
        score = Digits(left.face, "Score counter", -.153f, 5, .103f);
        Bar(left.face, "Divider", Track, .075f, -.004f, .009f, .119f);
        comboLabel = Label(left.face, "Combo", .305f, -.004f, .364f, .103f);
        combo = Digits(left.face, "Combo counter", .625f, 3, .087f);

        Label(right.face, "Cake", -.551f, -.004f, .30f, .103f);
        condition = Digits(right.face, "Cake condition", -.193f, 4, .103f);
        for (int index = 0; index < bars.Length; ++index)
            bars[index] = Bar(right.face, "Indicator", Track, .049f + index * .069f, -.004f, .055f, .092f);

        MakeDestination();
        LateUpdate();
    }

    void MakeDestination()
    {
        Transform face = middle.face;
        Symbol(face, "8 Avenue Express", disc, Express, -.630f, -.005f, .147f, .147f);
        Label(face, "A", -.630f, -.005f, .10f, .108f);
        destination = Label(face, "34 St–Penn Station", -.097f, .009f, .854f, .105f);
        rushNotice = Label(face, ">> RUSH >>", -.097f, .009f, .854f, .105f);
        rushNotice.color = Amber;
        rushNotice.gameObject.SetActive(false);
        // One dash per five seconds on the 65-second ride. Preserve gaps at both stations.
        const float stop = .027f;
        float pitch = (RouteEnd - RouteStart - stop) / route.Length;
        for (int i = 0; i < route.Length; i++)
        {
            float x = RouteStart + stop * .5f + (i + .5f) * pitch;
            route[i] = Bar(face, "Route section", Ahead, x, RouteY, pitch - .017f, .019f);
        }
        Symbol(face, "14 St", disc, Paper, RouteStart, RouteY, stop, stop, 1);
        Symbol(face, "Penn Station", disc, Paper, RouteEnd, RouteY, stop, stop, 1);
        train = Symbol(face, "Train", disc, Glass, RouteStart, RouteY, .043f, .043f, 2);
        Symbol(train.transform, "Position", disc, Amber, 0, 0, .76f, .76f, 3);
        Bar(face, "Divider", Track, .366f, -.004f, .009f, .119f);
        clock = Digits(face, "Arrival time", .545f, 5, .087f);

        exit = new GameObject("Exit indication").transform;
        exit.SetParent(face, false);
        Bar(exit, "Exit red", new Color32(208, 42, 29, 255), .547f, -.005f, .307f, .132f);
        Label(exit, "Exit", .547f, -.005f, .222f, .086f);
        exit.gameObject.SetActive(false);
    }

    TextMesh Label(Transform parent, string caption, float x, float y, float width, float height)
    {
        var text = new GameObject(caption).AddComponent<TextMesh>();
        text.transform.SetParent(parent, false);
        text.font = font;
        text.fontSize = 96;
        text.fontStyle = FontStyle.Bold;
        text.anchor = TextAnchor.MiddleCenter;
        text.richText = false;
        text.color = Paper;
        text.text = caption;
        var renderer = text.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = font.material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.sortingOrder = 3;
        var bounds = renderer.localBounds;
        float scale = Mathf.Min(width / Mathf.Max(.01f, bounds.size.x), height / Mathf.Max(.01f, bounds.size.y));
        text.transform.localScale = Vector3.one * scale;
        text.transform.localPosition = new Vector3(x, y, -.003f) - bounds.center * scale;
        return text;
    }

    SpriteRenderer Bar(Transform parent, string name, Color color, float x, float y, float width, float height) =>
        Symbol(parent, name, strip, color, x, y, width, height);

    static SpriteRenderer Symbol(Transform parent, string name, Sprite sprite, Color color,
        float x, float y, float width, float height, int layer = 0)
    {
        var part = new GameObject(name).AddComponent<SpriteRenderer>();
        part.transform.SetParent(parent, false);
        part.transform.localPosition = new Vector3(x, y, -.0005f * layer);
        part.transform.localScale = new Vector3(width, height, 1f);
        part.sprite = sprite;
        part.color = color;
        part.sortingOrder = layer;
        return part;
    }

    void MakeSprites()
    {
        var white = Texture2D.whiteTexture;
        var pivot = new Vector2(.5f, .5f);
        strip = Sprite.Create(white, new Rect(0, 0, white.width, white.height), pivot, white.width, 0, SpriteMeshType.FullRect);
        var circle = new Texture2D(64, 64, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        for (int row = 0; row < 64; row++)
        for (int col = 0; col < 64; col++)
        {
            float radius = new Vector2(col - 31.5f, row - 31.5f).magnitude;
            circle.SetPixel(col, row, new Color(1f, 1f, 1f, Mathf.Clamp01(31.5f - radius)));
        }
        circle.Apply(true, true);
        disc = Sprite.Create(circle, new Rect(0, 0, 64, 64), pivot, 64, 0, SpriteMeshType.FullRect);

        // Each row of a five-column train indicator, from 0 through 9, colon and percent.
        byte[,] rows = {
            {14,17,17,17,17,17,14}, {4,12,4,4,4,4,14}, {14,17,1,2,4,8,31},
            {30,1,1,14,1,1,30}, {2,6,10,18,31,2,2}, {31,16,16,30,1,17,14},
            {6,8,16,30,17,17,14}, {31,1,2,4,8,8,8}, {14,17,17,14,17,17,14},
            {14,17,17,15,1,2,12}, {0,4,0,0,0,4,0}, {24,25,2,4,8,19,3}
        };
        glyphs = new Sprite[rows.GetLength(0)];
        const int pitch = 8, cell = 64;
        var atlas = new Texture2D(cell * glyphs.Length, cell, TextureFormat.RGBA32, true)
            { name = "Amber indicator digits", wrapMode = TextureWrapMode.Clamp, mipMapBias = -.35f };
        var pixels = new Color32[atlas.width * atlas.height];
        for (int index = 0; index < pixels.Length; index++)
            pixels[index] = new Color32(255, 255, 255, 0);
        for (int digit = 0; digit < glyphs.Length; digit++)
        for (int row = 0; row < 7; row++)
        for (int col = 0; col < 5; col++)
        {
            if ((rows[digit, row] & (16 >> col)) == 0) continue;
            int origin = digit * cell + 12 + col * pitch + (4 + (6 - row) * pitch) * atlas.width;
            for (int down = 0; down < pitch; down++)
            for (int across = 0; across < pitch; across++)
            {
                float radius = new Vector2(across - 3.5f, down - 3.5f).magnitude;
                byte energy = (byte)(255f * Mathf.Clamp01(4.8f - radius));
                pixels[origin + down * atlas.width + across] = new Color32(255, 255, 255, energy);
            }
        }
        atlas.SetPixels32(pixels);
        atlas.Apply(true, true);
        for (int digit = 0; digit < glyphs.Length; digit++)
            glyphs[digit] = Sprite.Create(atlas, new Rect(cell * digit + 12, 4, 40, 56), pivot, 56, 0, SpriteMeshType.FullRect);
    }

    SpriteRenderer[] Digits(Transform parent, string name, float center, int count, float height)
    {
        var cells = new SpriteRenderer[count];
        for (int index = 0; index < count; ++index)
        {
            float offset = (index - .5f * (count - 1)) * height * .77f;
            cells[index] = Symbol(parent, name, glyphs[0], Amber, center + offset, -.005f, .91f * height, height);
        }
        return cells;
    }

    void Print(SpriteRenderer[] cells, string value, Color ink)
    {
        for (int index = 0; index < cells.Length; ++index)
        {
            int offset = index + value.Length - cells.Length;
            cells[index].enabled = offset >= 0;
            if (offset < 0) continue;
            char character = value[offset];
            cells[index].sprite = glyphs[character == ':' ? 10 : character == '%' ? 11 : character - '0'];
            cells[index].color = ink;
        }
    }

    void LateUpdate()
    {
        bool playing = game.Mode == RushHourGame.ScreenMode.Ride;
        bool changed = visible != playing || shownOver != game.IsOver;
        if (visible != playing)
        {
            visible = playing;
            left.Show(playing);
            middle.Show(playing);
            right.Show(playing);
        }
        if (!playing) return;
        shownOver = game.IsOver;
        bool warning = game.RushStarting;
        if (rushNotice.gameObject.activeSelf != warning)
        {
            destination.gameObject.SetActive(!warning);
            rushNotice.gameObject.SetActive(warning);
        }
        float progress = Mathf.Clamp01(game.LevelProgress);
        int section = Mathf.FloorToInt(progress * route.Length);
        if (section != currentSection)
        {
            currentSection = section;
            for (int i = 0; i < route.Length; i++)
                route[i].color = i < section ? Travelled : Ahead;
        }
        if (section < route.Length)
            route[section].color = Color.Lerp(Ahead, Amber, .38f + .62f * game.RushIntensity);
        train.transform.localPosition = new Vector3(Mathf.Lerp(RouteStart, RouteEnd, progress), RouteY, -.001f);
        int seconds = Mathf.Max(0, Mathf.CeilToInt(game.SecondsRemaining));
        if (changed || seconds != shownSeconds)
        {
            shownSeconds = seconds;
            exit.gameObject.SetActive(game.IsCompleted);
            string eta = game.IsCompleted ? "" : string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", seconds / 60, seconds % 60);
            Print(clock, eta, game.IsFailed || seconds <= 10 ? Red : Amber);
        }
        int streak = game.IsOver ? game.BestCombo : game.Combo;
        if (changed || shownScore != game.Score || shownCombo != streak)
        {
            shownScore = game.Score;
            shownCombo = streak;
            comboLabel.text = game.IsOver ? "Best" : "Combo";
            Print(score, shownScore.ToString("D5", CultureInfo.InvariantCulture), Amber);
            Print(combo, streak.ToString("D2", CultureInfo.InvariantCulture), streak >= 2 ? Amber : new Color32(165, 175, 177, 255));
        }
        if (changed || shownDurability != game.CakeDurability)
        {
            shownDurability = game.CakeDurability;
            Color ink = shownDurability <= 25 ? Red : Amber;
            Print(condition, shownDurability.ToString(CultureInfo.InvariantCulture) + "%", ink);
            for (int index = 0; index < bars.Length; ++index)
                bars[index].color = shownDurability > index * 10 ? ink : Track;
        }
    }

    void OnDestroy()
    {
        left?.Dispose();
        middle?.Dispose();
        right?.Dispose();
        if (disc) { Destroy(disc.texture); Destroy(disc); }
        if (strip) Destroy(strip);
        if (glyphs != null)
        {
            if (glyphs[0]) Destroy(glyphs[0].texture);
            foreach (var glyph in glyphs) if (glyph) Destroy(glyph);
        }
    }
}
