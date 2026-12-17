using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

/// <summary>
/// 게임을 켜면 먼저 나오는 타이틀 화면. 인게임 화면을 그대로 데모로 돌린다.
///  - 행성 안에 제목 "Planet / Merge / Defense" 세 줄 (행성 크기에 맞춰 글자 크기 조절).
///  - 뒤에서는 DropController가 블럭을 궤도 위 랜덤 위치로 2초 동안 옮겨 떨어뜨리기를 반복한다.
///    적은 나오지 않고(EnemySpawner), 게임오버 대신 궤도에 걸치면 판을 조용히 비운다(MergeGame). 점수도 오르지 않는다.
///  - 우측 하단 버튼 3개: 시작하기(새 판 시작), 설정(볼륨 창), 종료하기(PauseMenu.QuitGame).
///  - 설정의 값은 SoundManager.SfxVolume / BgmVolume이라 일시정지 메뉴와 공유된다.
///  - 떠 있는 동안 HUD·메뉴 버튼 캔버스를 숨기고, PauseMenu는 IsOpen을 보고 ESC를 막는다.
/// 씬을 건드리지 않도록 MergeGame이 시작할 때 맨 위에 그려지는 캔버스를 만들어 붙인다(Create).
/// </summary>
public class TitleScreen : MonoBehaviour
{
    /// <summary>타이틀 화면이 떠 있는지. 떠 있는 동안 드롭은 데모로, 적·점수·게임오버·ESC 메뉴는 멈춘다.</summary>
    public static bool IsOpen { get; private set; }

    [Header("Text")]
    [Tooltip("행성 안 제목. 줄바꿈은 \\n")]
    [SerializeField] private string titleText = "Planet\\nMerge\\nDefense";
    [Tooltip("제목 글자 크기 = 행성 지름(화면 기준) × 이 값")]
    [SerializeField] private float titleSizeRatio = 0.2f;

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

    [Header("Layout (1920x1080 기준)")]
    [SerializeField] private Vector2 buttonSize = new(320f, 88f);
    [Tooltip("버튼 사이 간격")]
    [SerializeField] private float buttonGap = 24f;
    [Tooltip("우측 하단 모서리에서 버튼 묶음까지 거리")]
    [SerializeField] private Vector2 buttonMargin = new(64f, 64f);
    [SerializeField] private Vector2 settingsWindowSize = new(720f, 440f);

    [Header("Sound Preview")]
    [Tooltip("효과음 슬라이더를 움직일 때 들려 주는 소리의 최소 간격(초)")]
    [SerializeField] private float previewInterval = 0.15f;

    private MergeGame game;
    private Canvas[] hiddenCanvases;
    private RectTransform canvasRect;
    private Font font;
    private Sprite circle;
    private Text title;
    private GameObject settingsOverlay;
    private Slider sfxSlider;
    private Slider bgmSlider;
    private Text sfxValue;
    private Text bgmValue;
    private float lastPreviewTime = float.NegativeInfinity;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => IsOpen = false;

    /// <summary>
    /// 맨 위에 그려지는 타이틀 캔버스를 만들고 바로 띄운다. hide의 캔버스(HUD, 메뉴 버튼)는 타이틀 동안 숨긴다.
    /// EventSystem은 PauseMenu.Create가 만든다.
    /// </summary>
    public static TitleScreen Create(MergeGame game, params Canvas[] hide)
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

        var screen = go.AddComponent<TitleScreen>();
        screen.game = game;
        screen.canvasRect = (RectTransform)go.transform;
        screen.hiddenCanvases = hide;
        screen.Build();
        screen.Open();
        return screen;
    }

    private void Update()
    {
        if (!IsOpen) return;
        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && settingsOverlay.activeSelf)
            CloseSettings();
    }

    private void LateUpdate()
    {
        if (IsOpen) FitTitleToPlanet();
    }

    private void OnDestroy()
    {
        if (!IsOpen) return;
        IsOpen = false;
        SetHiddenCanvases(true);
    }

    private void Open()
    {
        IsOpen = true;
        SetHiddenCanvases(false);
        gameObject.SetActive(true);
    }

    /// <summary>시작하기: 데모 판을 비우고 새 판을 시작한다.</summary>
    public void StartGame()
    {
        IsOpen = false;
        PlayerPrefs.Save();
        gameObject.SetActive(false);
        SetHiddenCanvases(true);
        if (game != null) game.Restart();
    }

    private void SetHiddenCanvases(bool visible)
    {
        if (hiddenCanvases == null) return;
        foreach (var c in hiddenCanvases)
            if (c != null) c.enabled = visible;
    }

    /// <summary>제목을 첫 행성의 화면 위치에 놓고, 글자 크기를 행성 크기에 맞춘다.</summary>
    private void FitTitleToPlanet()
    {
        var cam = Camera.main;
        var planet = game != null ? game.FirstPlanet : null;
        if (cam == null || planet == null || title == null) return;

        Vector2 center = cam.WorldToScreenPoint(planet.Center);
        Vector2 edge = cam.WorldToScreenPoint(planet.Center + Vector2.right * planet.Radius);
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, center, null, out var localCenter))
            return;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, edge, null, out var localEdge);

        var diameter = Mathf.Abs(localEdge.x - localCenter.x) * 2f;
        var rt = title.rectTransform;
        rt.anchoredPosition = localCenter;
        rt.sizeDelta = new Vector2(diameter, diameter);
        title.fontSize = Mathf.Max(12, Mathf.RoundToInt(diameter * titleSizeRatio));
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

    // ───────────────────────── UI 만들기 ─────────────────────────

    private void Build()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        circle = CreateCircleSprite(64);

        // 행성 안 제목 (위치·크기는 LateUpdate에서 행성에 맞춤). 테두리색으로 은은한 빛
        title = CreateText("Title", transform, titleText.Replace("\\n", "\n"), 80, TextAnchor.MiddleCenter, textColor);
        title.lineSpacing = 0.9f;
        var titleRt = title.rectTransform;
        titleRt.anchorMin = titleRt.anchorMax = titleRt.pivot = new Vector2(0.5f, 0.5f);
        var glow = title.gameObject.AddComponent<Outline>();
        glow.effectColor = new Color(lineColor.r, lineColor.g, lineColor.b, 0.8f);
        glow.effectDistance = new Vector2(3f, -3f);

        // 우측 하단 버튼 3개 (위에서부터 시작하기, 설정, 종료하기)
        var step = buttonSize.y + buttonGap;
        var start = CreateCornerButton("Start", "시작하기", step * 2f, accentColor, accentColor, panelColor);
        start.onClick.AddListener(StartGame);
        var settings = CreateCornerButton("Settings", "설정", step, panelColor, lineColor, textColor);
        settings.onClick.AddListener(OpenSettings);
        var quit = CreateCornerButton("Quit", "종료하기", 0f, quitColor, quitColor, textColor);
        quit.onClick.AddListener(PauseMenu.QuitGame);

        BuildSettings();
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

        var heading = CreateText("Title", window.transform, "설정", 60, TextAnchor.MiddleCenter, textColor);
        Place(heading.rectTransform, new Vector2(0f, -70f), new Vector2(600f, 80f));

        sfxSlider = CreateSliderRow("Sfx", window.transform, "효과음", -170f, out sfxValue);
        bgmSlider = CreateSliderRow("Bgm", window.transform, "BGM", -270f, out bgmValue);
        sfxSlider.onValueChanged.AddListener(OnSfxChanged);
        bgmSlider.onValueChanged.AddListener(OnBgmChanged);

        var closeGo = CreatePanel("Close", window.transform, accentColor, accentColor, 2f);
        Place((RectTransform)closeGo.transform, new Vector2(0f, -370f), new Vector2(260f, 80f));
        var close = SetupButton(closeGo, "닫기", panelColor);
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

    /// <summary>우측 하단 기준 버튼. raise는 맨 아래 버튼 자리에서 위로 올린 거리.</summary>
    private Button CreateCornerButton(string name, string label, float raise, Color fill, Color line, Color labelColor)
    {
        var go = CreatePanel(name, transform, fill, line, 2f);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f);
        rt.anchoredPosition = new Vector2(-buttonMargin.x, buttonMargin.y + raise);
        rt.sizeDelta = buttonSize;
        return SetupButton(go, label, labelColor);
    }

    private Button SetupButton(GameObject go, string label, Color labelColor)
    {
        var button = go.AddComponent<Button>();
        button.targetGraphic = go.GetComponent<Image>();
        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
        colors.selectedColor = Color.white;
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        var text = CreateText("Label", go.transform, label, 40, TextAnchor.MiddleCenter, labelColor);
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
