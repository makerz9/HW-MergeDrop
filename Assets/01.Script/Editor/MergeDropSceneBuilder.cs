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

    private const string CirclePath = ArtDir + "/Circle.png";
    private const string SquarePath = ArtDir + "/Square.png";
    private const string TrianglePath = ArtDir + "/Triangle.png";
    private const string OrbitRingPath = ArtDir + "/OrbitDashedRing.png";
    private const string DashedRingPath = ArtDir + "/DashedRing.png";
    private const string TierTablePath = DataDir + "/PieceTierTable.asset";
    private const string PhysicsMaterialPath = DataDir + "/Piece.physicsMaterial2D";
    private const string PiecePrefabPath = PrefabDir + "/Piece.prefab";
    private const string EnemyPrefabPath = PrefabDir + "/Enemy.prefab";
    private const string TriangleEnemyPrefabPath = PrefabDir + "/EnemyTriangle.prefab";

    // 행성 레이아웃 (월드 단위, 행성 중심 = 원점)
    private const float PlanetRadius = 3.5f;
    // 드롭 궤도 반지름: 들고 있는 조각의 중심이 이 원 위를 돈다. 카메라 크기의 기준
    private const float DropOrbitRadius = 6.5f;
    // 링 텍스처 크기와 선 두께(px)
    private const int RingTextureSize = 512;
    private const float RingThicknessPx = 3f;
    // 드롭 궤도 점선 원: 1024px을 지름 13 유닛에 펼치면 5px ≈ 0.063 유닛, 점선 72칸
    private const int OrbitTextureSize = 1024;
    private const float OrbitThicknessPx = 5f;
    private const int OrbitDashCount = 72;
    // 궤도 회전 속도(도/초): 1분에 한 바퀴쯤
    private const float OrbitSpinSpeed = 6f;
    // 블럭 사정거리 점선 원: 512px을 지름 6~8 유닛에 펼치므로 3px ≈ 0.035~0.05 유닛, 점선 48칸
    private const int DashCount = 48;
    // 궤도 바깥으로 가장 큰 조각(반지름 1.78)이 보일 만큼의 여백
    private const float CameraMargin = 1f;
    // 적: 네모 한 변(세모 밑변) 길이(유닛). 행성 표면에서 멈추는 거리 = 행성 반지름 + 한 변 절반
    private const float EnemySize = 0.6f;
    // 네모 적 체력·속도(초당 유닛). 세모 적은 체력 절반, 속도 두 배
    private const int EnemyHealth = 10;
    private const float EnemySpeed = 0.5f;
    // 한 마리마다 종류를 고르는 가중치: 네모 60%, 세모 40%
    private const float SquareEnemyWeight = 60f;
    private const float TriangleEnemyWeight = 40f;
    // 적 체력 바(월드 단위): 가로·세로 길이, 적 중심에서 바 중심까지 높이
    private const float HealthBarWidth = 0.7f;
    private const float HealthBarHeight = 0.08f;
    private const float HealthBarOffset = 0.48f;

    private static readonly Color BackgroundColor = new(0.11f, 0.12f, 0.16f);
    private static readonly Color PlanetColor = new(0.36f, 0.38f, 0.46f);
    // 연한 빨강. 걸침 경고 땐 MergeGame이 이 색과 빨강 사이로 깜박인다
    private static readonly Color OrbitColor = new(1f, 0.55f, 0.55f, 0.45f);
    private static readonly Color EnemyColor = new(0.92f, 0.33f, 0.33f);
    private static readonly Color RangeColor = new(1f, 1f, 1f, 0.12f);
    private static readonly Color HealthBarBackColor = new(0f, 0f, 0f, 0.6f);
    private static readonly Color HealthBarTrailColor = new(1f, 0.85f, 0.4f);
    private static readonly Color HealthBarFrontColor = new(0.4f, 0.9f, 0.45f);

    [MenuItem("MergeDrop/Build Scene")]
    public static void Build()
    {
        EnsureFolder(ArtDir);
        EnsureFolder(DataDir);
        EnsureFolder(PrefabDir);

        var circle = CreateSprite(CirclePath, 128, true);
        var square = CreateSprite(SquarePath, 4, false);
        var orbitRing = CreateRingSprite(OrbitRingPath, OrbitTextureSize, OrbitThicknessPx, OrbitDashCount);
        var dashedRing = CreateRingSprite(DashedRingPath, RingTextureSize, RingThicknessPx, DashCount);
        CreateTierTable();
        var material = CreatePhysicsMaterial();
        CreatePiecePrefab(circle, dashedRing, material);
        var triangle = CreateTriangleSprite(TrianglePath, 128);
        CreateEnemyPrefab(EnemyPrefabPath, "Enemy", square, false, EnemyHealth, EnemySpeed, square);
        CreateEnemyPrefab(TriangleEnemyPrefabPath, "EnemyTriangle", triangle, true,
            Mathf.Max(1, EnemyHealth / 2), EnemySpeed * 2f, square);
        AssetDatabase.SaveAssets();

        BuildScene(square, circle, orbitRing);
        Debug.Log("[MergeDrop] Scene built: " + ScenePath);
    }

    // ---------- Assets ----------

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        var parent = Path.GetDirectoryName(path)!.Replace('\\', '/');
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    /// <summary>흰색 원/사각형 PNG를 만들어 1 유닛 크기의 Sprite로 가져온다.</summary>
    private static Sprite CreateSprite(string path, int size, bool circle)
    {
        if (!File.Exists(path))
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var center = (size - 1) * 0.5f;
            var r = size * 0.5f;
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var a = 1f;
                if (circle)
                {
                    var d = Mathf.Sqrt((x - center) * (x - center) + (y - center) * (y - center));
                    a = Mathf.Clamp01(r - d); // 가장자리 1px 안티에일리어싱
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
        importer.filterMode = circle ? FilterMode.Bilinear : FilterMode.Point;
        importer.alphaIsTransparency = true;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    /// <summary>
    /// 위를 가리키는 흰색 정삼각형 PNG를 만들어 1 유닛 칸 Sprite로 가져온다 (밑변 1 유닛, 세로 가운데 정렬).
    /// </summary>
    private static Sprite CreateTriangleSprite(string path, int size)
    {
        if (!File.Exists(path))
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var height = size * Mathf.Sqrt(3f) * 0.5f;
            var bottom = (size - height) * 0.5f;
            var top = bottom + height;
            var half = size * 0.5f;
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                // 픽셀 중심 기준. 높이 비율만큼 좌우 폭이 줄어든다
                var py = y + 0.5f;
                var px = x + 0.5f;
                var a = 0f;
                if (py >= bottom && py <= top)
                {
                    var halfWidth = half * (top - py) / height;
                    a = Mathf.Clamp01(halfWidth - Mathf.Abs(px - half) + 0.5f); // 빗변 1px 안티에일리어싱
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
        importer.filterMode = FilterMode.Bilinear;
        importer.alphaIsTransparency = true;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    /// <summary>
    /// 안쪽이 빈 원(링) PNG를 만들어 지름 1 유닛 Sprite로 가져온다. 드롭 궤도 표시용.
    /// dashCount가 0보다 크면 원둘레를 그 수만큼 나눠 절반만 칠한 점선 원 (블럭 사정거리 표시용).
    /// </summary>
    private static Sprite CreateRingSprite(string path, int size, float thicknessPx, int dashCount = 0)
    {
        if (!File.Exists(path))
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var center = (size - 1) * 0.5f;
            // 선 중심이 텍스처 가장자리에서 선 두께 절반만큼 안쪽에 오도록
            var ringR = size * 0.5f - thicknessPx * 0.5f - 1f;
            var half = thicknessPx * 0.5f;
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var d = Mathf.Sqrt((x - center) * (x - center) + (y - center) * (y - center));
                var a = Mathf.Clamp01(half + 0.5f - Mathf.Abs(d - ringR)); // 양쪽 1px 안티에일리어싱
                if (dashCount > 0)
                {
                    // 각도를 칸으로 나눠 앞 절반만 남긴다 (칸 경계는 둘레 방향 1px 안티에일리어싱)
                    var angle = Mathf.Atan2(y - center, x - center) + Mathf.PI; // 0 ~ 2π
                    var cell = angle / (Mathf.PI * 2f) * dashCount;
                    var frac = cell - Mathf.Floor(cell); // 칸 안 위치 0 ~ 1
                    var cellPx = Mathf.PI * 2f * ringR / dashCount; // 칸 하나의 둘레 길이(px)
                    var edgePx = Mathf.Min(frac, 0.5f - frac) * cellPx;
                    a *= Mathf.Clamp01(edgePx + 0.5f);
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
        importer.filterMode = FilterMode.Bilinear;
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

    private static void CreatePiecePrefab(Sprite circle, Sprite dashedRing, PhysicsMaterial2D material)
    {
        var go = new GameObject("Piece");
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = circle;
        var rb = go.AddComponent<Rigidbody2D>();
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.gravityScale = 0f; // 아래 방향 기본 중력 끔: PlanetGravity가 행성 중심 쪽으로 당긴다
        rb.angularDamping = 0.16f; // 표면을 따라 굴러가되 끝없이 돌지 않게. 0.2의 1/1.25라 회전이 약 25% 더 오래 간다(#65)
        var col = go.AddComponent<CircleCollider2D>();
        col.radius = 0.5f;
        col.sharedMaterial = material;
        go.AddComponent<Piece>();

        // 사정거리 점선 원: 블럭의 자식. 크기는 BlockAttack이 단계에 맞춰 정한다
        var range = new GameObject("RangeIndicator");
        range.transform.SetParent(go.transform, false);
        var rangeSr = range.AddComponent<SpriteRenderer>();
        rangeSr.sprite = dashedRing;
        rangeSr.color = RangeColor;
        rangeSr.sortingOrder = -9; // 궤도(-10) 위, 행성(-5)·블럭 뒤
        var attack = go.AddComponent<BlockAttack>();
        SetRefs(attack, ("rangeIndicator", rangeSr));

        PrefabUtility.SaveAsPrefabAsset(go, PiecePrefabPath);
        Object.DestroyImmediate(go);
    }

    /// <summary>
    /// 적 프리팹(네모·세모). 키네마틱 + 트리거 콜라이더라 블럭을 밀거나 막히지 않고 통과한다.
    /// 모양 스프라이트는 1 유닛 칸 크기, 체력 바는 Square 스프라이트로 그린다.
    /// </summary>
    private static void CreateEnemyPrefab(string path, string name, Sprite shape, bool triangle,
        int health, float speed, Sprite square)
    {
        var go = new GameObject(name);
        go.transform.localScale = new Vector3(EnemySize, EnemySize, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = shape;
        sr.color = EnemyColor;
        sr.sortingOrder = 5;
        var rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        if (triangle)
        {
            // 위를 가리키는 정삼각형 (스프라이트와 같은 모양)
            var h = Mathf.Sqrt(3f) * 0.5f;
            var poly = go.AddComponent<PolygonCollider2D>();
            poly.points = new[] { new Vector2(0f, h * 0.5f), new Vector2(-0.5f, -h * 0.5f), new Vector2(0.5f, -h * 0.5f) };
            poly.isTrigger = true;
        }
        else
        {
            var col = go.AddComponent<BoxCollider2D>();
            col.size = Vector2.one;
            col.isTrigger = true;
        }
        var enemy = go.AddComponent<Enemy>();
        var enemySo = new SerializedObject(enemy);
        enemySo.FindProperty("maxHealth").intValue = health;
        enemySo.FindProperty("speed").floatValue = speed;
        enemySo.ApplyModifiedPropertiesWithoutUndo();

        // 체력 바: 적의 자식. 적 크기(EnemySize)로 스케일돼 있으니 월드 길이를 나눠서 넣는다
        var bar = new GameObject("HealthBar");
        bar.transform.SetParent(go.transform, false);
        bar.transform.localPosition = new Vector3(0f, HealthBarOffset / EnemySize, 0f);
        var barSize = new Vector3(HealthBarWidth / EnemySize, HealthBarHeight / EnemySize, 1f);
        CreateBarLayer(bar.transform, "Back", square, HealthBarBackColor, 6, barSize);
        var trail = CreateBarLayer(bar.transform, "Trail", square, HealthBarTrailColor, 7, barSize);
        var front = CreateBarLayer(bar.transform, "Front", square, HealthBarFrontColor, 8, barSize);
        var healthBar = go.AddComponent<EnemyHealthBar>();
        SetRefs(healthBar, ("front", front), ("trail", trail));

        PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
    }

    /// <summary>체력 바 한 겹. 가로 크기·위치는 EnemyHealthBar가 체력 비율에 맞춰 바꾼다.</summary>
    private static SpriteRenderer CreateBarLayer(Transform parent, string name, Sprite square, Color color, int order, Vector3 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localScale = size;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = square;
        sr.color = color;
        sr.sortingOrder = order;
        return sr;
    }

    // ---------- Scene ----------

    private static void BuildScene(Sprite square, Sprite circle, Sprite ring)
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        // 씬을 연 뒤에 에셋을 불러와야 씬 참조가 끊기지 않는다
        var table = AssetDatabase.LoadAssetAtPath<PieceTierTable>(TierTablePath);
        var piecePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PiecePrefabPath).GetComponent<Piece>();
        var enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath).GetComponent<Enemy>();
        var triangleEnemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TriangleEnemyPrefabPath).GetComponent<Enemy>();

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
        cam.orthographicSize = DropOrbitRadius + CameraMargin;
        cam.transform.position = new Vector3(0f, 0f, -10f);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = BackgroundColor;
        // 게임종료 연출(원인 쪽 줌 + 2초 슬로모션). 카메라는 씬에 남아 있으므로 이미 있으면 그대로 쓴다
        if (!cam.TryGetComponent(out GameOverEffect gameOverEffect))
            gameOverEffect = cam.gameObject.AddComponent<GameOverEffect>();

        var root = new GameObject("MergeDrop");

        // 행성: 화면 중앙의 원형 지형 (블럭이 쌓이는 바닥)
        var gravity = CreatePlanet(root.transform, circle);

        // 드롭 궤도: 행성 바깥을 두르는 연한 빨강 점선 원(천천히 회전). 다음 조각이 이 위를
        // 마우스 방향으로 돌고, 떨어진 블럭이 2초 이상 걸치면 게임오버 (MergeGame이 판정·경고 깜박임)
        var orbit = new GameObject("DropOrbit");
        orbit.transform.SetParent(root.transform);
        orbit.transform.position = Vector3.zero;
        orbit.transform.localScale = new Vector3(DropOrbitRadius * 2f, DropOrbitRadius * 2f, 1f);
        var orbitSr = orbit.AddComponent<SpriteRenderer>();
        orbitSr.sprite = ring;
        orbitSr.color = OrbitColor;
        orbitSr.sortingOrder = -10;
        var orbitSpin = orbit.AddComponent<OrbitSpin>();

        // 드롭 위치 가이드선: 들고 있는 조각에서 행성 표면까지 (위치·회전은 DropController가 맞춘다)
        var guide = new GameObject("DropGuide");
        guide.transform.SetParent(root.transform);
        var guideLength = DropOrbitRadius - PlanetRadius;
        guide.transform.position = new Vector3(0f, PlanetRadius + guideLength * 0.5f, 0f);
        guide.transform.localScale = new Vector3(0.03f, guideLength, 1f);
        var guideSr = guide.AddComponent<SpriteRenderer>();
        guideSr.sprite = square;
        guideSr.color = new Color(1f, 1f, 1f, 0.15f);
        guideSr.sortingOrder = -10;

        var pieces = new GameObject("Pieces");
        pieces.transform.SetParent(root.transform);

        var enemies = new GameObject("Enemies");
        enemies.transform.SetParent(root.transform);

        var previewAnchor = new GameObject("NextPreview");
        previewAnchor.transform.SetParent(root.transform);
        previewAnchor.transform.position = new Vector3(DropOrbitRadius + 2.5f, DropOrbitRadius - 1f, 0f);

        var hud = BuildHud();

        // 게임 오브젝트
        var gameGo = new GameObject("Game");
        gameGo.transform.SetParent(root.transform);
        var game = gameGo.AddComponent<MergeGame>();
        var drop = gameGo.AddComponent<DropController>();
        var spawner = gameGo.AddComponent<EnemySpawner>();

        SetRefs(game,
            ("tierTable", table),
            ("piecePrefab", piecePrefab),
            ("pieceRoot", pieces.transform),
            ("dropOrbit", orbitSr),
            ("dropController", drop),
            ("hud", hud),
            ("gravity", gravity),
            ("gameOverEffect", gameOverEffect),
            ("planetCracks", gravity.GetComponent<PlanetCracks>()));

        var so = new SerializedObject(drop);
        so.FindProperty("game").objectReferenceValue = game;
        so.FindProperty("worldCamera").objectReferenceValue = cam;
        so.FindProperty("orbitRadius").floatValue = DropOrbitRadius;
        so.FindProperty("guideInnerRadius").floatValue = PlanetRadius;
        so.FindProperty("nextPreviewAnchor").objectReferenceValue = previewAnchor.transform;
        so.FindProperty("dropGuide").objectReferenceValue = guideSr;
        so.ApplyModifiedPropertiesWithoutUndo();

        var spinSo = new SerializedObject(orbitSpin);
        spinSo.FindProperty("degreesPerSecond").floatValue = OrbitSpinSpeed;
        spinSo.ApplyModifiedPropertiesWithoutUndo();

        // 적 스폰: 화면 바깥 사방에서 1초에 1마리, 종류는 네모 60% / 세모 40%. 행성에 닿으면 파괴·체력 -1
        SetRefs(spawner,
            ("game", game),
            ("enemyRoot", enemies.transform),
            ("worldCamera", cam));
        var spawnerSo = new SerializedObject(spawner);
        var types = spawnerSo.FindProperty("enemyTypes");
        types.arraySize = 2;
        types.GetArrayElementAtIndex(0).FindPropertyRelative("prefab").objectReferenceValue = enemyPrefab;
        types.GetArrayElementAtIndex(0).FindPropertyRelative("weight").floatValue = SquareEnemyWeight;
        types.GetArrayElementAtIndex(1).FindPropertyRelative("prefab").objectReferenceValue = triangleEnemyPrefab;
        types.GetArrayElementAtIndex(1).FindPropertyRelative("weight").floatValue = TriangleEnemyWeight;
        spawnerSo.FindProperty("planetStopDistance").floatValue = PlanetRadius + EnemySize * 0.5f;
        spawnerSo.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static PlanetGravity CreatePlanet(Transform parent, Sprite circle)
    {
        var go = new GameObject("Planet");
        go.transform.SetParent(parent);
        go.transform.position = Vector3.zero;
        // Circle 스프라이트는 지름 1 유닛
        go.transform.localScale = new Vector3(PlanetRadius * 2f, PlanetRadius * 2f, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = circle;
        sr.color = PlanetColor;
        sr.sortingOrder = -5;
        go.AddComponent<CircleCollider2D>().radius = 0.5f;
        // 행성 체력이 줄면 금이 간다 (MergeGame이 체력 바뀔 때·재시작 때 부름)
        go.AddComponent<PlanetCracks>();
        return go.AddComponent<PlanetGravity>();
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

        var planetHealth = CreateText("PlanetHealth", canvasGo.transform, font, 44, TextAnchor.UpperLeft);
        var planetHealthRt = planetHealth.rectTransform;
        planetHealthRt.anchorMin = planetHealthRt.anchorMax = planetHealthRt.pivot = new Vector2(0f, 1f);
        planetHealthRt.anchoredPosition = new Vector2(48f, -120f); // 점수 아래
        planetHealthRt.sizeDelta = new Vector2(600f, 60f);

        var next = CreateText("NextLabel", canvasGo.transform, font, 36, TextAnchor.MiddleCenter);
        var nextRt = next.rectTransform;
        nextRt.anchorMin = nextRt.anchorMax = new Vector2(0.5f, 0.5f);
        nextRt.anchoredPosition = new Vector2(648f, 481f); // NextPreview 위 (카메라 크기 7.5 기준)
        nextRt.sizeDelta = new Vector2(200f, 50f);
        next.text = "NEXT";

        // 게임종료 결과 화면: 줌과 함께 2초 동안 어두워지고, 시간이 멈추면 점수·최고 점수(노란색)가 차례로 위에서 내려온다 (GameHud가 실제 시간으로 움직임)
        var panel = new GameObject("ResultPanel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(canvasGo.transform, false);
        var panelRt = (RectTransform)panel.transform;
        panelRt.anchorMin = Vector2.zero;
        panelRt.anchorMax = Vector2.one;
        panelRt.offsetMin = panelRt.offsetMax = Vector2.zero;
        var panelImage = panel.GetComponent<Image>();
        panelImage.color = new Color(0f, 0f, 0f, 0f);

        var resultScore = CreateCenterText("ResultScore", panel.transform, font, 110, new Vector2(0f, 140f)); // 중앙보다 조금 위
        var resultBest = CreateCenterText("ResultBest", panel.transform, font, 64, new Vector2(0f, 10f));     // 지금 점수 아래
        resultBest.color = new Color(1f, 0.85f, 0.2f); // 최고 점수는 노란색
        var restartHint = CreateCenterText("RestartHint", panel.transform, font, 40, new Vector2(0f, -300f));
        restartHint.text = "Press R to restart";
        panel.SetActive(false);

        SetRefs(hud,
            ("scoreText", score),
            ("planetHealthText", planetHealth),
            ("resultPanel", panelImage),
            ("resultScoreText", resultScore),
            ("resultBestText", resultBest),
            ("restartHintText", restartHint));
        return hud;
    }

    private static Text CreateCenterText(string name, Transform parent, Font font, int size, Vector2 position)
    {
        var text = CreateText(name, parent, font, size, TextAnchor.MiddleCenter);
        var rt = text.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = position;
        rt.sizeDelta = new Vector2(1200f, size * 1.5f);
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
