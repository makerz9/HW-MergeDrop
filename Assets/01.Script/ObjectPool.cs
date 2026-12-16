using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// 자주 생기고 사라지는 오브젝트(블럭, 적, 투사체, 이펙트)를 Instantiate/Destroy 대신 꺼내 쓰고 돌려놓는 풀.
///   Get(prefab, ...): 프리팹별 풀 (블럭, 적 종류별). 풀이 비면 프리팹을 새로 만든다.
///   Get(create): 프리팹 없이 실행 중 만드는 오브젝트의 타입별 풀 (투사체, 이펙트).
///   Release(obj): 꺼서 풀로 돌려놓는다. 이미 풀에 있는 오브젝트는 무시한다.
/// 꺼낸 오브젝트의 상태(체력, 단계, 색, 속도 등)는 각 스크립트의 Setup/Spawn이 처음 상태로 되돌린다.
/// 돌려놓은 프레임에는 다시 꺼내지 않는다 (같은 프레임에 남은 충돌 알림·참조가 새 오브젝트로 넘어가지 않게).
/// </summary>
public static class ObjectPool
{
    private static readonly Dictionary<object, Queue<PooledObject>> pools = new();
    private static Transform root;

    // 도메인 리로드를 끈 에디터에서도 플레이마다 비운다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        pools.Clear();
        root = null;
    }

    /// <summary>prefab 풀에서 하나 꺼내 position·rotation·parent에 놓고 켠다.</summary>
    public static T Get<T>(T prefab, Vector3 position, Quaternion rotation, Transform parent = null) where T : Component
    {
        if (TryTake(prefab, out var pooled))
        {
            var t = pooled.transform;
            t.SetParent(parent, false);
            t.SetPositionAndRotation(position, rotation);
            pooled.gameObject.SetActive(true);
            return pooled.GetComponent<T>();
        }

        var created = Object.Instantiate(prefab, position, rotation, parent);
        AddPooled(created.gameObject, prefab);
        return created;
    }

    /// <summary>T 타입 풀에서 하나 꺼내 켠다. 풀이 비면 create로 새로 만든다.</summary>
    public static T Get<T>(Func<T> create, Transform parent = null) where T : Component
    {
        var key = typeof(T);
        if (TryTake(key, out var pooled))
        {
            pooled.transform.SetParent(parent, false);
            pooled.gameObject.SetActive(true);
            return pooled.GetComponent<T>();
        }

        var created = create();
        if (parent != null) created.transform.SetParent(parent, false);
        AddPooled(created.gameObject, key);
        return created;
    }

    /// <summary>오브젝트를 끄고 풀로 돌려놓는다. 풀에서 나온 게 아니면 그냥 파괴한다.</summary>
    public static void Release(Component obj)
    {
        if (obj == null) return;
        if (!obj.TryGetComponent(out PooledObject pooled))
        {
            Object.Destroy(obj.gameObject);
            return;
        }
        if (pooled.InPool) return;

        pooled.InPool = true;
        pooled.ReleasedFrame = Time.frameCount;
        pooled.gameObject.SetActive(false);
        pooled.transform.SetParent(Root, false);
        GetQueue(pooled.Key).Enqueue(pooled);
    }

    private static bool TryTake(object key, out PooledObject pooled)
    {
        var queue = GetQueue(key);
        while (queue.Count > 0)
        {
            var head = queue.Peek();
            if (head == null) { queue.Dequeue(); continue; } // 씬 정리 등으로 파괴된 것
            if (head.ReleasedFrame >= Time.frameCount) break; // 이번 프레임에 돌려놓은 것은 다음 프레임부터
            queue.Dequeue();
            head.InPool = false;
            pooled = head;
            return true;
        }
        pooled = null;
        return false;
    }

    private static void AddPooled(GameObject go, object key)
    {
        var pooled = go.AddComponent<PooledObject>();
        pooled.Key = key;
    }

    private static Queue<PooledObject> GetQueue(object key)
    {
        if (!pools.TryGetValue(key, out var queue))
        {
            queue = new Queue<PooledObject>();
            pools[key] = queue;
        }
        return queue;
    }

    /// <summary>풀에 들어간(꺼진) 오브젝트를 모아 두는 부모. 하이어라키를 깔끔하게 유지한다.</summary>
    private static Transform Root
    {
        get
        {
            if (root == null) root = new GameObject("[ObjectPool]").transform;
            return root;
        }
    }
}
