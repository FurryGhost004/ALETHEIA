using UnityEngine;

public static class GameSettings
{
    private const string MusicVolumeKey =
        "ALETHEIA.Settings.MusicVolume";

    private const string SfxVolumeKey =
        "ALETHEIA.Settings.SfxVolume";

    private const string MouseSensitivityKey =
        "ALETHEIA.Settings.MouseSensitivity";

    public const float DefaultMusicVolume = 1f;
    public const float DefaultSfxVolume = 1f;
    public const float DefaultMouseSensitivity = 30f;
    public const float MinimumMouseSensitivity = 5f;
    public const float MaximumMouseSensitivity = 100f;

    public static float MusicVolume
    {
        get
        {
            return Mathf.Clamp01(
                PlayerPrefs.GetFloat(
                    MusicVolumeKey,
                    DefaultMusicVolume
                )
            );
        }
    }

    public static float SfxVolume
    {
        get
        {
            return Mathf.Clamp01(
                PlayerPrefs.GetFloat(
                    SfxVolumeKey,
                    DefaultSfxVolume
                )
            );
        }
    }

    public static float MouseSensitivity
    {
        get
        {
            return Mathf.Clamp(
                PlayerPrefs.GetFloat(
                    MouseSensitivityKey,
                    DefaultMouseSensitivity
                ),
                MinimumMouseSensitivity,
                MaximumMouseSensitivity
            );
        }
    }

    public static void SetMusicVolume(float value)
    {
        PlayerPrefs.SetFloat(
            MusicVolumeKey,
            Mathf.Clamp01(value)
        );
    }

    public static void SetSfxVolume(float value)
    {
        PlayerPrefs.SetFloat(
            SfxVolumeKey,
            Mathf.Clamp01(value)
        );
    }

    public static void SetMouseSensitivity(float value)
    {
        PlayerPrefs.SetFloat(
            MouseSensitivityKey,
            Mathf.Clamp(
                value,
                MinimumMouseSensitivity,
                MaximumMouseSensitivity
            )
        );
    }

    public static void Save()
    {
        PlayerPrefs.Save();
    }
}
