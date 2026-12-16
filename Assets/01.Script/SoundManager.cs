using UnityEngine;

/// <summary>
/// 효과음과 배경음악(BGM)을 재생한다. BGM은 시작할 때 스스로 반복 재생한다.
/// 씬에 하나 두고 SoundManager.Play(SoundManager.Kind.Merge)처럼 부른다.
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

    [Header("BGM")]
    [Tooltip("씬 시작부터 반복 재생할 배경음악. 비어 있으면 재생하지 않는다")]
    [SerializeField] private AudioClip bgmClip;
    [Tooltip("배경음악 볼륨. 효과음을 가리지 않게 작게 (masterVolume이 함께 곱해진다)")]
    [Range(0f, 1f)] [SerializeField] private float bgmVolume = 0.6f;

    private static SoundManager instance;
    private AudioSource source;
    private AudioSource bgmSource; // 효과음 PlayOneShot과 서로 끊지 않게 BGM은 따로 낸다

    private void Awake()
    {
        instance = this;
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        foreach (var e in entries)
            if (e != null) e.lastPlayTime = float.NegativeInfinity;

        bgmSource = gameObject.AddComponent<AudioSource>();
        bgmSource.playOnAwake = false;
        bgmSource.loop = true;
    }

    private void Start()
    {
        // R 재시작·게임오버는 씬을 다시 읽지 않으므로 BGM은 끊기지 않고 이어진다
        if (bgmClip == null) return;
        bgmSource.clip = bgmClip;
        bgmSource.volume = bgmVolume * masterVolume;
        bgmSource.Play();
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
