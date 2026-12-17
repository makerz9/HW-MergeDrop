using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

/// <summary>
/// 게임을 켜면 먼저 나오는 타이틀 화면 (같은 씬 위에 덮는 오버레이).
///  - 가운데 제목 "플래닛 머지 디펜스", 그 아래 버튼 3개: 시작하기, 설정, 종료하기.
///  - 시작하기: 타이틀을 닫고 게임을 시작한다(시간 배율 1).
///  - 설정: 효과음·BGM 볼륨 슬라이더 창. 값은 SoundManager.SfxVolume / BgmVolume이라 일시정지 메뉴와 공유된다.
///  - 종료하기: PauseMenu.QuitGame()과 같은 처리(빌드는 앱 종료, 에디터는 Play 종료).
///  - 배경은 어두운 우주색 + 반짝이는 별.
/// 타이틀이 떠 있는 동안에는 시간 배율을 0으로 묶어 적 스폰·이동·체력 감소가 일어나지 않고,
/// DropController·PauseMenu는 IsOpen을 보고 드롭 입력·ESC 메뉴를 막는다.
/// 씬을 건드리지 않도록 MergeGame이 시작할 때 맨 위에 그려지는 캔버스를 만들어 붙인다(Create).
/// </summary>
public class TitleScreen : MonoBehaviour
{
    /// <summary>타이틀 화면이 떠 있는지. 떠 있는 동안 드롭 입력·일시정지 메뉴를 막는다.</summary>
    public static bool IsOpen { get; private set; }

    [Header("Text")]
    [SerializeField] private string titleText = "플래닛 머지 디펜스";

    [Header("Colors")]
    [Tooltip("UI 글자색 (아트 가이드 #E8F1FF)")]
    [SerializeField] private Color textColor = new(0.91f, 0.945f, 1f, 1f);
    [Tooltip("강조색: 시작하기 버튼·슬라이더 (아트 가이드 #FFE14D)")]
    [SerializeField] private Color accentColor = new(1f, 0.882f, 0.302f, 1f);
    [Tooltip("테두리·제목 빛 (아트 가이드 행성 외곽선 #7FA8FF)")]
    [SerializeField] private Color lineColor = new(0.498f, 0.659f, 1f, 1f);
    [Tooltip("버튼·창 바탕 (아트 가이드 행성 속 #141B33)")]
    [SerializeField] private Color panelColor = new(0.078f, 0.106f, 0.2f, 0.95f);
    [Tooltip("종료하기 버튼 색 (일시정지 메뉴 게임종료와 같은 네온 빨강)")]
    [SerializeField] private Color quitColor = new(1f, 0.3f, 0.36f, 1f);
    [Tooltip("우주 배경색")]
    [SerializeField] private Color spaceColor = new(0.02f, 0.027f, 0.07f, 1f);

    [Header("Stars")]
    [Tooltip("배경 별 개수")]
    [SerializeField] private int starCount = 140;
    [Tooltip("별 크기 범위(px, 1920x1080 기준)")]
    [SerializeField] private Vector2 starSizeRange = new(2f, 6f);
    [Tooltip("별이 반짝이는 빠르기")]
    [SerializeField] private float twinkleSpeed = 1.6f;

    [Header("Layout (1920x1080 기준)")]
    [SerializeField] private Vector2 buttonSize = new(360f, 96f);
    [SerializeField] private Vector2 settingsWindowSize = new(720f, 440f);

    [Header("Sound Preview")]
    [Tooltip("효과음 슬라이더를 움직일 때 들려 주는 소리의 최소 간격(초)")]
    [SerializeField] private float previewInterval = 0.15f;

    private Font font;
    private Sprite circle;
    private GameObject settingsOverlay;
    private Slider sfxSlider;
    private Slider bgmSlider;
    private Text sfxValue;
    private Text bgmValue;
    private Image[] stars;
    private float[] starPhase;
    private float[] starBaseAlpha;
    private float lastPreviewTime = float.NegativeInfinity;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => IsOpen = false;

    /// <summary>맨 위에 그려지는 타이틀 캔버스를 만들고 바로 띄운다. EventSystem은 PauseMenu.Create가 만든다.</summary>
    public static TitleScreen Create()
    {
        var go = new GameObject("TitleScreen", typeof(RectTransform));
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200; // HUD·일시정지 메뉴보다 위
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();

        var title = go.AddComponent<TitleScreen>();
        title.Build();
        title.Open();
        return title;
    }

    private void Update()
    {
        if (!IsOpen) return;

        // MergeGame.Restart 등이 시간 배율을 되돌려도 타이틀 동안은 멈춰 둔다
        Time.timeScale = 0f;

        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && settingsOverlay.activeSelf)
            CloseSettings();

        Twinkle();
    }

    private void OnDestroy()
    {
        if (!IsOpen) return;
        IsOpen = false;
        Time.timeScale = 1f;
    }

    private void Open()
    {
        IsOpen = true;
        Time.timeScale = 0f;
        gameObject.SetActive(true);
    }

    /// <summary>시작하기: 타이틀을 닫고 게임을 정상 속도로 돌린다.</summary>
    public void StartGame()
    {
        IsOpen = false;
        PlayerPrefs.Save();
        Time.timeScale = 1f;
        gameObject.SetActive(false);
    }

    private void OpenSettings()
    {
        sfxSlider.SetValueWithoutNotify(SoundManager.SfxVolume);
        bgmSlider.SetValueWithoutNotify(SoundManager.BgmVolume);
        UpdateValueTexts();
        settingsOverlay.SetActive(true);
    }

    private void CloseSettings()
    {
        settingsOverlay.SetActive(false);
        PlayerPrefs.Save();
    }

    private void OnSfxChanged(float value)
    {
        SoundManager.SfxVolume = value;
        UpdateValueTexts();
        var now = Time.unscaledTime;
        if (now - lastPreviewTime < previewInterval) return;
        lastPreviewTime = now;
        SoundManager.Play(SoundManager.Kind.Drop);
    }

    private void OnBgmChanged(float value)
    {
        SoundManager.BgmVolume = value;
        UpdateValueTexts();
    }

    private void UpdateValueTexts()
    {
        sfxValue.text = $"{Mathf.RoundToInt(sfxSlider.value * 100f)}%";
        bgmValue.text = $"{Mathf.RoundToInt(bgmSlider.value * 100f)}%";
    }

    private void Twinkle()
    {
        if (stars == null) return;
        var t = Time.unscaledTime * twinkleSpeed;
        for (var i = 0; i < stars.Length; i++)
        {
            var c = stars[i].color;
            c.a = starBaseAlpha[i] * (0.55f + 0.45f * Mathf.Sin(t + starPhase[i]));
            stars[i].color = c;
        }
    }

    // ───────────────────────── UI 만들기 ─────────────────────────

    private void Build()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        circle = CreateCircleSprite(64);

        // 우주 배경 (화면 전체, 뒤 게임 화면과 클릭을 모두 가림)
        var bg = new GameObject("Space", typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(transform, false);
        Stretch((RectTransform)bg.transform);
        bg.GetComponent<Image>().color = spaceColor;
        BuildStars(bg.transform);

        // 제목 (테두리색으로 은은한 빛)
        var title = CreateText("Title", transform, titleText, 120, TextAnchor.MiddleCenter, textColor);
        PlaceCenter(title.rectTransform, new Vector2(0f, 220f), new Vector2(1600f, 160f));
        var glow = title.gameObject.AddComponent<Outline>();
        glow.effectColor = new Color(lineColor.r, lineColor.g, lineColor.b, 0.8f);
        glow.effectDistance = new Vector2(4f, -4f);

        var start = CreateButton("Start", transform, "시작하기", new Vector2(0f, 10f), buttonSize,
            accentColor, accentColor, panelColor);
        start.onClick.AddListener(StartGame);
        var settings = CreateButton("Settings", transform, "설정", new Vector2(0f, -110f), buttonSize,
            panelColor, lineColor, textColor);
        settings.onClick.AddListener(OpenSettings);
        var quit = CreateButton("Quit", transform, "종료하기", new Vector2(0f, -230f), buttonSize,
            quitColor, quitColor, textColor);
        quit.onClick.AddListener(PauseMenu.QuitGame);

        BuildSettings();
    }

    private void BuildStars(Transform parent)
    {
        stars = new Image[Mathf.Max(0, starCount)];
        starPhase = new float[stars.Length];
        starBaseAlpha = new float[stars.Length];
        for (var i = 0; i < stars.Length; i++)
        {
            var go = new GameObject("Star", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            var anchor = new Vector2(Random.value, Random.value);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            var size = Random.Range(starSizeRange.x, starSizeRange.y);
            rt.sizeDelta = new Vector2(size, size);
            var img = go.GetComponent<Image>();
            img.sprite = circle;
            img.raycastTarget = false;
            // 대부분 흰 별, 가끔 푸른·노란 별
            var tint = Random.value;
            var color = tint < 0.15f ? lineColor : tint < 0.22f ? accentColor : Color.white;
            starBaseAlpha[i] = Random.Range(0.35f, 1f);
            color.a = starBaseAlpha[i];
            img.color = color;
            stars[i] = img;
            starPhase[i] = Random.Range(0f, Mathf.PI * 2f);
        }
    }

    private void BuildSettings()
    {
        settingsOverlay = new GameObject("SettingsOverlay", typeof(RectTransform), typeof(Image));
        settingsOverlay.transform.SetParent(transform, false);
        Stretch((RectTransform)settingsOverlay.transform);
        settingsOverlay.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);

        var window = CreatePanel("Window", settingsOverlay.transform, panelColor, lineColor, 3f);
        var windowRt = (RectTransform)window.transform;
        windowRt.anchorMin = windowRt.anchorMax = windowRt.pivot = new Vector2(0.5f, 0.5f);
        windowRt.sizeDelta = settingsWindowSize;

        var title = CreateText("Title", window.transform, "설정", 60, TextAnchor.MiddleCenter, textColor);
        Place(title.rectTransform, new Vector2(0f, -70f), new Vector2(600f, 80f));

        sfxSlider = CreateSliderRow("Sfx", window.transform, "효과음", -170f, out sfxValue);
        bgmSlider = CreateSliderRow("Bgm", window.transform, "BGM", -270f, out bgmValue);
        sfxSlider.onValueChanged.AddListener(OnSfxChanged);
        bgmSlider.onValueChanged.AddListener(OnBgmChanged);

        var close = CreateButton("Close", window.transform, "닫기", Vector2.zero, new Vector2(260f, 80f),
            accentColor, accentColor, panelColor);
        Place((RectTransform)close.transform, new Vector2(0f, -370f), new Vector2(260f, 80f));
        close.onClick.AddListener(CloseSettings);

        settingsOverlay.SetActive(false);
    }

    /// <summary>"효과음 ───●─── 80%" 한 줄 (일시정지 메뉴와 같은 모양). y는 창 윗변 기준.</summary>
    private Slider CreateSliderRow(string name, Transform parent, string label, float y, out Text valueText)
    {
        var labelText = CreateText(name + "Label", parent, label, 40, TextAnchor.MiddleLeft, textColor);
        Place(labelText.rectTransform, new Vector2(-235f, y), new Vector2(170f, 60f));

        valueText = CreateText(name + "Value", parent, "100%", 36, TextAnchor.MiddleRight, textColor);
        Place(valueText.rectTransform, new Vector2(275f, y), new Vector2(110f, 60f));

        var root = new GameObject(name + "Slider", typeof(RectTransform));
        root.transform.SetParent(parent, false);
        Place((RectTransform)root.transform, new Vector2(30f, y), new Vector2(340f, 40f));

        var bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(root.transform, false);
        var bgRt = (RectTransform)bg.transform;
        bgRt.anchorMin = new Vector2(0f, 0.5f);
        bgRt.anchorMax = new Vector2(1f, 0.5f);
        bgRt.sizeDelta = new Vector2(0f, 10f);
        bg.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);

        var fillArea = new GameObject("Fill Area", typeof(RectTransform));
        fillArea.transform.SetParent(root.transform, false);
        var fillAreaRt = (RectTransform)fillArea.transform;
        fillAreaRt.anchorMin = new Vector2(0f, 0.5f);
        fillAreaRt.anchorMax = new Vector2(1f, 0.5f);
        fillAreaRt.sizeDelta = new Vector2(-40f, 10f);
        var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fill.transform.SetParent(fillArea.transform, false);
        var fillRt = (RectTransform)fill.transform;
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = new Vector2(0f, 1f);
        fillRt.sizeDelta = Vector2.zero;
        fill.GetComponent<Image>().color = accentColor;

        var handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
        handleArea.transform.SetParent(root.transform, false);
        var handleAreaRt = (RectTransform)handleArea.transform;
        Stretch(handleAreaRt);
        handleAreaRt.offsetMin = new Vector2(20f, 0f);
        handleAreaRt.offsetMax = new Vector2(-20f, 0f);
        var handle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
        handle.transform.SetParent(handleArea.transform, false);
        var handleRt = (RectTransform)handle.transform;
        handleRt.anchorMin = new Vector2(0f, 0f);
        handleRt.anchorMax = new Vector2(0f, 1f);
        handleRt.sizeDelta = new Vector2(40f, 0f);
        var handleImg = handle.GetComponent<Image>();
        handleImg.sprite = circle;
        handleImg.color = accentColor;

        var slider = root.AddComponent<Slider>();
        slider.fillRect = fillRt;
        slider.handleRect = handleRt;
        slider.targetGraphic = handleImg;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.SetValueWithoutNotify(1f);
        var colors = slider.colors;
        colors.highlightedColor = new Color(0.9f, 0.9f, 0.9f, 1f);
        colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
        slider.colors = colors;
        return slider;
    }

    /// <summary>화면 가운데 기준으로 놓는 버튼.</summary>
    private Button CreateButton(string name, Transform parent, string label, Vector2 position, Vector2 size,
        Color fill, Color line, Color labelColor)
    {
        var go = CreatePanel(name, parent, fill, line, 2f);
        PlaceCenter((RectTransform)go.transform, position, size);
        var button = go.AddComponent<Button>();
        button.targetGraphic = go.GetComponent<Image>();
        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
        colors.selectedColor = Color.white;
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        var text = CreateText("Label", go.transform, label, 44, TextAnchor.MiddleCenter, labelColor);
        Stretch(text.rectTransform);
        return button;
    }

    private static GameObject CreatePanel(string name, Transform parent, Color fill, Color line, float lineWidth)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = fill;
        var outline = go.GetComponent<Outline>();
        outline.effectColor = line;
        outline.effectDistance = new Vector2(lineWidth, -lineWidth);
        return go;
    }

    private Text CreateText(string name, Transform parent, string value, int size, TextAnchor anchor, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<Text>();
        text.font = font;
        text.text = value;
        text.fontSize = size;
        text.fontStyle = FontStyle.Bold;
        text.alignment = anchor;
        text.color = color;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    /// <summary>부모 가운데 기준으로 놓는다.</summary>
    private static void PlaceCenter(RectTransform rt, Vector2 position, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
    }

    /// <summary>부모 윗변 가운데 기준으로 놓는다 (x는 가운데에서, y는 윗변에서).</summary>
    private static void Place(RectTransform rt, Vector2 position, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    private static Sprite CreateCircleSprite(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            name = "TitleScreenCircle",
        };
        var r = size * 0.5f;
        var pixels = new Color32[size * size];
        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            var d = Mathf.Sqrt((x + 0.5f - r) * (x + 0.5f - r) + (y + 0.5f - r) * (y + 0.5f - r));
            var a = Mathf.Clamp01(r - d);
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
    }
}
