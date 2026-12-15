using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

public sealed class AudioManager : SingletonBase<AudioManager>
{
    private const string MainMenuSceneName = "MainMenu";
    private const string InvestigationSceneName = "Investigation-Case 1";
    private const string CourtTrialSceneName = "CourtTrial";
    private const string MusicVolumeParameter = "MusicVolume";
    private const string SfxVolumeParameter = "SFXVolume";
    private const float MusicMaximumDb = -12f;
    private const float SfxMaximumDb = 0f;
    private const float MutedVolumeDb = -80f;

    [Header("BGM Sources")]
    [SerializeField] private AudioSource _bgmSourceA;
    [SerializeField] private AudioSource _bgmSourceB;

    [Header("Scene BGM")]
    [SerializeField] private AudioClip _track1;
    [SerializeField] private AudioClip _track2;
    [SerializeField] private AudioClip _track3;

    [Header("SFX")]
    [SerializeField] private SfxCatalog _sfxCatalog;
    [SerializeField] private AudioMixerGroup _sfxMixerGroup;
    [SerializeField, Min(1)] private int _initialSfxPoolSize = 12;
    [SerializeField, Min(1)] private int _maximumSfxPoolSize = 32;

    private AudioSource[] _bgmSources;
    private bool _isPrimaryInstance;
    private bool _isBgmReady;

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
        SceneManager.sceneLoaded += OnSceneLoaded;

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
        _isBgmReady = true;
        PlayBgmForScene(SceneManager.GetActiveScene().name);
    }

    protected override void OnDestroy()
    {
        if (_isPrimaryInstance)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        base.OnDestroy();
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

        AudioClip[] sceneTracks = { _track1, _track2, _track3 };
        for (int i = 0; i < sceneTracks.Length; i++)
        {
            AudioClip clip = sceneTracks[i];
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
                "[AudioManager] Two or more scene BGM fields reference the same AudioClip. " +
                "Verify the Inspector assignments for MainMenu, Investigation, and CourtTrial.",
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
            source.clip = null;
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode loadSceneMode)
    {
        if (!_isPrimaryInstance || !_isBgmReady)
        {
            return;
        }

        PlayBgmForScene(scene.name);
    }

    private void PlayBgmForScene(string sceneName)
    {
        AudioClip sceneTrack = GetTrackForScene(sceneName);
        StopBgmSources();

        if (sceneTrack == null)
        {
            Debug.LogWarning(
                $"[AudioManager] Scene '{sceneName}' has no assigned BGM track. " +
                "BGM playback was stopped for this scene.",
                this
            );
            return;
        }

        if (sceneTrack.loadState == AudioDataLoadState.Failed)
        {
            Debug.LogError(
                $"[AudioManager] Failed to load BGM '{sceneTrack.name}' " +
                $"for scene '{sceneName}'.",
                this
            );
            return;
        }

        _bgmSourceA.clip = sceneTrack;
        _bgmSourceA.loop = true;
        _bgmSourceA.Play();
    }

    private AudioClip GetTrackForScene(string sceneName)
    {
        switch (sceneName)
        {
            case MainMenuSceneName:
                return _track1;
            case InvestigationSceneName:
                return _track2;
            case CourtTrialSceneName:
                return _track3;
            default:
                return null;
        }
    }

    private void StopBgmSources()
    {
        foreach (AudioSource source in _bgmSources)
        {
            if (source == null)
            {
                continue;
            }

            source.Stop();
            source.clip = null;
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
