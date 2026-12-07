using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

public sealed class AudioManager : SingletonBase<AudioManager>
{
    private const double InitialStartDelaySeconds = 0.2d;
    private const double MinimumScheduleBufferSeconds = 0.05d;
    private const string MusicVolumeParameter = "MusicVolume";
    private const string SfxVolumeParameter = "SFXVolume";
    private const float MusicMaximumDb = -12f;
    private const float SfxMaximumDb = 0f;
    private const float MutedVolumeDb = -80f;

    [Header("BGM Sources")]
    [SerializeField] private AudioSource _bgmSourceA;
    [SerializeField] private AudioSource _bgmSourceB;

    [Header("Playlist Order")]
    [SerializeField] private AudioClip _track1;
    [SerializeField] private AudioClip _track2;
    [SerializeField] private AudioClip _track3;

    [Header("Scheduling")]
    [Tooltip("How early the next track is scheduled before the current track ends.")]
    [SerializeField, Min(0.1f)] private float _scheduleLeadTime = 1f;

    [Header("SFX")]
    [SerializeField] private SfxCatalog _sfxCatalog;
    [SerializeField] private AudioMixerGroup _sfxMixerGroup;
    [SerializeField, Min(1)] private int _initialSfxPoolSize = 12;
    [SerializeField, Min(1)] private int _maximumSfxPoolSize = 32;

    private AudioSource[] _bgmSources;
    private AudioClip[] _playlist;
    private bool _isPrimaryInstance;

    private readonly List<AudioSource> _sfxPool = new List<AudioSource>();
    private readonly Dictionary<SfxId, AudioClip> _lastPlayedSfxClips =
        new Dictionary<SfxId, AudioClip>();
    private readonly HashSet<SfxId> _reportedInvalidSfxIds = new HashSet<SfxId>();

    private Transform _sfxPoolRoot;
    private bool _isSfxReady;
    private bool _reportedSfxPoolExhaustion;
    private readonly HashSet<string> _reportedUnavailableMixerParameters =
        new HashSet<string>();

    protected override void Awake()
    {
        base.Awake();

        // SingletonBase destroys duplicates at the end of the frame.
        // This guard prevents a duplicate from starting its own playlist first.
        _isPrimaryInstance = Instance == this;
        if (!_isPrimaryInstance)
        {
            return;
        }

        if (transform.parent != null)
        {
            Debug.LogError(
                "[AudioManager] AudioManager must be a root GameObject so " +
                "SingletonBase can preserve it with DontDestroyOnLoad.",
                this
            );
            enabled = false;
            return;
        }

        _bgmSources = new[] { _bgmSourceA, _bgmSourceB };
        _playlist = new[] { _track1, _track2, _track3 };

        InitializeSfxSystem();
    }

    private void Start()
    {
        if (!_isPrimaryInstance || !enabled)
        {
            return;
        }

        ApplySavedMixerVolumes();

        if (!ValidateConfiguration())
        {
            return;
        }

        ConfigureSources();
        StartCoroutine(PrepareAndSchedulePlaylist());
    }

    private bool ValidateConfiguration()
    {
        if (_bgmSourceA == null || _bgmSourceB == null)
        {
            Debug.LogError(
                "[AudioManager] Assign both Bgm Source A and Bgm Source B in the Inspector.",
                this
            );
            return false;
        }

        if (_bgmSourceA == _bgmSourceB)
        {
            Debug.LogError(
                "[AudioManager] Bgm Source A and Bgm Source B must be two different AudioSource components.",
                this
            );
            return false;
        }

        if (!_bgmSourceA.gameObject.activeInHierarchy || !_bgmSourceB.gameObject.activeInHierarchy)
        {
            Debug.LogError(
                "[AudioManager] Both BGM AudioSource GameObjects must be active.",
                this
            );
            return false;
        }

        for (int i = 0; i < _playlist.Length; i++)
        {
            AudioClip clip = _playlist[i];
            if (clip == null)
            {
                Debug.LogError($"[AudioManager] Track {i + 1} is missing in the Inspector.", this);
                return false;
            }

            if (clip.samples <= 0 || clip.frequency <= 0)
            {
                Debug.LogError(
                    $"[AudioManager] Track {i + 1} ('{clip.name}') has invalid sample data.",
                    this
                );
                return false;
            }
        }

        if (_track1 == _track2 || _track1 == _track3 || _track2 == _track3)
        {
            Debug.LogWarning(
                "[AudioManager] Two or more playlist fields reference the same AudioClip. " +
                "The playlist will still run in field order, but verify the Inspector assignments.",
                this
            );
        }

        return true;
    }

    private void ConfigureSources()
    {
        foreach (AudioSource source in _bgmSources)
        {
            source.Stop();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
        }
    }

    private IEnumerator PrepareAndSchedulePlaylist()
    {
        foreach (AudioClip clip in _playlist)
        {
            if (clip.loadState == AudioDataLoadState.Unloaded)
            {
                clip.LoadAudioData();
            }
        }

        while (AnyTrackIsLoading())
        {
            yield return null;
        }

        for (int i = 0; i < _playlist.Length; i++)
        {
            if (_playlist[i].loadState == AudioDataLoadState.Failed)
            {
                Debug.LogError(
                    $"[AudioManager] Failed to load Track {i + 1} ('{_playlist[i].name}'). " +
                    "The BGM playlist was not started.",
                    this
                );
                yield break;
            }
        }

        yield return SchedulePlaylist();
    }

    private bool AnyTrackIsLoading()
    {
        foreach (AudioClip clip in _playlist)
        {
            if (clip.loadState == AudioDataLoadState.Loading)
            {
                return true;
            }
        }

        return false;
    }

    private IEnumerator SchedulePlaylist()
    {
        int trackIndex = 0;
        int sourceIndex = 0;
        double nextStartTime = AudioSettings.dspTime + InitialStartDelaySeconds;

        while (true)
        {
            AudioClip clip = _playlist[trackIndex];
            AudioSource source = _bgmSources[sourceIndex];

            double dspNow = AudioSettings.dspTime;
            if (nextStartTime < dspNow + MinimumScheduleBufferSeconds)
            {
                Debug.LogWarning(
                    $"[AudioManager] Scheduling for '{clip.name}' was late. " +
                    "Recovering at the earliest safe DSP time.",
                    this
                );
                nextStartTime = dspNow + MinimumScheduleBufferSeconds;
            }

            source.clip = clip;
            source.PlayScheduled(nextStartTime);

            double clipDuration = (double)clip.samples / clip.frequency;
            nextStartTime += clipDuration;

            trackIndex = (trackIndex + 1) % _playlist.Length;
            sourceIndex = (sourceIndex + 1) % _bgmSources.Length;

            // Keep the lead time shorter than half of very short test clips.
            // This ensures an AudioSource is not reused before its previous track ends.
            double effectiveLeadTime = Math.Min(_scheduleLeadTime, clipDuration * 0.5d);
            double nextSchedulingTime = nextStartTime - effectiveLeadTime;

            while (AudioSettings.dspTime < nextSchedulingTime)
            {
                yield return null;
            }
        }
    }

    public void SetMusicVolumeNormalized(float normalizedVolume)
    {
        AudioMixer musicMixer = null;

        if (_bgmSourceA != null &&
            _bgmSourceA.outputAudioMixerGroup != null)
        {
            musicMixer =
                _bgmSourceA.outputAudioMixerGroup.audioMixer;
        }
        else if (_bgmSourceB != null &&
                 _bgmSourceB.outputAudioMixerGroup != null)
        {
            musicMixer =
                _bgmSourceB.outputAudioMixerGroup.audioMixer;
        }

        SetMixerVolume(
            musicMixer,
            MusicVolumeParameter,
            normalizedVolume,
            MusicMaximumDb
        );
    }

    public void SetSfxVolumeNormalized(float normalizedVolume)
    {
        AudioMixer sfxMixer =
            _sfxMixerGroup != null
                ? _sfxMixerGroup.audioMixer
                : null;

        SetMixerVolume(
            sfxMixer,
            SfxVolumeParameter,
            normalizedVolume,
            SfxMaximumDb
        );
    }

    private void ApplySavedMixerVolumes()
    {
        SetMusicVolumeNormalized(GameSettings.MusicVolume);
        SetSfxVolumeNormalized(GameSettings.SfxVolume);
    }

    private void SetMixerVolume(
        AudioMixer mixer,
        string parameterName,
        float normalizedVolume,
        float maximumDb
    )
    {
        if (!_isPrimaryInstance)
        {
            return;
        }

        if (mixer == null)
        {
            ReportUnavailableMixerParameterOnce(
                parameterName,
                "cannot be applied because its AudioMixer is not assigned"
            );

            return;
        }

        float volumeDb = ConvertLinearVolumeToDb(
            normalizedVolume,
            maximumDb
        );

        if (!mixer.SetFloat(parameterName, volumeDb))
        {
            ReportUnavailableMixerParameterOnce(
                parameterName,
                "was not found. Expose the matching AudioMixer " +
                "Group Volume parameter using this exact name"
            );

            return;
        }

        _reportedUnavailableMixerParameters.Remove(parameterName);
    }

    private static float ConvertLinearVolumeToDb(
        float normalizedVolume,
        float maximumDb
    )
    {
        float volume = Mathf.Clamp01(normalizedVolume);

        if (volume <= 0.0001f)
        {
            return MutedVolumeDb;
        }

        return Mathf.Clamp(
            maximumDb + 20f * Mathf.Log10(volume),
            MutedVolumeDb,
            maximumDb
        );
    }

    private void ReportUnavailableMixerParameterOnce(
        string parameterName,
        string reason
    )
    {
        if (!_reportedUnavailableMixerParameters.Add(parameterName))
        {
            return;
        }

        Debug.LogWarning(
            $"[AudioManager] Mixer parameter '{parameterName}' {reason}. " +
            "BGM and SFX playback will continue with the current mixer value.",
            this
        );
    }

    public bool PlaySfx2D(
        SfxId id,
        float volumeMultiplier = 1f,
        float pitchMultiplier = 1f
    )
    {
        return PlaySfx(
            id,
            transform.position,
            false,
            volumeMultiplier,
            pitchMultiplier
        );
    }

    public bool PlaySfx3D(
        SfxId id,
        Vector3 position,
        float volumeMultiplier = 1f,
        float pitchMultiplier = 1f
    )
    {
        return PlaySfx(
            id,
            position,
            true,
            volumeMultiplier,
            pitchMultiplier
        );
    }

    private void InitializeSfxSystem()
    {
        if (_sfxCatalog == null)
        {
            Debug.LogWarning(
                "[AudioManager] SFX Catalog is not assigned. BGM will continue without SFX.",
                this
            );
            return;
        }

        if (_sfxMixerGroup == null)
        {
            Debug.LogWarning(
                "[AudioManager] SFX Mixer Group is not assigned. BGM will continue without SFX.",
                this
            );
            return;
        }

        _initialSfxPoolSize = Mathf.Max(1, _initialSfxPoolSize);
        _maximumSfxPoolSize = Mathf.Max(_initialSfxPoolSize, _maximumSfxPoolSize);

        GameObject poolRootObject = new GameObject("SFX_Pool");
        _sfxPoolRoot = poolRootObject.transform;
        _sfxPoolRoot.SetParent(transform, false);

        for (int i = 0; i < _initialSfxPoolSize; i++)
        {
            CreateSfxSource();
        }

        _isSfxReady = true;
    }

    private bool PlaySfx(
        SfxId id,
        Vector3 position,
        bool use3D,
        float volumeMultiplier,
        float pitchMultiplier
    )
    {
        if (!_isPrimaryInstance || !_isSfxReady)
        {
            return false;
        }

        if (!_sfxCatalog.TryGetEntry(id, out SfxEntry entry))
        {
            ReportInvalidSfxIdOnce(id, "is not configured in the SFX Catalog");
            return false;
        }

        _lastPlayedSfxClips.TryGetValue(id, out AudioClip previousClip);
        if (!entry.TryGetRandomClip(previousClip, out AudioClip clip))
        {
            ReportInvalidSfxIdOnce(id, "does not contain a valid AudioClip");
            return false;
        }

        AudioSource source = GetAvailableSfxSource();
        if (source == null)
        {
            return false;
        }

        float volume = Mathf.Max(0f, entry.Volume * volumeMultiplier);
        if (volume <= 0f)
        {
            return false;
        }

        source.transform.position = position;
        source.clip = clip;
        source.outputAudioMixerGroup = _sfxMixerGroup;
        source.volume = volume;
        source.pitch = Mathf.Clamp(entry.GetRandomPitch() * pitchMultiplier, 0.01f, 3f);
        source.spatialBlend = use3D ? 1f : 0f;
        source.minDistance = entry.MinimumDistance;
        source.maxDistance = entry.MaximumDistance;
        source.Play();

        _lastPlayedSfxClips[id] = clip;
        return true;
    }

    private AudioSource GetAvailableSfxSource()
    {
        foreach (AudioSource source in _sfxPool)
        {
            if (source != null && !source.isPlaying)
            {
                _reportedSfxPoolExhaustion = false;
                return source;
            }
        }

        if (_sfxPool.Count < _maximumSfxPoolSize)
        {
            _reportedSfxPoolExhaustion = false;
            return CreateSfxSource();
        }

        if (!_reportedSfxPoolExhaustion)
        {
            Debug.LogWarning(
                $"[AudioManager] All {_maximumSfxPoolSize} SFX sources are busy. " +
                "The new SFX request was skipped.",
                this
            );
            _reportedSfxPoolExhaustion = true;
        }

        return null;
    }

    private AudioSource CreateSfxSource()
    {
        GameObject sourceObject = new GameObject($"SFX_Source_{_sfxPool.Count + 1:00}");
        sourceObject.transform.SetParent(_sfxPoolRoot, false);

        AudioSource source = sourceObject.AddComponent<AudioSource>();
        source.outputAudioMixerGroup = _sfxMixerGroup;
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;
        source.dopplerLevel = 0f;
        source.rolloffMode = AudioRolloffMode.Logarithmic;
        source.minDistance = 1f;
        source.maxDistance = 20f;

        _sfxPool.Add(source);
        return source;
    }

    private void ReportInvalidSfxIdOnce(SfxId id, string reason)
    {
        if (!_reportedInvalidSfxIds.Add(id))
        {
            return;
        }

        Debug.LogWarning($"[AudioManager] SFX ID '{id}' {reason}. Nothing was played.", this);
    }
}
