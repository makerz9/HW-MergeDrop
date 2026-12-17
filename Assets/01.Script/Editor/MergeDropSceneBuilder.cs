using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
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
    private const string SoundDir = "Assets/05.Sound";

    // 효과음 (#113): 종류, 파일 이름, 볼륨, 같은 소리 최소 간격(초).
    // 발사·명중은 블럭 여러 개가 한꺼번에 내므로 볼륨을 낮추고 간격을 둔다
    private static readonly (SoundManager.Kind kind, string file, float volume, float minInterval)[] Sounds =
    {
        (SoundManager.Kind.Drop, "falling-planetspawn.wav", 0.5f, 0f),
        (SoundManager.Kind.Merge, "mergepop.wav", 0.5f, 0.03f),
        (SoundManager.Kind.Fire, "attackfirebullet.wav", 0.25f, 0.06f),
        (SoundManager.Kind.Hit, "attackhit.flac", 0.3f, 0.06f),
        (SoundManager.Kind.EnemyDie, "enemydie.wav", 0.4f, 0.05f),
        (SoundManager.Kind.PlanetHit, "hitplanet.ogg", 0.5f, 0.05f),
    };

    // 배경음악: 씬 시작부터 반복 재생, 효과음보다 작게
    private const string BgmFile = "Waterflame x F-777 - Moonbeam.mp3";
    private const float BgmVolume = 0.6f;

    private const string CirclePath = ArtDir + "/Circle.png";
    private const string SquarePath = ArtDir + "/Square.png";
    private const string OrbitRingPath = ArtDir + "/OrbitDashedRing.png";
    private const string DashedRingPath = ArtDir + "/DashedRing.png";
    // 네온 스타일 스프라이트: 같은 색 외곽선(지름·한 변의 8%) + 속 알파 18% (docs/art-style.md)
    private const string NeonCirclePath = ArtDir + "/NeonCircle.png";
    private const string NeonCircleRing1Path = ArtDir + "/NeonCircleRing1.png";
    private const string NeonCircleRing2Path = ArtDir + "/NeonCircleRing2.png";
    private const string NeonSquarePath = ArtDir + "/NeonSquare.png";
    // 꽉 찬 세모: 이전 세모 적 스프라이트. 이제 세모 적의 피격 조각 모양으로만 쓴다
    private const string SolidTrianglePath = ArtDir + "/Triangle.png";
    private const string NeonTrianglePath = ArtDir + "/NeonTriangle.png";
    private const string MeteorSheetPath = ArtDir + "/meteor.png";
    private const string SquareMeteorName = "meteor_0";
    private const string TriangleMeteorName = "meteor_2";
    private const string PlanetOutlinePath = ArtDir + "/PlanetOutline.png";
    // 블럭 얼굴: face.png가 face_0~face_9로 잘려 있고, 기본 얼굴은 face_6
    private const string FaceSheetPath = ArtDir + "/face.png";
    private const string DefaultFaceName = "face_6";
    // 공격 중 얼굴 프레임 순서 (#111)
    private static readonly string[] AttackFaceNames = { "face_5", "face_1", "face_2", "face_3", "face_4" };
    private const string TierTablePath = DataDir + "/PieceTierTable.asset";
    private const string VolumeProfilePath = DataDir + "/NeonVolumeProfile.asset";
    private const string PhysicsMaterialPath = DataDir + "/Piece.physicsMaterial2D";
    private const string PiecePrefabPath = PrefabDir + "/Piece.prefab";
    private const string EnemyPrefabPath = PrefabDir + "/Enemy.prefab";
    private const string TriangleEnemyPrefabPath = PrefabDir + "/EnemyTriangle.prefab";

    // 행성 레이아웃 (월드 단위, 첫 행성 중심 = 원점)
    private const float PlanetRadius = 3.5f;
    // 드롭 궤도 반지름: 들고 있는 조각의 중심이 이 원 위를 돈다. 카메라 크기의 기준
    private const float DropOrbitRadius = 6.5f;
    // 행성 자리 (최대 3개). 0번이 첫 행성(화면 중앙), 1번 오른쪽, 2번 왼쪽.
    // 중심 사이 15 > 궤도 지름 13이라 궤도끼리 2 유닛 떨어진다. 지금은 첫 자리에만 행성을 만든다
    private static readonly Vector2[] PlanetSlots = { new(0f, 0f), new(15f, 0f), new(-15f, 0f) };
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
    private const float EnemySize = 1.2f;  // #135: 0.6의 2배
    // 네모 적 체력·속도(초당 유닛). 세모 적은 속도 두 배
    private const int EnemyHealth = 16;        // #166: 10의 2배(20)에서 80%로
    private const int TriangleEnemyHealth = 5; // 세모는 그대로 (예전 네모 체력의 절반)
    private const float EnemySpeed = 0.75f; // #126: 0.5의 1.5배
    // 메테오 그림 지름 = 적 크기 × 이 값. 불꽃까지 포함한 그림이라 돌 부분이 예전 도형 크기쯤 되게 키운다
    private const float MeteorVisualScale = 1.5f;
    private const float MeteorSpinSpeed = 180f;     // 초당 회전 각도
    private const float MeteorTrailTime = 0.35f;
    private const float MeteorTrailWidth = 0.9f;    // 트레일 시작 굵기(월드). #135: 메테오 2배라 0.45의 2배
    private const float MeteorTrailAlpha = 0.8f;
    // 한 마리마다 종류를 고르는 가중치: 네모 60%, 세모 40%
    private const float SquareEnemyWeight = 60f;
    private const float TriangleEnemyWeight = 40f;
    // 적 체력 바(월드 단위): 가로·세로 길이, 적 중심에서 바 중심까지 높이
    private const float HealthBarWidth = 0.7f;
    private const float HealthBarHeight = 0.08f;
    private const float HealthBarOffset = 0.96f; // #135: 메테오 2배라 0.48의 2배

    // 네온 스프라이트 텍스처 크기(px)와 외곽선·속 규칙
    private const int NeonTextureSize = 256;
    private const float NeonOutlineRatio = 0.08f;  // 외곽선 두께 = 지름(한 변)의 8%
    private const float NeonFillAlpha = 0.18f;     // 속 = 같은 색 알파 18%
    private const float NeonInnerRingRatio = 0.03f; // 9단계부터 안쪽 링 두께 = 지름의 3%
    // 행성 외곽선: 블럭 1단계(지름 0.6) 외곽선 두께 0.048 유닛 정도로 얇게 고정
    private const int PlanetOutlineTextureSize = 1024;
    private const float PlanetOutlineWorld = 0.048f;

    // 배경 별: 흰 점(#FFFFFF 알파 30~60%). 씨앗을 고정해 Build Scene마다 같은 배치
    private const int StarCount = 110;
    private const int StarSeed = 20261216;
    private static readonly Vector2 StarArea = new(20f, 9f); // 중심에서 가로·세로 반 폭(넓은 화면까지 덮음)
    private static readonly Vector2 StarSizeRange = new(0.03f, 0.08f);
    private static readonly Vector2 StarAlphaRange = new(0.3f, 0.6f);
    // Bloom: 팔레트 원색(한 채널이 1)인 외곽선·투사체·이펙트만 기준을 넘게 하고,
    // 속(알파 18%)·별(최대 60%)·배경은 넘지 않게 한다. UI(오버레이 캔버스)는 후처리 뒤에 그려져 번지지 않는다.
    // 값은 에디터에서 직접 맞춰 본 결과(기준 0.7·세기 4·퍼짐 0.66)
    private const float BloomThreshold = 0.7f;
    private const float BloomIntensity = 4f;
    private const float BloomScatter = 0.66f;

    // 팔레트 (docs/art-style.md 표에 있는 색만 쓴다)
    private static readonly Color BackgroundColor = Hex("#070A16");
    private static readonly Color PlanetColor = Hex("#141B33");
    private static readonly Color PlanetOutlineColor = Hex("#7FA8FF");
    // 드롭 궤도 #FF5C8A 50%. 걸침 경고 땐 MergeGame이 이 색과 #FF3B3B 사이로 깜박인다
    private static readonly Color OrbitColor = Hex("#FF5C8A", 0.5f);
    private static readonly Color DangerColor = Hex("#FF3B3B");
    // #126: 메테오 트레일·피격 조각 색 (네모 주황, 세모 빨강)
    private static readonly Color SquareEnemyColor = Hex("#FF8A1E");
    private static readonly Color TriangleEnemyColor = Hex("#FF2E2E");
    private static readonly Color RangeColor = Hex("#E8F1FF", 0.2f);
    private static readonly Color GuideColor = Hex("#E8F1FF", 0.15f);
    private static readonly Color UiTextColor = Hex("#E8F1FF");
    private static readonly Color AccentColor = Hex("#FFE14D");
    private static readonly Color HealthBarBackColor = Hex("#000000", 0.6f);
    private static readonly Color HealthBarTrailColor = Hex("#FFE14D");
    private static readonly Color HealthBarFrontColor = Hex("#4DFF88");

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
        var planetOutline = CreateRingSprite(PlanetOutlinePath, PlanetOutlineTextureSize,
            PlanetOutlineTextureSize * PlanetOutlineWorld / (PlanetRadius * 2f));
        var neonCircles = new[]
        {
            CreateNeonSprite(NeonCirclePath, NeonShape.Circle, 0),
            CreateNeonSprite(NeonCircleRing1Path, NeonShape.Circle, 1),
            CreateNeonSprite(NeonCircleRing2Path, NeonShape.Circle, 2),
        };
        CreateTierTable();
        var material = CreatePhysicsMaterial();
        CreatePiecePrefab(neonCircles, circle, dashedRing, LoadDefaultFace(), LoadAttackFaces(), material);
        CreateEnemyPrefabs(square);
        AssetDatabase.SaveAssets();

        BuildScene(square, circle, planetOutline, orbitRing);
        Debug.Log("[MergeDrop] Scene built: " + ScenePath);
    }

    /// <summary>
    /// 씬은 건드리지 않고 적(메테오) 프리팹 두 개만 다시 만든다.
    /// 씬에 직접 넣은 값을 지키면서 메테오 크기·트레일·체력 바 같은 프리팹 값만 바꿀 때 쓴다.
    /// </summary>
    [MenuItem("MergeDrop/Build Enemy Prefabs")]
    public static void BuildEnemyPrefabsOnly()
    {
        EnsureFolder(ArtDir);
        EnsureFolder(PrefabDir);
        CreateEnemyPrefabs(CreateSprite(SquarePath, 4, false));
        AssetDatabase.SaveAssets();
        Debug.Log("[MergeDrop] Enemy prefabs built");
    }

    /// <summary>네모·세모 메테오 프리팹을 만든다.</summary>
    private static void CreateEnemyPrefabs(Sprite square)
    {
        var neonSquare = CreateNeonSprite(NeonSquarePath, NeonShape.Square, 0);
        var neonTriangle = CreateNeonSprite(NeonTrianglePath, NeonShape.Triangle, 0);
        // 투사체·조각은 작아서 속 빈 네온 모양 대신 꽉 찬 같은 도형을 쓴다 (Bloom으로 빛남)
        var solidTriangle = AssetDatabase.LoadAssetAtPath<Sprite>(SolidTrianglePath);
        CreateEnemyPrefab(EnemyPrefabPath, "Enemy", LoadMeteor(SquareMeteorName, neonSquare), square, SquareEnemyColor,
            EnemyHealth, EnemySpeed, square);
        CreateEnemyPrefab(TriangleEnemyPrefabPath, "EnemyTriangle", LoadMeteor(TriangleMeteorName, neonTriangle), solidTriangle,
            TriangleEnemyColor, TriangleEnemyHealth, EnemySpeed * 2f, square);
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

    private enum NeonShape { Circle, Square, Triangle }

    /// <summary>
    /// 네온 스타일 흰색 PNG를 만들어 1 유닛 칸 Sprite로 가져온다. 색은 SpriteRenderer.color로 곱해진다.
    /// 가장자리 외곽선(지름·한 변의 8%)은 알파 1, 속은 알파 18%. 원은 innerRings만큼 안쪽에 얇은 링을 더 그린다.
    /// 세모는 기존 Triangle과 같은 위를 가리키는 정삼각형(밑변 1 유닛, 세로 가운데 정렬).
    /// </summary>
    private static Sprite CreateNeonSprite(string path, NeonShape shape, int innerRings)
    {
        var size = NeonTextureSize;
        if (!File.Exists(path))
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var half = size * 0.5f;
            var outline = size * NeonOutlineRatio;
            var ringHalf = size * NeonInnerRingRatio * 0.5f;
            // 안쪽 링 중심 반지름(px): 외곽선 안쪽 속에 고르게
            var ringRadii = innerRings == 2 ? new[] { half * 0.68f, half * 0.42f }
                : innerRings == 1 ? new[] { half * 0.6f } : new float[0];
            var triHeight = size * Mathf.Sqrt(3f) * 0.5f;
            var triBottom = (size - triHeight) * 0.5f;
            var triTop = triBottom + triHeight;
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var px = x + 0.5f;
                var py = y + 0.5f;
                // 안쪽 양수인 가장자리까지 거리(px)
                float inside;
                var dist = Mathf.Sqrt((px - half) * (px - half) + (py - half) * (py - half));
                switch (shape)
                {
                    case NeonShape.Circle:
                        inside = half - dist;
                        break;
                    case NeonShape.Square:
                        inside = Mathf.Min(half - Mathf.Abs(px - half), half - Mathf.Abs(py - half));
                        break;
                    default:
                        // 밑변, 두 빗변(바깥 법선 방향 거리)
                        var bottom = py - triBottom;
                        var cos30 = Mathf.Sqrt(3f) * 0.5f;
                        var slope = ((triTop - py) * 0.5f - Mathf.Abs(px - half) * cos30); // 빗변까지 수직 거리
                        inside = Mathf.Min(bottom, slope);
                        break;
                }
                var coverage = Mathf.Clamp01(inside + 0.5f);                 // 바깥 가장자리 1px 안티에일리어싱
                var edge = Mathf.Clamp01(outline - inside + 0.5f);           // 외곽선 안쪽 경계 1px 안티에일리어싱
                var a = Mathf.Lerp(NeonFillAlpha, 1f, edge);
                foreach (var r in ringRadii)
                    a = Mathf.Max(a, Mathf.Clamp01(ringHalf + 0.5f - Mathf.Abs(dist - r)));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * coverage));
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
        if (table == null)
        {
            table = ScriptableObject.CreateInstance<PieceTierTable>();
            Unsupported.SmartReset(table); // Reset()이 기본 단계 값을 채운다
            table.name = "PieceTierTable";
            AssetDatabase.CreateAsset(table, TierTablePath);
        }

        // 색·안쪽 링 수는 아트 가이드 팔레트로 맞춘다 (크기 등 조정한 값은 유지)
        var so = new SerializedObject(table);
        var tiers = so.FindProperty("tiers");
        for (var i = 0; i < tiers.arraySize && i < PieceTierTable.DefaultColors.Length; i++)
        {
            var tier = tiers.GetArrayElementAtIndex(i);
            tier.FindPropertyRelative("color").colorValue = PieceTierTable.Hex(PieceTierTable.DefaultColors[i]);
            tier.FindPropertyRelative("innerRings").intValue = PieceTierTable.DefaultInnerRings(i);
        }

        // 단계 그림(행성 이미지): 이름 끝 번호 순서대로 1단계부터 하나씩. 그림이 없는 단계(11단계)는 네온 링 그대로
        var tierSprites = LoadTierSprites();
        for (var i = 0; i < tiers.arraySize; i++)
            tiers.GetArrayElementAtIndex(i).FindPropertyRelative("sprite").objectReferenceValue =
                i < tierSprites.Length ? tierSprites[i] : null;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(table);
    }

    /// <summary>
    /// 단계 그림 텍스처의 잘린 스프라이트를 이름 끝 번호 순으로 읽는다 (번호가 건너뛰어도 순서만 본다).
    /// 그림 크기를 블럭 크기에 맞춰 늘려 그리므로(SpriteRenderer Sliced) 메시를 Full Rect로 가져온다.
    /// 텍스처가 없으면 빈 배열.
    /// </summary>
    private static Sprite[] LoadTierSprites()
    {
        var path = PieceTierTable.TierSpriteSheetPath;
        if (AssetImporter.GetAtPath(path) is not TextureImporter importer) return new Sprite[0];
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        if (settings.spriteMeshType != SpriteMeshType.FullRect)
        {
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
            .OrderBy(s => TrailingNumber(s.name)).ThenBy(s => s.name).ToArray();
    }

    private static int TrailingNumber(string name)
    {
        var m = Regex.Match(name, @"(\d+)$");
        return m.Success ? int.Parse(m.Groups[1].Value) : int.MaxValue;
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

    /// <summary>얼굴 텍스처에서 기본 얼굴(face_6) 스프라이트를 찾는다. 텍스처나 그 이름이 없으면 null(얼굴 없음).</summary>
    private static Sprite LoadDefaultFace()
    {
        var face = AssetDatabase.LoadAllAssetsAtPath(FaceSheetPath).OfType<Sprite>()
            .FirstOrDefault(s => s.name == DefaultFaceName);
        if (face == null) Debug.LogWarning($"[MergeDrop] {FaceSheetPath}에 {DefaultFaceName} 스프라이트가 없어 블럭 얼굴을 넣지 않습니다.");
        return face;
    }

    /// <summary>얼굴 텍스처에서 공격 프레임(face_5,1,2,3,4)을 순서대로 찾는다. 하나라도 없으면 빈 배열(공격 표정 없음).</summary>
    private static Sprite[] LoadAttackFaces()
    {
        var sprites = AssetDatabase.LoadAllAssetsAtPath(FaceSheetPath).OfType<Sprite>().ToArray();
        var frames = new Sprite[AttackFaceNames.Length];
        for (var i = 0; i < AttackFaceNames.Length; i++)
        {
            frames[i] = sprites.FirstOrDefault(s => s.name == AttackFaceNames[i]);
            if (frames[i] == null)
            {
                Debug.LogWarning($"[MergeDrop] {FaceSheetPath}에 {AttackFaceNames[i]} 스프라이트가 없어 공격 표정을 넣지 않습니다.");
                return new Sprite[0];
            }
        }
        return frames;
    }

    private static void CreatePiecePrefab(Sprite[] neonCircles, Sprite effectSprite, Sprite dashedRing, Sprite faceSprite,
        Sprite[] attackFaces, PhysicsMaterial2D material)
    {
        var go = new GameObject("Piece");
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = neonCircles[0];
        var rb = go.AddComponent<Rigidbody2D>();
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.gravityScale = 0f; // 아래 방향 기본 중력 끔: PlanetGravity가 행성 중심 쪽으로 당긴다
        rb.angularDamping = 0.16f; // 표면을 따라 굴러가되 끝없이 돌지 않게. 0.2의 1/1.25라 회전이 약 25% 더 오래 간다(#65)
        var col = go.AddComponent<CircleCollider2D>();
        col.radius = 0.5f;
        col.sharedMaterial = material;
        var piece = go.AddComponent<Piece>();
        // 단계의 안쪽 링 수(0~2)에 맞는 스프라이트를 Piece.Setup이 고른다
        var pieceSo = new SerializedObject(piece);
        var ringSprites = pieceSo.FindProperty("ringSprites");
        ringSprites.arraySize = neonCircles.Length;
        for (var i = 0; i < neonCircles.Length; i++)
            ringSprites.GetArrayElementAtIndex(i).objectReferenceValue = neonCircles[i];
        pieceSo.FindProperty("effectSprite").objectReferenceValue = effectSprite;
        pieceSo.ApplyModifiedPropertiesWithoutUndo();

        // 사정거리 점선 원: 블럭의 자식. 크기는 BlockAttack이 단계에 맞춰 정한다
        var range = new GameObject("RangeIndicator");
        range.transform.SetParent(go.transform, false);
        var rangeSr = range.AddComponent<SpriteRenderer>();
        rangeSr.sprite = dashedRing;
        rangeSr.color = RangeColor;
        rangeSr.sortingOrder = -9; // 궤도(-10) 위, 행성(-5)·블럭 뒤
        var attack = go.AddComponent<BlockAttack>();
        SetRefs(attack, ("rangeIndicator", rangeSr));

        // 얼굴: 블럭의 자식. 크기·위치(적 바라보기)·그리는 순서는 BlockFace가 정한다
        if (faceSprite != null)
        {
            var faceGo = new GameObject("Face");
            faceGo.transform.SetParent(go.transform, false);
            var faceSr = faceGo.AddComponent<SpriteRenderer>();
            faceSr.sprite = faceSprite;
            var blockFace = faceGo.AddComponent<BlockFace>();
            // 공격 중 얼굴 프레임
            var faceSo = new SerializedObject(blockFace);
            var frames = faceSo.FindProperty("attackFrames");
            frames.arraySize = attackFaces.Length;
            for (var i = 0; i < attackFaces.Length; i++)
                frames.GetArrayElementAtIndex(i).objectReferenceValue = attackFaces[i];
            faceSo.ApplyModifiedPropertiesWithoutUndo();
        }

        PrefabUtility.SaveAsPrefabAsset(go, PiecePrefabPath);
        Object.DestroyImmediate(go);
    }

    /// <summary>메테오 시트(meteor.png)에서 이름으로 스프라이트를 찾는다. 없으면 경고하고 예전 네온 도형을 쓴다.</summary>
    private static Sprite LoadMeteor(string spriteName, Sprite fallback)
    {
        var sprite = AssetDatabase.LoadAllAssetsAtPath(MeteorSheetPath).OfType<Sprite>()
            .FirstOrDefault(s => s.name == spriteName);
        if (sprite != null) return sprite;
        Debug.LogWarning($"[MergeDrop] {MeteorSheetPath}에 {spriteName} 스프라이트가 없어 예전 도형을 씁니다.");
        return fallback;
    }

    /// <summary>
    /// 적 프리팹(네모·세모 메테오). 키네마틱 + 트리거 콜라이더라 블럭을 밀거나 막히지 않고 통과한다.
    /// 루트는 적 크기(EnemySize)로 스케일되고, 메테오 그림은 회전하는 Visual 자식에 둔다(색은 입히지 않음).
    /// 그림이 돌아가므로 콜라이더는 원형. 트레일은 루트에 붙어 종류별 색(color)으로 꼬리가 투명해진다.
    /// 체력 바는 Square 스프라이트로 그린다.
    /// </summary>
    private static void CreateEnemyPrefab(string path, string name, Sprite shape, Sprite effectShape, Color color,
        int health, float speed, Sprite square)
    {
        var go = new GameObject(name);
        go.transform.localScale = new Vector3(EnemySize, EnemySize, 1f);
        var rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        var col = go.AddComponent<CircleCollider2D>();
        col.radius = 0.5f;
        col.isTrigger = true;

        // 메테오 그림: 스프라이트 크기와 상관없이 지름이 MeteorVisualScale(로컬 유닛)이 되게 맞춘다
        var visualGo = new GameObject("Visual");
        visualGo.transform.SetParent(go.transform, false);
        var sr = visualGo.AddComponent<SpriteRenderer>();
        sr.sprite = shape;
        sr.color = Color.white;
        sr.sortingOrder = 5;
        if (shape != null)
        {
            var size = Mathf.Max(shape.bounds.size.x, shape.bounds.size.y);
            if (size > 0f) visualGo.transform.localScale = Vector3.one * (MeteorVisualScale / size);
        }

        // 트레일: 메테오 뒤(정렬 4), 종류별 색에서 꼬리로 갈수록 가늘고 투명하게
        var tr = go.AddComponent<TrailRenderer>();
        tr.time = MeteorTrailTime;
        tr.minVertexDistance = 0.05f;
        tr.widthMultiplier = MeteorTrailWidth;
        tr.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        tr.numCapVertices = 4;
        var head = color;
        head.a = MeteorTrailAlpha;
        var tail = color;
        tail.a = 0f;
        tr.startColor = head;
        tr.endColor = tail;
        tr.sortingOrder = 4;
        tr.sharedMaterial = sr.sharedMaterial;
        tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        tr.receiveShadows = false;

        var enemy = go.AddComponent<Enemy>();
        var enemySo = new SerializedObject(enemy);
        enemySo.FindProperty("maxHealth").intValue = health;
        enemySo.FindProperty("speed").floatValue = speed;
        enemySo.FindProperty("effectSprite").objectReferenceValue = effectShape;
        enemySo.FindProperty("effectColor").colorValue = color;
        enemySo.FindProperty("visual").objectReferenceValue = sr;
        enemySo.FindProperty("spinSpeed").floatValue = MeteorSpinSpeed;
        enemySo.FindProperty("trail").objectReferenceValue = tr;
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

    private static void BuildScene(Sprite square, Sprite circle, Sprite planetOutline, Sprite ring)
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
        // Bloom(Global Volume)이 보이도록 카메라 후처리를 켠다
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        // 게임종료 연출(원인 쪽 줌 + 2초 슬로모션). 카메라는 씬에 남아 있으므로 이미 있으면 그대로 쓴다
        if (!cam.TryGetComponent(out GameOverEffect gameOverEffect))
            gameOverEffect = cam.gameObject.AddComponent<GameOverEffect>();

        var root = new GameObject("MergeDrop");

        CreateStars(root.transform, circle);
        CreateBloomVolume(root.transform);

        // 행성: 첫 자리(화면 중앙)의 원형 지형 (블럭이 쌓이는 바닥)
        var firstSlot = (Vector3)PlanetSlots[0];

        // 드롭 궤도: 행성 바깥을 두르는 연한 빨강 점선 원(천천히 회전). 다음 조각이 이 위를
        // 마우스 방향으로 돌고, 떨어진 블럭이 2초 이상 걸치면 게임오버 (MergeGame이 행성별로 판정·경고 깜박임)
        var orbit = new GameObject("DropOrbit");
        orbit.transform.SetParent(root.transform);
        orbit.transform.position = firstSlot;
        orbit.transform.localScale = new Vector3(DropOrbitRadius * 2f, DropOrbitRadius * 2f, 1f);
        var orbitSr = orbit.AddComponent<SpriteRenderer>();
        orbitSr.sprite = ring;
        orbitSr.color = OrbitColor;
        orbitSr.sortingOrder = -10;
        var orbitSpin = orbit.AddComponent<OrbitSpin>();

        var planet = CreatePlanet(root.transform, firstSlot, circle, planetOutline, orbitSr);

        // 드롭 위치 가이드선: 들고 있는 조각에서 행성 표면까지 (위치·회전은 DropController가 맞춘다)
        var guide = new GameObject("DropGuide");
        guide.transform.SetParent(root.transform);
        var guideLength = DropOrbitRadius - PlanetRadius;
        guide.transform.position = firstSlot + new Vector3(0f, PlanetRadius + guideLength * 0.5f, 0f);
        guide.transform.localScale = new Vector3(0.03f, guideLength, 1f);
        var guideSr = guide.AddComponent<SpriteRenderer>();
        guideSr.sprite = square;
        guideSr.color = GuideColor;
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
        var sound = gameGo.AddComponent<SoundManager>(); // AudioSource는 RequireComponent로 함께 붙는다
        SetupSounds(sound);

        SetRefs(game,
            ("tierTable", table),
            ("piecePrefab", piecePrefab),
            ("pieceRoot", pieces.transform),
            ("dropController", drop),
            ("hud", hud),
            ("gameOverEffect", gameOverEffect));
        var gameSo = new SerializedObject(game);
        gameSo.FindProperty("orbitDangerColor").colorValue = DangerColor;
        var planetsProp = gameSo.FindProperty("planets");
        planetsProp.arraySize = 1;
        planetsProp.GetArrayElementAtIndex(0).objectReferenceValue = planet;
        var slotsProp = gameSo.FindProperty("planetSlots");
        slotsProp.arraySize = PlanetSlots.Length;
        for (var i = 0; i < PlanetSlots.Length; i++)
            slotsProp.GetArrayElementAtIndex(i).vector2Value = PlanetSlots[i];
        gameSo.ApplyModifiedPropertiesWithoutUndo();

        var so = new SerializedObject(drop);
        so.FindProperty("game").objectReferenceValue = game;
        so.FindProperty("worldCamera").objectReferenceValue = cam;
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
        spawnerSo.ApplyModifiedPropertiesWithoutUndo();

        BuildStatsPanel(hud.transform, game, spawner);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    /// <summary>SoundManager에 Assets/05.Sound의 클립을 넣는다. 파일이 없으면 경고만 하고 비워 둔다.</summary>
    private static void SetupSounds(SoundManager sound)
    {
        var so = new SerializedObject(sound);
        var entries = so.FindProperty("entries");
        entries.arraySize = Sounds.Length;
        for (var i = 0; i < Sounds.Length; i++)
        {
            var (kind, file, volume, minInterval) = Sounds[i];
            var path = SoundDir + "/" + file;
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null) Debug.LogWarning("[MergeDrop] Sound not found: " + path);
            var e = entries.GetArrayElementAtIndex(i);
            e.FindPropertyRelative("kind").enumValueIndex = (int)kind;
            e.FindPropertyRelative("clip").objectReferenceValue = clip;
            e.FindPropertyRelative("volume").floatValue = volume;
            e.FindPropertyRelative("minInterval").floatValue = minInterval;
        }

        var bgmPath = SoundDir + "/" + BgmFile;
        var bgm = AssetDatabase.LoadAssetAtPath<AudioClip>(bgmPath);
        if (bgm == null) Debug.LogWarning("[MergeDrop] BGM not found: " + bgmPath);
        so.FindProperty("bgmClip").objectReferenceValue = bgm;
        so.FindProperty("bgmVolume").floatValue = BgmVolume;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>배경 별: 작은 흰 점을 고정 씨앗으로 흩뿌린다 (단색 우주 + 별, 성운·그라데이션 없음).</summary>
    private static void CreateStars(Transform parent, Sprite circle)
    {
        var stars = new GameObject("Stars");
        stars.transform.SetParent(parent);
        var oldState = Random.state;
        Random.InitState(StarSeed);
        for (var i = 0; i < StarCount; i++)
        {
            var star = new GameObject("Star");
            star.transform.SetParent(stars.transform);
            star.transform.position = new Vector3(Random.Range(-StarArea.x, StarArea.x), Random.Range(-StarArea.y, StarArea.y), 0f);
            var size = Random.Range(StarSizeRange.x, StarSizeRange.y);
            star.transform.localScale = new Vector3(size, size, 1f);
            var sr = star.AddComponent<SpriteRenderer>();
            sr.sprite = circle;
            sr.color = new Color(1f, 1f, 1f, Random.Range(StarAlphaRange.x, StarAlphaRange.y));
            sr.sortingOrder = -20; // 모든 오브젝트 뒤
        }
        Random.state = oldState;
    }

    /// <summary>URP Global Volume 하나에 Bloom만 둔다. 프로필 에셋은 Assets/03.Data/NeonVolumeProfile.asset.</summary>
    private static void CreateBloomVolume(Transform parent)
    {
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);
        }
        if (!profile.TryGet(out Bloom bloom))
        {
            bloom = profile.Add<Bloom>(true);
            bloom.name = "Bloom";
            AssetDatabase.AddObjectToAsset(bloom, profile);
        }
        bloom.active = true;
        bloom.threshold.Override(BloomThreshold);
        bloom.intensity.Override(BloomIntensity);
        bloom.scatter.Override(BloomScatter);
        EditorUtility.SetDirty(bloom);
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();

        var go = new GameObject("GlobalVolume");
        go.transform.SetParent(parent);
        var volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = profile;
    }

    /// <summary>
    /// 행성 하나: 원형 지형 + 외곽선 + 금 + 중력 + Planet(체력·궤도·블럭 목록).
    /// 궤도는 행성 스케일·흔들림을 따라가지 않도록 따로 만든 것을 참조로 넘긴다.
    /// </summary>
    private static Planet CreatePlanet(Transform parent, Vector3 position, Sprite circle, Sprite outline, SpriteRenderer orbit)
    {
        var go = new GameObject("Planet");
        go.transform.SetParent(parent);
        go.transform.position = position;
        // Circle 스프라이트는 지름 1 유닛
        go.transform.localScale = new Vector3(PlanetRadius * 2f, PlanetRadius * 2f, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = circle;
        sr.color = PlanetColor;
        sr.sortingOrder = -5;
        go.AddComponent<CircleCollider2D>().radius = 0.5f;

        // 얇은 네온 외곽선: 행성 자식(같은 지름). 금(-4) 위에 그린다
        var outlineGo = new GameObject("Outline");
        outlineGo.transform.SetParent(go.transform, false);
        var outlineSr = outlineGo.AddComponent<SpriteRenderer>();
        outlineSr.sprite = outline;
        outlineSr.color = PlanetOutlineColor;
        outlineSr.sortingOrder = -3;

        // 행성 체력이 줄면 금이 간다 (MergeGame이 체력 바뀔 때·재시작 때 부름). 금은 외곽선 색
        var cracks = go.AddComponent<PlanetCracks>();
        var cracksSo = new SerializedObject(cracks);
        cracksSo.FindProperty("crackColor").colorValue = PlanetOutlineColor;
        cracksSo.ApplyModifiedPropertiesWithoutUndo();
        go.AddComponent<PlanetGravity>();

        var planet = go.AddComponent<Planet>();
        var planetSo = new SerializedObject(planet);
        planetSo.FindProperty("radius").floatValue = PlanetRadius;
        planetSo.FindProperty("orbitRadius").floatValue = DropOrbitRadius;
        planetSo.FindProperty("orbit").objectReferenceValue = orbit;
        planetSo.ApplyModifiedPropertiesWithoutUndo();
        return planet;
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
        resultBest.color = AccentColor; // 최고 점수는 강조색
        var restartHint = CreateCenterText("RestartHint", panel.transform, font, 40, new Vector2(0f, -300f));
        restartHint.text = "Press R to restart";
        panel.SetActive(false);

        var hudSo = new SerializedObject(hud);
        hudSo.FindProperty("accentColor").colorValue = AccentColor;
        hudSo.ApplyModifiedPropertiesWithoutUndo();
        SetRefs(hud,
            ("scoreText", score),
            ("planetHealthText", planetHealth),
            ("resultPanel", panelImage),
            ("resultScoreText", resultScore),
            ("resultBestText", resultBest),
            ("restartHintText", restartHint));
        return hud;
    }

    /// <summary>
    /// #125 왼쪽 스탯 UI: 체력 아래에 파괴한 메테오 수, 그 아래 단계별 행성 개수·공격력·사거리 목록.
    /// 목록 줄은 StatsPanel이 실행 중에 만든다.
    /// </summary>
    private static void BuildStatsPanel(Transform canvas, MergeGame game, EnemySpawner spawner)
    {
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var root = new GameObject("StatsPanel", typeof(RectTransform));
        root.transform.SetParent(canvas, false);
        var rootRt = (RectTransform)root.transform;
        rootRt.anchorMin = rootRt.anchorMax = rootRt.pivot = new Vector2(0f, 1f);
        rootRt.anchoredPosition = new Vector2(48f, -190f); // 체력(PlanetHealth) 아래
        rootRt.sizeDelta = new Vector2(600f, 700f);
        // 게임종료 결과 화면(어두운 배경)이 스탯 위를 덮도록 그보다 앞 순서에 둔다
        var result = canvas.Find("ResultPanel");
        if (result != null) root.transform.SetSiblingIndex(result.GetSiblingIndex());
        var panel = root.AddComponent<StatsPanel>();

        var meteor = CreateText("Meteor", root.transform, font, 40, TextAnchor.UpperLeft);
        var meteorRt = meteor.rectTransform;
        meteorRt.anchorMin = meteorRt.anchorMax = meteorRt.pivot = new Vector2(0f, 1f);
        meteorRt.anchoredPosition = Vector2.zero;
        meteorRt.sizeDelta = new Vector2(600f, 56f);
        meteor.text = "메테오 파괴: 0"; // 색·20 아래 이동은 StatsPanel이 실행 중에 적용

        var list = new GameObject("PlanetStats", typeof(RectTransform));
        list.transform.SetParent(root.transform, false);
        var listRt = (RectTransform)list.transform;
        listRt.anchorMin = listRt.anchorMax = listRt.pivot = new Vector2(0f, 1f);
        listRt.anchoredPosition = new Vector2(0f, -76f); // 메테오 수 아래
        listRt.sizeDelta = new Vector2(600f, 600f);

        SetRefs(panel,
            ("game", game),
            ("spawner", spawner),
            ("meteorText", meteor),
            ("listRoot", listRt),
            ("font", font));
        var so = new SerializedObject(panel);
        so.FindProperty("textColor").colorValue = UiTextColor;
        so.ApplyModifiedPropertiesWithoutUndo();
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
        text.color = UiTextColor;
        text.fontStyle = FontStyle.Bold; // 굵은 산세리프 하나
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    private static Color Hex(string hex, float alpha = 1f)
    {
        var c = PieceTierTable.Hex(hex);
        c.a = alpha;
        return c;
    }

    private static void SetRefs(Object target, params (string name, Object value)[] fields)
    {
        var so = new SerializedObject(target);
        foreach (var (name, value) in fields)
            so.FindProperty(name).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
