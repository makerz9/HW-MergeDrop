using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// 좌측 상단 메뉴 버튼과 일시정지 메뉴.
///  - 버튼(또는 ESC)을 누르면 게임이 멈추고(시간 배율 0) 어두운 배경 위에 메뉴 창이 뜬다.
///  - 메뉴: 효과음 슬라이드바, BGM 슬라이드바, 다시하기(새 판), 재개하기(이어서), 게임종료(빨간 버튼).
///  - 슬라이더 값은 SoundManager.SfxVolume / BgmVolume로 바로 적용되고 PlayerPrefs에 남는다.
/// 씬을 건드리지 않도록 MergeGame이 시작할 때 HUD와 따로 위에 그려지는 캔버스를 만들어 붙인다(Create).
/// 버튼 자리를 내려고 HUD 좌측 상단 요소(점수·체력·스탯)를 hudShift만큼 아래로 내린다.
/// 게임오버 연출 중에는 시간 배율을 건드리지 않는다(GameOverEffect가 다룸).
/// </summary>
public class PauseMenu : MonoBehaviour
{
    /// <summary>메뉴가 열려 있는지. 열려 있는 동안 드롭 입력을 막는다.</summary>
    public static bool IsPaused { get; private set; }

    [Header("Colors")]
    [Tooltip("UI 글자색 (아트 가이드 #E8F1FF)")]
    [SerializeField] private Color textColor = new(0.91f, 0.945f, 1f, 1f);
    [Tooltip("강조색: 슬라이더 채움·손잡이 (아트 가이드 #FFE14D)")]
    [SerializeField] private Color accentColor = new(1f, 0.882f, 0.302f, 1f);
    [Tooltip("테두리색 (아트 가이드 행성 외곽선 #7FA8FF)")]
    [SerializeField] private Color lineColor = new(0.498f, 0.659f, 1f, 1f);
    [Tooltip("버튼·창 바탕 (아트 가이드 행성 속 #141B33)")]
    [SerializeField] private Color panelColor = new(0.078f, 0.106f, 0.2f, 0.95f);
    [Tooltip("게임종료 버튼 색 (네온 빨강)")]
    [SerializeField] private Color quitColor = new(1f, 0.3f, 0.36f, 1f);
    [Tooltip("메뉴가 열렸을 때 게임 화면을 덮는 어두운 배경")]
    [SerializeField] private Color dimColor = new(0f, 0f, 0f, 0.6f);

    [Header("Layout (1920x1080 기준)")]
    [Tooltip("메뉴 버튼 크기")]
    [SerializeField] private float buttonSize = 72f;
    [Tooltip("메뉴 버튼 위치 (좌측 상단 기준, 아래가 -)")]
    [SerializeField] private Vector2 buttonPosition = new(48f, -32f);
    [Tooltip("버튼 자리를 내려고 HUD 좌측 상단 요소를 내리는 거리")]
    [SerializeField] private float hudShift = 96f;
    [Tooltip("메뉴 창 크기")]
    [SerializeField] private Vector2 windowSize = new(720f, 680f);

    [Header("Sound Preview")]
    [Tooltip("효과음 슬라이더를 움직일 때 들려 주는 소리의 최소 간격(초)")]
    [SerializeField] private float previewInterval = 0.15f;

    private MergeGame game;
    private Font font;
    private Sprite circle;
    private GameObject overlay;
    private Slider sfxSlider;
    private Slider bgmSlider;
    private Text sfxValue;
    private Text bgmValue;
    private bool frozeTime;
    private float savedTimeScale = 1f;
    private float lastPreviewTime = float.NegativeInfinity;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => IsPaused = false;

    /// <summary>HUD 위에 그려지는 메뉴 캔버스를 만들고, 없으면 UI 입력용 EventSystem도 만든다.</summary>
    public static PauseMenu Create(Transform hudCanvas, MergeGame game)
    {
        var go = new GameObject("PauseMenu", typeof(RectTransform));
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100; // HUD·결과 화면보다 위
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        // 이 캔버스에만 레이캐스터를 둬서, 메뉴 말고 HUD 글자는 클릭(드롭)을 가로막지 않는다
        go.AddComponent<GraphicRaycaster>();

        if (EventSystem.current == null && Object.FindAnyObjectByType<EventSystem>() == null)
        {
            _ = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }

        var menu = go.AddComponent<PauseMenu>();
        menu.game = game;
        menu.Build();
        if (hudCanvas != null) menu.ShiftHud(hudCanvas);
        return menu;
    }

    private void Update()
    {
        // 타이틀 화면이 떠 있는 동안에는 ESC로 메뉴를 열지 않는다
        if (TitleScreen.IsOpen) return;
        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            if (IsPaused) Resume();
            else Pause();
        }
    }

    private void OnDestroy()
    {
        if (!IsPaused) return;
        IsPaused = false;
        if (frozeTime) Time.timeScale = savedTimeScale;
    }

    /// <summary>메뉴를 열고 게임을 멈춘다.</summary>
    public void Pause()
    {
        if (IsPaused) return;
        // 모행성 대폭발 연출 중에는 메뉴를 열지 않는다 (결과가 뜬 뒤에는 열 수 있음)
        if (game != null && game.IsPlanetExploding) return;
        IsPaused = true;
        // 게임오버 연출 중이면 시간은 GameOverEffect가 다루므로 그대로 둔다
        frozeTime = game == null || !game.IsGameOver;
        if (frozeTime)
        {
            savedTimeScale = Time.timeScale;
            Time.timeScale = 0f;
        }
        sfxSlider.SetValueWithoutNotify(SoundManager.SfxVolume);
        bgmSlider.SetValueWithoutNotify(SoundManager.BgmVolume);
        UpdateValueTexts();
        overlay.SetActive(true);
    }

    /// <summary>메뉴를 닫고 멈춘 곳부터 이어서 한다.</summary>
    public void Resume()
    {
        if (!IsPaused) return;
        // Close가 frozeTime을 지우므로 먼저 읽어 둔다 (안 그러면 시간이 0에 멈춘 채 남음)
        var restoreTime = frozeTime && (game == null || !game.IsGameOver);
        Close();
        if (restoreTime) Time.timeScale = savedTimeScale;
    }

    /// <summary>메뉴를 닫고 판을 처음부터 다시 시작한다.</summary>
    public void RestartGame()
    {
        Close();
        Time.timeScale = 1f; // 재시작은 늘 정상 속도로 (게임오버 연출도 MergeGame.Restart에서 되돌림)
        if (game != null) game.Restart();
    }

    /// <summary>
    /// 게임을 끈다. 빌드에서는 앱 종료, 에디터에서는 Play 모드를 멈춘다.
    /// 타이틀 화면의 "종료하기"도 같은 처리를 쓰도록 static으로 둔다.
    /// </summary>
    public static void QuitGame()
    {
        PlayerPrefs.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void Close()
    {
        IsPaused = false;
        frozeTime = false;
        overlay.SetActive(false);
        PlayerPrefs.Save();
    }

    private void OnSfxChanged(float value)
    {
        SoundManager.SfxVolume = value;
        UpdateValueTexts();
        // 크기를 귀로 확인하도록 짧은 소리를 들려 준다 (너무 자주 겹치지 않게)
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

        BuildMenuButton();

        // 화면 전체를 덮는 어두운 배경 (뒤 클릭도 막음)
        overlay = new GameObject("Overlay", typeof(RectTransform), typeof(Image));
        overlay.transform.SetParent(transform, false);
        Stretch((RectTransform)overlay.transform);
        overlay.GetComponent<Image>().color = dimColor;

        var window = CreatePanel("Window", overlay.transform, panelColor, lineColor, 3f);
        var windowRt = (RectTransform)window.transform;
        windowRt.anchorMin = windowRt.anchorMax = windowRt.pivot = new Vector2(0.5f, 0.5f);
        windowRt.sizeDelta = windowSize;

        var title = CreateText("Title", window.transform, "메뉴", 60, TextAnchor.MiddleCenter, textColor);
        Place(title.rectTransform, new Vector2(0f, -70f), new Vector2(600f, 80f));

        sfxSlider = CreateSliderRow("Sfx", window.transform, "효과음", -170f, out sfxValue);
        bgmSlider = CreateSliderRow("Bgm", window.transform, "BGM", -270f, out bgmValue);
        sfxSlider.onValueChanged.AddListener(OnSfxChanged);
        bgmSlider.onValueChanged.AddListener(OnBgmChanged);

        var rowButtonSize = new Vector2(260f, 96f);
        var restart = CreateButton("Restart", window.transform, "다시하기", new Vector2(-150f, -460f),
            rowButtonSize, panelColor, lineColor, textColor);
        restart.onClick.AddListener(RestartGame);
        var resume = CreateButton("Resume", window.transform, "재개하기", new Vector2(150f, -460f),
            rowButtonSize, accentColor, accentColor, panelColor);
        resume.onClick.AddListener(Resume);
        // 크기·글꼴은 다른 버튼과 같고 색만 빨강
        var quit = CreateButton("Quit", window.transform, "게임종료", new Vector2(0f, -580f),
            rowButtonSize, quitColor, quitColor, textColor);
        quit.onClick.AddListener(QuitGame);

        overlay.SetActive(false);
    }

    private void BuildMenuButton()
    {
        var go = CreatePanel("MenuButton", transform, panelColor, lineColor, 2f);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = buttonPosition;
        rt.sizeDelta = new Vector2(buttonSize, buttonSize);
        var button = go.AddComponent<Button>();
        button.targetGraphic = go.GetComponent<Image>();
        SetButtonColors(button);
        button.onClick.AddListener(Pause);

        // 가로줄 세 개 (햄버거 아이콘)
        var barWidth = buttonSize * 0.5f;
        var barHeight = Mathf.Max(4f, buttonSize * 0.07f);
        for (var i = -1; i <= 1; i++)
        {
            var bar = new GameObject("Bar", typeof(RectTransform), typeof(Image));
            bar.transform.SetParent(go.transform, false);
            var barRt = (RectTransform)bar.transform;
            barRt.anchorMin = barRt.anchorMax = barRt.pivot = new Vector2(0.5f, 0.5f);
            barRt.anchoredPosition = new Vector2(0f, i * buttonSize * 0.18f);
            barRt.sizeDelta = new Vector2(barWidth, barHeight);
            var img = bar.GetComponent<Image>();
            img.color = textColor;
            img.raycastTarget = false;
        }
    }

    /// <summary>"효과음 ───●─── 80%" 한 줄. y는 창 윗변 기준.</summary>
    private Slider CreateSliderRow(string name, Transform parent, string label, float y, out Text valueText)
    {
        var labelText = CreateText(name + "Label", parent, label, 40, TextAnchor.MiddleLeft, textColor);
        Place(labelText.rectTransform, new Vector2(-235f, y), new Vector2(170f, 60f));

        valueText = CreateText(name + "Value", parent, "100%", 36, TextAnchor.MiddleRight, textColor);
        Place(valueText.rectTransform, new Vector2(275f, y), new Vector2(110f, 60f));

        var root = new GameObject(name + "Slider", typeof(RectTransform));
        root.transform.SetParent(parent, false);
        var rootRt = (RectTransform)root.transform;
        Place(rootRt, new Vector2(30f, y), new Vector2(340f, 40f));

        // 바탕 줄
        var bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(root.transform, false);
        var bgRt = (RectTransform)bg.transform;
        bgRt.anchorMin = new Vector2(0f, 0.5f);
        bgRt.anchorMax = new Vector2(1f, 0.5f);
        bgRt.sizeDelta = new Vector2(0f, 10f);
        bg.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);

        // 채움
        var fillArea = new GameObject("Fill Area", typeof(RectTransform));
        fillArea.transform.SetParent(root.transform, false);
        var fillAreaRt = (RectTransform)fillArea.transform;
        fillAreaRt.anchorMin = new Vector2(0f, 0.5f);
        fillAreaRt.anchorMax = new Vector2(1f, 0.5f);
        fillAreaRt.sizeDelta = new Vector2(-40f, 10f); // 채움 끝이 손잡이 가운데에 오게 양옆 20씩 안쪽
        var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fill.transform.SetParent(fillArea.transform, false);
        var fillRt = (RectTransform)fill.transform;
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = new Vector2(0f, 1f);
        fillRt.sizeDelta = Vector2.zero;
        fill.GetComponent<Image>().color = accentColor;

        // 손잡이 (동그라미)
        var handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
        handleArea.transform.SetParent(root.transform, false);
        var handleAreaRt = (RectTransform)handleArea.transform;
        Stretch(handleAreaRt);
        handleAreaRt.offsetMin = new Vector2(20f, 0f); // 손잡이가 끝에서 반쯤 삐져나가지 않게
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

    private Button CreateButton(string name, Transform parent, string label, Vector2 position, Vector2 size,
        Color fill, Color line, Color labelColor)
    {
        var go = CreatePanel(name, parent, fill, line, 2f);
        Place((RectTransform)go.transform, position, size);
        var button = go.AddComponent<Button>();
        button.targetGraphic = go.GetComponent<Image>();
        SetButtonColors(button);
        var text = CreateText("Label", go.transform, label, 40, TextAnchor.MiddleCenter, labelColor);
        Stretch(text.rectTransform);
        return button;
    }

    private static void SetButtonColors(Button button)
    {
        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
        colors.selectedColor = Color.white;
        colors.fadeDuration = 0.08f;
        button.colors = colors;
    }

    /// <summary>바탕색 Image + 테두리(Outline) 패널.</summary>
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

    /// <summary>HUD 캔버스에서 좌측 상단에 붙은 요소(점수·체력·스탯)를 버튼 아래로 내린다.</summary>
    private void ShiftHud(Transform hudCanvas)
    {
        if (hudShift == 0f) return;
        var topLeft = new Vector2(0f, 1f);
        foreach (Transform child in hudCanvas)
        {
            if (child is not RectTransform rt) continue;
            if (rt.anchorMin != topLeft || rt.anchorMax != topLeft) continue;
            rt.anchoredPosition += Vector2.down * hudShift;
        }
    }

    /// <summary>슬라이더 손잡이용 흰 동그라미 스프라이트 (가장자리 부드럽게).</summary>
    private static Sprite CreateCircleSprite(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            name = "PauseMenuCircle",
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
