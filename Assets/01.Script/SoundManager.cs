using UnityEngine;

/// <summary>
/// 효과음을 재생한다. 씬에 하나 두고 SoundManager.Play(SoundManager.Kind.Merge)처럼 부른다.
/// 소리마다 볼륨과 최소 간격이 있어, 블럭 여러 개가 한꺼번에 쏘거나 맞아도 같은 소리가 너무 겹치지 않는다.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class SoundManager : MonoBehaviour
{
    public enum Kind
    {
        Drop,       // 블럭 드롭
        Merge,      // 블럭 머지
        Fire,       // 블럭 발사
        Hit,        // 투사체가 적에 맞음
        EnemyDie,   // 적 처치
        PlanetHit,  // 적이 행성에 부딪힘
    }

    [System.Serializable]
    public class Entry
    {
        public Kind kind;
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 1f;
        [Tooltip("같은 소리를 다시 낼 수 있는 최소 간격(초). 0이면 제한 없음")]
        public float minInterval;
        [System.NonSerialized] public float lastPlayTime = float.NegativeInfinity;
    }

    [SerializeField] private Entry[] entries = System.Array.Empty<Entry>();
    [Tooltip("전체 효과음 볼륨")]
    [Range(0f, 1f)] [SerializeField] private float masterVolume = 1f;

    private static SoundManager instance;
    private AudioSource source;

    private void Awake()
    {
        instance = this;
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        foreach (var e in entries)
            if (e != null) e.lastPlayTime = float.NegativeInfinity;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    /// <summary>kind 소리를 한 번 낸다. 씬에 SoundManager가 없거나 클립이 비어 있으면 아무것도 안 한다.</summary>
    public static void Play(Kind kind)
    {
        if (instance != null) instance.PlayInternal(kind);
    }

    private void PlayInternal(Kind kind)
    {
        foreach (var e in entries)
        {
            if (e == null || e.kind != kind || e.clip == null) continue;
            // 슬로모션·멈춤에도 간격이 실제 시간 기준이 되게 unscaled 시간을 쓴다
            var now = Time.unscaledTime;
            if (now - e.lastPlayTime < e.minInterval) return;
            e.lastPlayTime = now;
            source.PlayOneShot(e.clip, e.volume * masterVolume);
            return;
        }
    }
}
