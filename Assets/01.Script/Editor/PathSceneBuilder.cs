using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 디펜스 게임식 길 지형 씬을 만든다. 메뉴: MergeDrop/Build Path Scene.
/// 다시 실행하면 같은 구성으로 덮어쓴다. 머지드롭 씬(SampleScene)은 건드리지 않는다.
/// </summary>
public static class PathSceneBuilder
{
    private const string ScenePath = "Assets/Scenes/PathScene.unity";
    private const string SquarePath = "Assets/02.Art/Square.png";

    private static readonly Color GroundColor = new(0.30f, 0.52f, 0.30f);

    // 왼쪽 위에서 내려와 → 오른쪽 → 위 → 오른쪽 → 아래 → 오른쪽 → 위로 나간다
    private static readonly Vector2[] DefaultWaypoints =
    {
        new(-10f, 8f),
        new(-10f, -4.5f),
        new(-2f, -4.5f),
        new(-2f, 4.5f),
        new(2f, 4.5f),
        new(2f, -4.5f),
        new(10f, -4.5f),
        new(10f, 8f),
    };

    [MenuItem("MergeDrop/Build Path Scene")]
    public static void Build()
    {
        var square = AssetDatabase.LoadAssetAtPath<Sprite>(SquarePath);
        if (square == null)
        {
            Debug.LogError("[MergeDrop] " + SquarePath + " 이 없습니다. 먼저 MergeDrop/Build Scene을 실행하세요.");
            return;
        }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 7f;
        cam.transform.position = new Vector3(0f, 0f, -10f);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = GroundColor;

        var pathGo = new GameObject("Path");
        var path = pathGo.AddComponent<PathTerrain>();
        path.SetSprite(square);
        path.SetWaypoints(DefaultWaypoints);
        path.Rebuild();

        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log("[MergeDrop] Path scene built: " + ScenePath);
    }
}
