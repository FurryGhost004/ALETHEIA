using System.Collections;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Button))]
public sealed class UIButtonSfx : MonoBehaviour
{
    [Header("SFX Sequence")]
    [SerializeField] private SfxId _primarySfxId = SfxId.UIButtonClick;
    [SerializeField] private SfxId _secondarySfxId = SfxId.None;
    [SerializeField, Min(0f)] private float _secondaryDelay = 0.05f;

    [Header("Playback")]
    [SerializeField, Min(0f)] private float _volumeMultiplier = 1f;
    [SerializeField, Range(0.01f, 3f)] private float _pitchMultiplier = 1f;

    private Button _button;
    private bool _listenerRegistered;

    private void Awake()
    {
        _button = GetComponent<Button>();
    }

    private void Start()
    {
        if (_button == null || _listenerRegistered)
        {
            return;
        }

        _button.onClick.AddListener(OnButtonClicked);
        _listenerRegistered = true;
    }

    private void OnDestroy()
    {
        if (_button != null && _listenerRegistered)
        {
            _button.onClick.RemoveListener(OnButtonClicked);
        }
    }

    private void OnButtonClicked()
    {
        if (_button == null || !_button.IsInteractable())
        {
            return;
        }

        AudioManager audioManager = AudioManager.Instance;
        if (audioManager == null)
        {
            return;
        }

        PlaySfx(
            audioManager,
            _primarySfxId,
            _volumeMultiplier,
            _pitchMultiplier
        );

        if (_secondarySfxId == SfxId.None)
        {
            return;
        }

        if (_secondaryDelay <= 0f)
        {
            PlaySfx(
                audioManager,
                _secondarySfxId,
                _volumeMultiplier,
                _pitchMultiplier
            );
            return;
        }

        audioManager.StartCoroutine(
            PlayDelayedSfx(
                audioManager,
                _secondarySfxId,
                _secondaryDelay,
                _volumeMultiplier,
                _pitchMultiplier
            )
        );
    }

    private static IEnumerator PlayDelayedSfx(
        AudioManager audioManager,
        SfxId sfxId,
        float delay,
        float volumeMultiplier,
        float pitchMultiplier
    )
    {
        yield return new WaitForSecondsRealtime(delay);

        PlaySfx(
            audioManager,
            sfxId,
            volumeMultiplier,
            pitchMultiplier
        );
    }

    private static void PlaySfx(
        AudioManager audioManager,
        SfxId sfxId,
        float volumeMultiplier,
        float pitchMultiplier
    )
    {
        if (audioManager == null || sfxId == SfxId.None)
        {
            return;
        }

        audioManager.PlaySfx2D(
            sfxId,
            volumeMultiplier,
            pitchMultiplier
        );
    }
}
