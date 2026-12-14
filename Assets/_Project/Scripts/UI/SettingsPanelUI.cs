using UnityEngine;
using UnityEngine.UI;

public sealed class SettingsPanelUI : MonoBehaviour
{
    [Header("Settings Sliders")]
    [SerializeField] private Slider _musicVolumeSlider;
    [SerializeField] private Slider _sfxVolumeSlider;
    [SerializeField] private Slider _mouseSensitivitySlider;

    [Header("Optional Gameplay Reference")]
    [Tooltip(
        "Assign PlayerLook in gameplay scenes. " +
        "This can remain empty in MainMenu."
    )]
    [SerializeField] private PlayerLook _playerLook;

    private bool _hasUnsavedChanges;

    private void OnEnable()
    {
        RemoveListeners();
        ConfigureSliders();
        ResolvePlayerLook();

        if (_musicVolumeSlider != null)
        {
            _musicVolumeSlider.SetValueWithoutNotify(
                GameSettings.MusicVolume
            );
        }

        if (_sfxVolumeSlider != null)
        {
            _sfxVolumeSlider.SetValueWithoutNotify(
                GameSettings.SfxVolume
            );
        }

        if (_mouseSensitivitySlider != null)
        {
            _mouseSensitivitySlider.SetValueWithoutNotify(
                GameSettings.MouseSensitivity
            );
        }

        ApplyCurrentSettings();
        AddListeners();
    }

    private void OnDisable()
    {
        RemoveListeners();
        SaveIfNeeded();
    }

    private void ConfigureSliders()
    {
        if (_musicVolumeSlider != null)
        {
            _musicVolumeSlider.minValue = 0f;
            _musicVolumeSlider.maxValue = 1f;
            _musicVolumeSlider.wholeNumbers = false;
        }

        if (_sfxVolumeSlider != null)
        {
            _sfxVolumeSlider.minValue = 0f;
            _sfxVolumeSlider.maxValue = 1f;
            _sfxVolumeSlider.wholeNumbers = false;
        }

        if (_mouseSensitivitySlider != null)
        {
            _mouseSensitivitySlider.minValue =
                GameSettings.MinimumMouseSensitivity;

            _mouseSensitivitySlider.maxValue =
                GameSettings.MaximumMouseSensitivity;

            _mouseSensitivitySlider.wholeNumbers = false;
        }
    }

    private void AddListeners()
    {
        if (_musicVolumeSlider != null)
        {
            _musicVolumeSlider.onValueChanged.AddListener(
                OnMusicVolumeChanged
            );
        }

        if (_sfxVolumeSlider != null)
        {
            _sfxVolumeSlider.onValueChanged.AddListener(
                OnSfxVolumeChanged
            );
        }

        if (_mouseSensitivitySlider != null)
        {
            _mouseSensitivitySlider.onValueChanged.AddListener(
                OnMouseSensitivityChanged
            );
        }
    }

    private void RemoveListeners()
    {
        if (_musicVolumeSlider != null)
        {
            _musicVolumeSlider.onValueChanged.RemoveListener(
                OnMusicVolumeChanged
            );
        }

        if (_sfxVolumeSlider != null)
        {
            _sfxVolumeSlider.onValueChanged.RemoveListener(
                OnSfxVolumeChanged
            );
        }

        if (_mouseSensitivitySlider != null)
        {
            _mouseSensitivitySlider.onValueChanged.RemoveListener(
                OnMouseSensitivityChanged
            );
        }
    }

    private void ApplyCurrentSettings()
    {
        AudioManager audioManager = AudioManager.Instance;

        if (audioManager != null)
        {
            audioManager.SetMusicVolumeNormalized(
                GameSettings.MusicVolume
            );

            audioManager.SetSfxVolumeNormalized(
                GameSettings.SfxVolume
            );
        }

        if (_playerLook != null)
        {
            _playerLook.SetMouseSensitivity(
                GameSettings.MouseSensitivity
            );
        }
    }

    private void ResolvePlayerLook()
    {
        if (_playerLook != null)
        {
            return;
        }

        _playerLook = FindFirstObjectByType<PlayerLook>();
    }

    private void OnMusicVolumeChanged(float value)
    {
        GameSettings.SetMusicVolume(value);
        _hasUnsavedChanges = true;

        AudioManager audioManager = AudioManager.Instance;

        if (audioManager != null)
        {
            audioManager.SetMusicVolumeNormalized(value);
        }
    }

    private void OnSfxVolumeChanged(float value)
    {
        GameSettings.SetSfxVolume(value);
        _hasUnsavedChanges = true;

        AudioManager audioManager = AudioManager.Instance;

        if (audioManager != null)
        {
            audioManager.SetSfxVolumeNormalized(value);
        }
    }

    private void OnMouseSensitivityChanged(float value)
    {
        GameSettings.SetMouseSensitivity(value);
        _hasUnsavedChanges = true;

        if (_playerLook != null)
        {
            _playerLook.SetMouseSensitivity(value);
        }
    }

    private void SaveIfNeeded()
    {
        if (!_hasUnsavedChanges)
        {
            return;
        }

        GameSettings.Save();
        _hasUnsavedChanges = false;
    }

    private void OnApplicationPause(bool isPaused)
    {
        if (isPaused)
        {
            SaveIfNeeded();
        }
    }

    private void OnApplicationQuit()
    {
        SaveIfNeeded();
    }
}
