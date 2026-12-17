using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// The room is its own stage, like the platform and the sliding doors. Neither
// the passenger rig nor the damage state of the actual cake is mutated here.
internal sealed class RushHourRoom
{
    readonly GameObject room = new GameObject("Candlelit apartment");
    readonly RoomGuest guest;
    readonly GameObject fresh, ruined, birthdayFlame;
    readonly Transform tray, candle;
    readonly Light key, left, right;
    readonly Material fire;
    readonly VolumeProfile grade;
    readonly ColorAdjustments exposure;
    bool won;

    public RushHourRoom(Transform player, MaterialPropertyBlock smile, MaterialPropertyBlock tears)
    {
        room.SetActive(false);
        var origin = room.transform;
        origin.position = Vector3.down * 150f;
        var apartment = Object.Instantiate(Resources.Load<GameObject>("DinnerRoom"), origin, false);
        apartment.transform.localRotation = Quaternion.Euler(0, 180, 0);
        guest = new RoomGuest(origin, player, smile, tears);

        tray = Object.Instantiate(Resources.Load<GameObject>("StrawberryCake"), origin, false).transform;
        tray.localPosition = new Vector3(-.095f, .758f, -.04f);
        tray.localScale *= 1.06f;
        fresh = tray.Find("Fresh").gameObject;
        ruined = tray.Find("Ruined").gameObject;
        foreach (Transform piece in tray) piece.gameObject.SetActive(false);

        fire = new Material(Resources.Load<Shader>("CandleFlame"));
        Flame(origin, new Vector3(-.414f, .972f, .19f));
        Flame(origin, new Vector3(-.511f, .888f, .091f));
        Flame(origin, new Vector3(.296f, .877f, -.32f));

        // Reuse the same wax and charred wick as the three sculpted pillars.
        candle = new GameObject("Birthday candle").transform;
        candle.SetParent(origin, false);
        foreach (var mesh in apartment.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!mesh.name.StartsWith("04")) continue;
            foreach (var finish in mesh.sharedMaterials)
            {
                if (finish.name == "Wax") Stick(finish, 0, .122f, .016f);
                if (finish.name == "Wick") Stick(finish, .122f, .135f, .0025f);
            }
        }
        birthdayFlame = Flame(candle, Vector3.up * .135f);

        key = Lamp("Birthday glow", new Vector3(-.13f, 1.24f, -.114f), 2.8f, new Color32(255, 174, 100, 255), true);
        left = Lamp("Candles by the window", new Vector3(-.47f, 1.01f, .14f), 1.7f, new Color32(255, 153, 64, 255), true);
        right = Lamp("Near candle", new Vector3(.292f, .95f, -.34f), 1.75f, new Color32(255, 157, 76, 255), false);
        var rim = Lamp("Night through the window", new Vector3(-.59f, 1.98f, 1.69f), 4.7f, new Color32(120, 163, 255, 255), true);
        rim.type = LightType.Spot;
        rim.spotAngle = 86;
        rim.innerSpotAngle = 49;
        rim.intensity = 7.3f;
        rim.transform.localRotation = Quaternion.LookRotation(new Vector3(.20f, .86f, 0) - rim.transform.localPosition);

        // Soft bounce from the strings, the window frame and the tabletop.
        Lamp("Festoon over sideboard", new Vector3(1.06f, 1.58f, 1.05f), 2.4f, new Color32(255, 181, 95, 255), false).intensity = 1.63f;
        Lamp("Festoon over wall", new Vector3(-1.54f, 1.54f, 1.25f), 2.3f, new Color32(247, 175, 107, 255), false).intensity = .89f;
        Lamp("Sill", new Vector3(-.42f, 1.5f, 1.565f), 1.83f, new Color32(116, 161, 255, 255), false).intensity = .41f;
        Lamp("Soft fill", new Vector3(.54f, 1.72f, -.26f), 2.43f, new Color32(255, 233, 209, 255), false).intensity = 1.27f;

        // Local bounds keep the candlelight grade off the train and door cameras.
        var bounds = room.AddComponent<BoxCollider>();
        bounds.center = new Vector3(0, 1.3f, -2.6f);
        bounds.size = new Vector3(5, 4, 5);
        bounds.isTrigger = true;
        var volume = room.AddComponent<Volume>();
        volume.isGlobal = false;
        volume.priority = 25;
        grade = ScriptableObject.CreateInstance<VolumeProfile>();
        var bloom = grade.Add<Bloom>();
        bloom.threshold.Override(.86f);
        bloom.intensity.Override(.365f);
        bloom.scatter.Override(.68f);
        var vignette = grade.Add<Vignette>();
        vignette.intensity.Override(.34f);
        vignette.rounded.Override(true);
        exposure = grade.Add<ColorAdjustments>();
        exposure.contrast.Override(9);
        grade.Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
        var focus = grade.Add<DepthOfField>();
        focus.mode.Override(DepthOfFieldMode.Gaussian);
        focus.gaussianStart.Override(3.44f);
        focus.gaussianEnd.Override(4.9f);
        focus.gaussianMaxRadius.Override(1.32f);
        focus.highQualitySampling.Override(true);
        volume.sharedProfile = grade;
    }

    static GameObject Primitive(Transform parent, PrimitiveType type, Material finish)
    {
        var obj = GameObject.CreatePrimitive(type);
        obj.name = finish.name;
        obj.transform.SetParent(parent, false);
        Object.Destroy(obj.GetComponent<Collider>());
        var mesh = obj.GetComponent<MeshRenderer>();
        mesh.sharedMaterial = finish;
        mesh.shadowCastingMode = ShadowCastingMode.Off;
        return obj;
    }

    void Stick(Material material, float lo, float hi, float diameter)
    {
        var part = Primitive(candle, PrimitiveType.Cylinder, material).transform;
        part.localPosition = Vector3.up * ((hi + lo) * .5f);
        part.localScale = new Vector3(diameter, (hi - lo) * .5f, diameter);
    }

    GameObject Flame(Transform parent, Vector3 wick)
    {
        var flame = Primitive(parent, PrimitiveType.Quad, fire);
        flame.transform.localPosition = wick + Vector3.up * .016f;
        flame.transform.localScale = Vector3.one * .164f;
        return flame;
    }

    Light Lamp(string name, Vector3 source, float range, Color color, bool shadow)
    {
        var lamp = new GameObject(name).AddComponent<Light>();
        lamp.transform.SetParent(room.transform, false);
        lamp.transform.localPosition = source;
        lamp.type = LightType.Point;
        lamp.range = range;
        lamp.color = color;
        if (shadow)
        {
            lamp.shadows = LightShadows.Soft;
            lamp.shadowBias = .024f;
            lamp.shadowNormalBias = .11f;
            lamp.shadowNearPlane = .045f;
            lamp.GetUniversalAdditionalLightData().usePipelineSettings = false;
        }
        return lamp;
    }

    static float Flicker(float t) => 1f + .042f * Mathf.Sin(6 * t) + .026f * Mathf.Sin(13.7f * t) + .035f * Mathf.Sin(2.3f * t);

    public void Show(Camera camera, bool delivered, float age)
    {
        if (!room.activeSelf || delivered != won)
        {
            won = delivered;
            fresh.SetActive(won);
            ruined.SetActive(!won);
            // Turn the open side of the broken layers towards the viewer.
            tray.localRotation = won ? Quaternion.identity : Quaternion.Euler(0, 140f, 0);
            birthdayFlame.SetActive(won);
            if (won)
                candle.SetLocalPositionAndRotation(new Vector3(-.095f, 1.038f, -.04f), Quaternion.identity);
            else
                candle.SetLocalPositionAndRotation(new Vector3(-.205f, .777f, -.259f), Quaternion.Euler(0, -4, -91));
            exposure.postExposure.Override(won ? -1.45f : -1.68f);
            room.SetActive(true);
        }
        guest.Sample(won, age);
        fire.SetFloat("_Age", age);
        key.intensity = (won ? 1.28f : .65f) * Flicker(age - .74f);
        left.intensity = .35f * Flicker(age - 3.23f);
        right.intensity = .29f * Flicker(age + 2.3f);
        var eye = new Vector3(0, 1.33f, Mathf.SmoothStep(-2.82f, -2.57f, age / 3.4f));
        var aim = new Vector3(-.31f, .90f, 0);
        camera.fieldOfView = 2 * Mathf.Rad2Deg * Mathf.Atan(.5143f / Mathf.Min(camera.aspect, 16f / 9f));
        camera.transform.SetPositionAndRotation(room.transform.position + eye, Quaternion.LookRotation(aim - eye));
    }

    public void Hide()
    {
        if (room) room.SetActive(false);
    }

    public void Dispose()
    {
        if (room) Object.Destroy(room);
        Object.Destroy(fire);
        foreach (var component in grade.components) Object.Destroy(component);
        Object.Destroy(grade);
    }
}
