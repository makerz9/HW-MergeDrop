using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 머지 드롭 플레이 씬과 필요한 에셋(스프라이트, 단계 테이블, 물리 재질, 조각 프리팹)을 만든다.
/// 메뉴: MergeDrop/Build Scene. 다시 실행하면 같은 구성으로 덮어쓴다(단계 테이블 값은 유지).
/// </summary>
public static class MergeDropSceneBuilder
{
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const string ArtDir = "Assets/02.Art";
    private const string DataDir = "Assets/03.Data";
    private const string PrefabDir = "Assets/04.Prefab";

    private const string CirclePath = ArtDir + "/Circle.png"; // 이전 버전 산출물, 정리용
    private const int PolygonTextureSize = 256;
    private const string SquarePath = ArtDir + "/Square.png";
    private const string TierTablePath = DataDir + "/PieceTierTable.asset";
    private const string PhysicsMaterialPath = DataDir + "/Piece.physicsMaterial2D";
    private const string PiecePrefabPath = PrefabDir + "/Piece.prefab";

    // 지형 레이아웃 (월드 단위): 디펜스 게임 길 모양
    private const float PathWidth = 1.5f;
    private const float WallThickness = 0.15f;
    private const float PathTopY = 4.2f;     // 양끝 열린 입구 높이
    private const float PathBottomY = -5.2f; // 아래쪽 가로 길 가운데
    // #27 가운데 길을 경계선(3.4) 위로 올림 — 가운데 길 윗벽에 조각이 얹혀 금방 게임오버되던 문제
    private const float PathMiddleTopY = 3.8f; // 가운데 위쪽 가로 길 가운데
    private const float PathOuterX = 10f;    // 왼쪽·오른쪽 세로 길 가운데
    private const float PathInnerX = 2f;     // 가운데 두 세로 길 가운데
    private const float InnerHalfWidth = PathOuterX + PathWidth * 0.5f; // 조각이 움직일 수 있는 범위
    private const float FloorTopY = PathBottomY - PathWidth * 0.5f;
    // #23 드롭 범위를 길 사이로 제한 — 조각이 양끝 세로 길 위로 가서 길 안에 들어가지 않게
    private const float DropHalfWidth = PathOuterX - PathWidth * 0.5f - WallThickness; // 9.1
    // #27 가운데 드롭 금지 구간 ±2.9 — 가운데 두 세로 길과 그 위 가로 길 위에는 조각을 놓지 못하게
    private const float DropBlockedHalfWidth = PathInnerX + PathWidth * 0.5f + WallThickness; // 2.9
    private const float DangerLineY = 3.4f;
    private const float HoldY = 5.2f;

    private static readonly Color BackgroundColor = new(0.11f, 0.12f, 0.16f);
    private static readonly Color WallColor = new(0.36f, 0.38f, 0.46f);
    private static readonly Color DangerColor = new(1f, 0.45f, 0.45f, 0.6f);
    private static readonly Color BestColor = new(1f, 0.824f, 0.247f); // #FFD23F

    [MenuItem("MergeDrop/Build Scene")]
    public static void Build()
    {
        EnsureFolder(ArtDir);
        EnsureFolder(DataDir);
        EnsureFolder(PrefabDir);

        // #3 원 스프라이트 삭제·다각형 연결 — 조각을 정다각형으로 바꾸면서 쓰지 않게 됨
        if (File.Exists(CirclePath)) AssetDatabase.DeleteAsset(CirclePath);
        var square = CreateSprite(SquarePath, 4, false);
        CreateTierTable();
        var defaultShape = AssignTierShapes();
        var material = CreatePhysicsMaterial();
        CreatePiecePrefab(defaultShape, material);
        AssetDatabase.SaveAssets();

        BuildScene(square);
        Debug.Log("[MergeDrop] Scene built: " + ScenePath);
    }

    // ---------- Assets ----------

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        var parent = Path.GetDirectoryName(path)!.Replace('\\', '/');
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    // #3 정다각형 텍스처 생성 추가 — 단계별 다각형 스프라이트를 코드로 만들려고
    /// <summary>
    /// 흰색 도형 PNG를 만들어 1 유닛 크기의 Sprite로 가져온다.
    /// sides = 0이면 꽉 찬 사각형, 3 이상이면 외접원이 텍스처에 꽉 차는 정다각형(첫 꼭짓점이 위).
    /// </summary>
    private static Sprite CreateSprite(string path, int size, bool polygon, int sides = 0)
    {
        if (!File.Exists(path))
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var center = (size - 1) * 0.5f;
            var circumradius = size * 0.5f - 1f;
            var apothem = circumradius * Mathf.Cos(Mathf.PI / Mathf.Max(3, sides));
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var a = 1f;
                if (polygon)
                {
                    // 각 변의 바깥 법선 방향으로 잰 거리 중 최소값 = 가장 가까운 변까지의 거리
                    var px = x - center;
                    var py = y - center;
                    var minDist = float.MaxValue;
                    for (var i = 0; i < sides; i++)
                    {
                        var normal = Mathf.PI * 0.5f + (i + 0.5f) * Mathf.PI * 2f / sides;
                        var d = apothem - (px * Mathf.Cos(normal) + py * Mathf.Sin(normal));
                        if (d < minDist) minDist = d;
                    }
                    a = Mathf.Clamp01(minDist + 0.5f); // 가장자리 1px 안티에일리어싱
                }
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
        }

        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = size;
        importer.mipmapEnabled = false;
        importer.filterMode = polygon ? FilterMode.Bilinear : FilterMode.Point;
        importer.alphaIsTransparency = true;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static void CreateTierTable()
    {
        var table = AssetDatabase.LoadAssetAtPath<PieceTierTable>(TierTablePath);
        if (table != null) return; // 이미 조정한 값이 있으면 유지

        table = ScriptableObject.CreateInstance<PieceTierTable>();
        Unsupported.SmartReset(table); // Reset()이 기본 단계 값을 채운다
        table.name = "PieceTierTable";
        AssetDatabase.CreateAsset(table, TierTablePath);
        EditorUtility.SetDirty(table);
    }

    // #3 단계별 도형 스프라이트 생성·연결 — 테이블 한곳에서 도형을 관리하려고
    /// <summary>
    /// 단계마다 변 수(비어 있으면 단계+3)에 맞는 다각형 스프라이트를 만들어 테이블에 연결한다.
    /// 반환값은 프리팹 기본 스프라이트로 쓸 0단계 도형.
    /// </summary>
    private static Sprite AssignTierShapes()
    {
        var table = AssetDatabase.LoadAssetAtPath<PieceTierTable>(TierTablePath);
        var so = new SerializedObject(table);
        var tiers = so.FindProperty("tiers");
        Sprite first = null;
        for (var i = 0; i < tiers.arraySize; i++)
        {
            var tier = tiers.GetArrayElementAtIndex(i);
            var sidesProp = tier.FindPropertyRelative("sides");
            if (sidesProp.intValue < 3) sidesProp.intValue = i + 3;
            var sides = sidesProp.intValue;
            var sprite = CreateSprite($"{ArtDir}/Poly{sides}.png", PolygonTextureSize, true, sides);
            tier.FindPropertyRelative("sprite").objectReferenceValue = sprite;
            if (i == 0) first = sprite;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(table);
        return first;
    }

    private static PhysicsMaterial2D CreatePhysicsMaterial()
    {
        var mat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(PhysicsMaterialPath);
        if (mat == null)
        {
            mat = new PhysicsMaterial2D("Piece");
            AssetDatabase.CreateAsset(mat, PhysicsMaterialPath);
        }
        mat.friction = 0.3f;
        mat.bounciness = 0.05f;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void CreatePiecePrefab(Sprite shape, PhysicsMaterial2D material)
    {
        var go = new GameObject("Piece");
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = shape;
        var rb = go.AddComponent<Rigidbody2D>();
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.gravityScale = 1.5f;
        // #3 원 콜라이더 → 다각형 콜라이더 — 보이는 모양 그대로 부딪히게
        var col = go.AddComponent<PolygonCollider2D>();
        col.SetPath(0, Piece.RegularPolygon(3, 0.5f)); // 실제 꼭짓점은 Piece.Setup()이 단계별로 다시 설정
        col.sharedMaterial = material;
        go.AddComponent<Piece>();
        // #26 조각 공격 — 떨어뜨린 조각이 가까운 적에게 투사체를 쏘게
        go.AddComponent<PieceAttack>();

        PrefabUtility.SaveAsPrefabAsset(go, PiecePrefabPath);
        Object.DestroyImmediate(go);
    }

    // ---------- Scene ----------

    private static void BuildScene(Sprite square)
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        // 씬을 연 뒤에 에셋을 불러와야 씬 참조가 끊기지 않는다
        var table = AssetDatabase.LoadAssetAtPath<PieceTierTable>(TierTablePath);
        var piecePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PiecePrefabPath).GetComponent<Piece>();

        foreach (var name in new[] { "MergeDrop", "HUD" })
        {
            var old = GameObject.Find(name);
            if (old != null) Object.DestroyImmediate(old);
        }

        // 카메라
        var cam = Camera.main;
        if (cam == null)
        {
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            cam = camGo.AddComponent<Camera>();
        }
        cam.orthographic = true;
        cam.orthographicSize = 7f;
        cam.transform.position = new Vector3(0f, 0f, -10f);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = BackgroundColor;

        var root = new GameObject("MergeDrop");

        // 지형: 왼쪽 위에서 내려와 → 위 → 아래 → 오른쪽 위로 나가는 길. 길 양옆이 벽이다.
        var terrainGo = new GameObject("Terrain");
        terrainGo.transform.SetParent(root.transform);
        var terrain = terrainGo.AddComponent<PathTerrain>();
        terrain.Setup(new[]
        {
            new Vector2(-PathOuterX, PathTopY),
            new Vector2(-PathOuterX, PathBottomY),
            new Vector2(-PathInnerX, PathBottomY),
            new Vector2(-PathInnerX, PathMiddleTopY),
            new Vector2(PathInnerX, PathMiddleTopY),
            new Vector2(PathInnerX, PathBottomY),
            new Vector2(PathOuterX, PathBottomY),
            new Vector2(PathOuterX, PathTopY),
        }, PathWidth, WallThickness, square, WallColor);
        terrain.Rebuild();

        // 바닥: 아래 가로 길 밑에 전체 폭으로 깔아 가운데 두 세로 길 사이 틈을 막는다
        var bottomY = FloorTopY - WallThickness; // 아래 가로 길 바깥 벽의 밑면
        var floor = new GameObject("Floor");
        floor.transform.SetParent(terrainGo.transform);
        floor.transform.position = new Vector3(0f, bottomY - WallThickness * 0.5f, 0f);
        floor.transform.localScale = new Vector3((InnerHalfWidth + WallThickness) * 2f, WallThickness, 1f);
        var floorSr = floor.AddComponent<SpriteRenderer>();
        floorSr.sprite = square;
        floorSr.color = WallColor;
        floor.AddComponent<BoxCollider2D>().size = Vector2.one;

        // #23 입구 뚜껑 — 조각이 길 밖에만 쌓이도록 양끝 열린 입구를 위에서 막는다 (적은 물리가 없어 지나간다)
        foreach (var x in new[] { -PathOuterX, PathOuterX })
        {
            var lid = new GameObject("EntranceLid");
            lid.transform.SetParent(terrainGo.transform);
            lid.transform.position = new Vector3(x, PathTopY, 0f);
            lid.transform.localScale = new Vector3(PathWidth + WallThickness * 2f, WallThickness, 1f);
            var lidSr = lid.AddComponent<SpriteRenderer>();
            lidSr.sprite = square;
            lidSr.color = WallColor;
            lidSr.sortingOrder = -18;
            lid.AddComponent<BoxCollider2D>().size = Vector2.one;
        }

        // 경계선
        var line = new GameObject("DangerLine");
        line.transform.SetParent(root.transform);
        line.transform.position = new Vector3(0f, DangerLineY, 0f);
        line.transform.localScale = new Vector3(InnerHalfWidth * 2f, 0.05f, 1f);
        var lineSr = line.AddComponent<SpriteRenderer>();
        lineSr.sprite = square;
        lineSr.color = DangerColor;
        lineSr.sortingOrder = 50;

        // 드롭 위치 가이드선
        var guide = new GameObject("DropGuide");
        guide.transform.SetParent(root.transform);
        var guideHeight = HoldY - FloorTopY;
        guide.transform.position = new Vector3(0f, FloorTopY + guideHeight * 0.5f, 0f);
        guide.transform.localScale = new Vector3(0.03f, guideHeight, 1f);
        var guideSr = guide.AddComponent<SpriteRenderer>();
        guideSr.sprite = square;
        guideSr.color = new Color(1f, 1f, 1f, 0.15f);
        guideSr.sortingOrder = -10;

        var pieces = new GameObject("Pieces");
        pieces.transform.SetParent(root.transform);

        var previewAnchor = new GameObject("NextPreview");
        previewAnchor.transform.SetParent(root.transform);
        previewAnchor.transform.position = new Vector3(InnerHalfWidth + 0.7f, HoldY + 0.4f, 0f);

        var hud = BuildHud();

        // 게임 오브젝트
        var gameGo = new GameObject("Game");
        gameGo.transform.SetParent(root.transform);
        var game = gameGo.AddComponent<MergeGame>();
        var drop = gameGo.AddComponent<DropController>();

        SetRefs(game,
            ("tierTable", table),
            ("piecePrefab", piecePrefab),
            ("pieceRoot", pieces.transform),
            ("dangerLine", lineSr),
            ("dropController", drop),
            ("hud", hud));

        var so = new SerializedObject(drop);
        so.FindProperty("game").objectReferenceValue = game;
        so.FindProperty("worldCamera").objectReferenceValue = cam;
        // #23 드롭 범위 ±9.1 — 양끝 세로 길 위로는 못 가게
        so.FindProperty("innerLeft").floatValue = -DropHalfWidth;
        so.FindProperty("innerRight").floatValue = DropHalfWidth;
        so.FindProperty("blockedMin").floatValue = -DropBlockedHalfWidth;
        so.FindProperty("blockedMax").floatValue = DropBlockedHalfWidth;
        so.FindProperty("holdY").floatValue = HoldY;
        so.FindProperty("nextPreviewAnchor").objectReferenceValue = previewAnchor.transform;
        so.FindProperty("dropGuide").objectReferenceValue = guideSr;
        so.ApplyModifiedPropertiesWithoutUndo();

        // #25 적 스포너 — 길 입구 A에서 적을 주기적으로 내보낸다
        var spawnerGo = new GameObject("EnemySpawner");
        spawnerGo.transform.SetParent(root.transform);
        var spawner = spawnerGo.AddComponent<EnemySpawner>();
        SetRefs(spawner,
            ("game", game),
            ("path", terrain),
            ("square", square));
        // #27 적 체력 20
        var spawnerSo = new SerializedObject(spawner);
        spawnerSo.FindProperty("maxHealth").intValue = 20;
        spawnerSo.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static GameHud BuildHud()
    {
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var canvasGo = new GameObject("HUD");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        var hud = canvasGo.AddComponent<GameHud>();

        var score = CreateText("Score", canvasGo.transform, font, 56, TextAnchor.UpperLeft);
        var scoreRt = score.rectTransform;
        scoreRt.anchorMin = scoreRt.anchorMax = scoreRt.pivot = new Vector2(0f, 1f);
        scoreRt.anchoredPosition = new Vector2(48f, -40f);
        scoreRt.sizeDelta = new Vector2(600f, 80f);

        var next = CreateText("NextLabel", canvasGo.transform, font, 36, TextAnchor.MiddleCenter);
        var nextRt = next.rectTransform;
        nextRt.anchorMin = nextRt.anchorMax = new Vector2(0.5f, 0.5f);
        nextRt.anchoredPosition = new Vector2(880f, 520f);
        nextRt.sizeDelta = new Vector2(200f, 50f);
        next.text = "NEXT";

        // #3 BEST 텍스트·개수 패널·게임오버 팝업 구성 — 새 HUD 요소 배치
        var best = CreateText("Best", canvasGo.transform, font, 44, TextAnchor.UpperLeft);
        var bestRt = best.rectTransform;
        bestRt.anchorMin = bestRt.anchorMax = bestRt.pivot = new Vector2(0f, 1f);
        bestRt.anchoredPosition = new Vector2(48f, -110f);
        bestRt.sizeDelta = new Vector2(600f, 60f);
        best.color = BestColor;

        // 단계별 개수 패널 (줄은 GameHud.BuildCountRows가 실행 중에 만든다)
        var counts = new GameObject("TierCounts", typeof(RectTransform)).GetComponent<RectTransform>();
        counts.SetParent(canvasGo.transform, false);
        counts.anchorMin = counts.anchorMax = counts.pivot = new Vector2(0f, 1f);
        counts.anchoredPosition = new Vector2(52f, -200f);
        counts.sizeDelta = new Vector2(240f, 560f);

        // 게임오버 팝업
        var panel = new GameObject("GameOverPanel", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        panel.transform.SetParent(canvasGo.transform, false);
        var panelRt = (RectTransform)panel.transform;
        panelRt.anchorMin = Vector2.zero;
        panelRt.anchorMax = Vector2.one;
        panelRt.offsetMin = panelRt.offsetMax = Vector2.zero;
        panel.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.65f);
        panel.GetComponent<Image>().raycastTarget = false;
        var group = panel.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;

        var title = CreateCenteredText("Title", panel.transform, font, 96, 180f);
        title.text = "GAME OVER";
        var finalScore = CreateCenteredText("FinalScore", panel.transform, font, 64, 30f);
        var finalBest = CreateCenteredText("FinalBest", panel.transform, font, 64, -60f);
        finalBest.color = BestColor;
        var hint = CreateCenteredText("RestartHint", panel.transform, font, 40, -200f);
        hint.text = "Press R to restart";
        panel.SetActive(false);

        SetRefs(hud,
            ("scoreText", score),
            ("bestText", best),
            ("countPanel", counts),
            ("font", font),
            ("gameOverGroup", group),
            ("gameOverTitle", title),
            ("finalScoreText", finalScore),
            ("finalBestText", finalBest),
            ("restartHint", hint));
        return hud;
    }

    private static Text CreateCenteredText(string name, Transform parent, Font font, int size, float y)
    {
        var text = CreateText(name, parent, font, size, TextAnchor.MiddleCenter);
        var rt = text.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, y);
        rt.sizeDelta = new Vector2(1200f, size * 1.4f);
        return text;
    }

    private static Text CreateText(string name, Transform parent, Font font, int size, TextAnchor anchor)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.alignment = anchor;
        text.color = Color.white;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    private static void SetRefs(Object target, params (string name, Object value)[] fields)
    {
        var so = new SerializedObject(target);
        foreach (var (name, value) in fields)
            so.FindProperty(name).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
