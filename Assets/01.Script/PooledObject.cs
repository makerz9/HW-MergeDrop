using UnityEngine;

/// <summary>풀에서 나온 오브젝트에 붙는 표시. 어느 풀로 돌아갈지와 풀 안에 있는지를 기억한다.</summary>
[DisallowMultipleComponent]
public class PooledObject : MonoBehaviour
{
    public object Key { get; set; }
    public bool InPool { get; set; }
    public int ReleasedFrame { get; set; } = -1;
}
