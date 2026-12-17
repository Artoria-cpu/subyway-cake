using UnityEngine;
using UnityEngine.InputSystem;
using RawImage = UnityEngine.UI.RawImage;
using Label = UnityEngine.UI.Text;
using Scaler = UnityEngine.UI.CanvasScaler;
using Mode = RushHourGame.ScreenMode;

// The lettering stays sharp on a screen-space canvas over the 3D enamel plate.
internal sealed partial class RushHourScreens
{
    const string StartInstruction = "Hit both walls at once to start";
    const string RestartInstruction = "Hit both walls at once to restart";
    static readonly Color Paper = new Color32(255, 250, 232, 255);
    static readonly Color Ink = new Color32(9, 23, 33, 255);
    static readonly Color Mint = new Color32(77, 237, 210, 255);
    static readonly Color Gold = new Color32(255, 193, 61, 255);
    static readonly Color Coral = new Color32(255, 109, 86, 255);
    static readonly Color Orange = new Color32(255, 143, 46, 255);
    static readonly Color Print = new Color32(15, 18, 21, 255);

    readonly RushHourGame game;
    readonly RushHourPiezo pads;
    readonly Camera camera;
    readonly float field;
    readonly Quaternion rotation;
    readonly Vector3 position;
    readonly CanvasGroup canvas;
    readonly RushHourStationBackdrop station;
    readonly RushHourRoom room;
    readonly RectTransform board, resultDetails;
    readonly CanvasGroup resultFade;
    readonly Label outcome, remaining;
    readonly Label[] values = new Label[3];
    readonly Font body;
    readonly Texture2D disc, arrowMap;
    readonly RawImage west, east;
    Mode showing = Mode.Ride;
    float age;

    public RushHourScreens(RushHourGame game, RushHourPiezo pads, Camera camera)
    {
        this.game = game;
        this.pads = pads;
        this.camera = camera;
        if (camera)
        {
            field = camera.fieldOfView;
            rotation = camera.transform.localRotation;
            position = camera.transform.localPosition;
        }
        body = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Helvetica", "Liberation Sans" }, 44);
        station = new RushHourStationBackdrop(game);
        room = game.CreateEndingRoom();
        var root = new GameObject("Man, Don’t Push! • Screens", typeof(RectTransform), typeof(Canvas), typeof(Scaler), typeof(CanvasGroup));
        var layer = root.GetComponent<Canvas>();
        layer.renderMode = RenderMode.ScreenSpaceOverlay;
        layer.sortingOrder = 50;
        var scaler = root.GetComponent<Scaler>();
        scaler.uiScaleMode = Scaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = Scaler.ScreenMatchMode.Expand;
        canvas = root.GetComponent<CanvasGroup>();
        canvas.blocksRaycasts = false;
        canvas.interactable = false;
        RectTransform screen = (RectTransform)root.transform;
        disc = MakeDisc();

        // A single enamel sign stays centred on the platform wall at the entrance.
        board = Area(screen, "34 St station board", -670, 565, 1340, 1080);
        board.anchorMin = board.anchorMax = new Vector2(.5f, .5f);
        Color white = new Color32(255, 254, 247, 255);
        arrowMap = MakeArrow();

        // Leave the left side of the enamel clear for the player's shadow.
        var title = Area(board, "Entrance", 0, 540, 1340, 1080);
        var name = Text(title, "Game name", "Man,\nDon’t Push!", 490, 494, 795, 142, Print);
        name.rectTransform.sizeDelta = new Vector2(795, 366);
        name.lineSpacing = .94f;
        Text(title, "Start instruction", StartInstruction, 145, 848, 1050, 63, white, TextAnchor.MiddleCenter);

        // Leave the table, window and seated player clear on the right.
        resultDetails = Area(screen, "Dinner result", -960, 540, 1920, 1080);
        resultDetails.anchorMin = resultDetails.anchorMax = new Vector2(.5f, .5f);
        resultFade = resultDetails.gameObject.AddComponent<CanvasGroup>();
        Color linen = new Color32(255, 237, 205, 255);
        Color honey = new Color32(255, 191, 119, 255);
        var regular = Resources.Load<Font>("Fonts/NotoSans-Regular");
        var bold = Resources.Load<Font>("Fonts/NotoSans-Bold");
        var boldItalic = Resources.Load<Font>("Fonts/NotoSans-BoldItalic");
        const int margin = 106, width = 435;
        outcome = Text(resultDetails, "Result", "", margin - 4, 351, 500, 100, linen, font: boldItalic);
        outcome.rectTransform.sizeDelta = new Vector2(500, 260);
        outcome.lineSpacing = .84f;
        Box(resultDetails, "Gold rule", margin, 500, width, 3, honey);
        Text(resultDetails, "Score", "Score", margin, 561, 220, 37, linen, font: regular);
        Text(resultDetails, "Best combo", "Best combo", margin, 628, 220, 37, linen, font: regular);
        remaining = Text(resultDetails, "Remaining", "", margin, 695, 220, 37, linen, font: regular);
        for (int i = 0; i < values.Length; i++)
            values[i] = Text(resultDetails, "Value", "", margin + 220, 561 + i * 67, width - 220, 42, honey, TextAnchor.MiddleRight, bold);
        Text(resultDetails, "Restart instruction", RestartInstruction, margin, 932, 620, 35, linen, font: bold);

        west = WayfindingArrow(board, "Left wall signal", 89, 851, 180);
        east = WayfindingArrow(board, "Right wall signal", 1251, 851, 0);

        BuildPractice(screen);
        root.SetActive(false);
    }


    RawImage WayfindingArrow(Transform parent, string name, float x, float y, float angle)
    {
        var arrow = Box(parent, name, 0, y, 64, 64, Color.white, arrowMap);
        var r = arrow.rectTransform;
        r.pivot = new Vector2(.5f, .5f);
        r.anchoredPosition = new Vector2(x, 540f - y);
        r.localRotation = Quaternion.Euler(0f, 0f, angle);
        return arrow;
    }

    // One solid, square-ended transit arrow for the two wall signals.
    static Texture2D MakeArrow()
    {
        const int size = 192;
        var map = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, mipMapBias = -.5f };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = (x + .5f) / 3f;
            float v = Mathf.Abs((y + .5f) / 3f - 32);
            bool line = u > 2 && u < 52 && v < 6;
            bool tip = u + v <= 62 && u + v >= 45 && u - v > 4;
            pixels[y * size + x] = line || tip ? Color.white : new Color(1, 1, 1, 0);
        }
        map.SetPixels32(pixels);
        map.Apply(true, true);
        return map;
    }

    public void Draw(float dt)
    {
        Mode mode = game.Mode;
        bool home = mode == Mode.Title, delivered = mode == Mode.Win;
        if (mode != showing)
        {
            showing = mode;
            age = 0f;
            HidePractice();
            board.gameObject.SetActive(home);
            resultDetails.gameObject.SetActive(!home);
            if (home) room.Hide();
            else
            {
                station.Hide();
                outcome.text = delivered ? "Cake\ndelivered!" : "Cake\nlost";
                remaining.text = delivered ? "Cake left" : "Time left";
                values[0].text = game.Score.ToString();
                values[1].text = game.BestCombo.ToString();
                values[2].text = delivered ? game.CakeDurability + "%" : Mathf.CeilToInt(game.SecondsRemaining) + "s";
            }
            canvas.gameObject.SetActive(true);
        }
        age += dt;
        if (!home)
        {
            if (camera) room.Show(camera, delivered, age);
            resultFade.alpha = Mathf.SmoothStep(0f, 1f, (age - .65f) / .8f);
            return;
        }
        if (camera) station.Show(camera, age, true);
        bool connected = pads && pads.IsConnected;
        var keys = Keyboard.current;
        bool a = connected ? pads.LeftWallLit : keys != null && keys.aKey.isPressed;
        bool d = connected ? pads.RightWallLit : keys != null && keys.dKey.isPressed;
        west.color = a ? Mint : Color.white;
        east.color = d ? Gold : Color.white;
    }

    public void Hide()
    {
        HidePractice();
        if (canvas) canvas.gameObject.SetActive(false);
        if (showing == Mode.Ride) return;
        showing = Mode.Ride;
        if (board) board.gameObject.SetActive(false);
        station.Hide();
        if (resultDetails) resultDetails.gameObject.SetActive(false);
        room.Hide();
        if (camera)
        {
            camera.fieldOfView = field;
            camera.transform.SetLocalPositionAndRotation(position, rotation);
        }
    }

    static RectTransform Area(Transform parent, string name, float x, float y, float w, float h)
    {
        var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, .5f);
        r.sizeDelta = new Vector2(w, h);
        r.anchoredPosition = new Vector2(x, 540f - y);
        return r;
    }

    static RawImage Box(Transform parent, string name, float x, float y, float w, float h, Color color, Texture texture = null)
    {
        var box = Area(parent, name, x, y, w, h).gameObject.AddComponent<RawImage>();
        box.texture = texture ? texture : Texture2D.whiteTexture;
        box.color = color;
        box.raycastTarget = false;
        return box;
    }

    Label Text(Transform parent, string name, string value, float x, float y, float width, int size,
        Color color, TextAnchor alignment = TextAnchor.MiddleLeft, Font font = null)
    {
        var text = Area(parent, name, x, y, width, size * 1.65f).gameObject.AddComponent<Label>();
        text.font = font ? font : body;
        text.fontSize = size;
        text.fontStyle = font ? FontStyle.Normal : FontStyle.Bold;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = size / 2;
        text.resizeTextMaxSize = size;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.alignment = alignment;
        text.supportRichText = false;
        text.raycastTarget = false;
        text.color = color;
        text.text = value;
        return text;
    }

    static Texture2D MakeDisc()
    {
        const int w = 96, h = 96;
        var map = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float u = (x + .5f) / w, v = (y + .5f) / h;
            float opacity = Mathf.Clamp01((.5f - Vector2.Distance(new Vector2(u, v), new Vector2(.5f, .5f))) * w);
            pixels[y * w + x] = new Color(1, 1, 1, opacity);
        }
        map.SetPixels32(pixels);
        map.Apply(false, true);
        return map;
    }

    public void Dispose()
    {
        if (canvas) Object.Destroy(canvas.gameObject);
        station.Dispose();
        room.Dispose();
        Object.Destroy(practiceInk);
        Object.Destroy(damageInk);
        Object.Destroy(practiceFont);
        Object.Destroy(arrowMap);
        Object.Destroy(body);
        Object.Destroy(disc);
    }
}
