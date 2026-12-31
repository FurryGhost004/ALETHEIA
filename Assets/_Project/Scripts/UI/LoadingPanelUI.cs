using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Canvas))]
public sealed class LoadingPanelUI : MonoBehaviour
{
    [SerializeField] private TMP_Text _loadingText;
    [SerializeField] private Image _fill;
    [SerializeField] private TMP_Text _progressText;
    [SerializeField] private TMP_Text _tipText;

    private static readonly string[] Tips =
    {
        "Every detail could be a clue.",
        "Press Q to open your notebook.",
        "Compare testimonies carefully.",
        "Examine your evidence before drawing conclusions.",
        "Not everyone is telling the truth."
    };

    private int _tipIndex = -1;
    private float _elapsed;
    private readonly System.Random _random = new System.Random();
    private CanvasGroup _opacity;
    private float _targetProgress;
    private float _displayedProgress;

    public bool ProgressComplete => _displayedProgress >= 1f;

    public void Show(string message)
    {
        gameObject.SetActive(true);
        if (_opacity == null && !TryGetComponent(out _opacity))
            _opacity = gameObject.AddComponent<CanvasGroup>();
        _opacity.alpha = 0f;
        Canvas canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue;
        _loadingText.text = message;
        _targetProgress = _displayedProgress = 0f;
        DrawProgress();
        _elapsed = 0f;
        NextTip();
        _tipText.alpha = 1f;
    }

    public IEnumerator Fade(float from, float to, float duration)
    {
        double start = Time.realtimeSinceStartupAsDouble;
        float fraction;
        do
        {
            fraction = (float)((Time.realtimeSinceStartupAsDouble - start) / duration);
            _opacity.alpha = Mathf.Lerp(from, to, fraction);
            if (fraction < 1f) yield return null;
        } while (fraction < 1f);
    }

    public void SetProgressTarget(float progress)
    {
        _targetProgress = Mathf.Max(_targetProgress, Mathf.Clamp01(progress));
    }

    private void DrawProgress()
    {
        _fill.fillAmount = _displayedProgress;
        _progressText.SetText("{0}%", Mathf.FloorToInt(_displayedProgress * 100f));
    }

    public void ShowError()
    {
        _loadingText.text = "Unable to complete loading.";
    }

    private void NextTip()
    {
        _tipIndex = _tipIndex < 0 ? _random.Next(Tips.Length)
            : (_tipIndex + _random.Next(1, Tips.Length)) % Tips.Length;
        _tipText.text = Tips[_tipIndex];
    }

    private void Update()
    {
        if (_displayedProgress < _targetProgress)
        {
            // Cap the visual step so the first frame after a stall does not jump to 90%.
            _displayedProgress = Mathf.MoveTowards(_displayedProgress, _targetProgress,
                Mathf.Min(Time.unscaledDeltaTime, 0.05f));
            DrawProgress();
        }
        _elapsed += Time.unscaledDeltaTime;
        if (_elapsed >= 4f)
        {
            _elapsed %= 4f;
            NextTip();
        }
        _tipText.alpha = Mathf.Clamp01(Mathf.Min(_elapsed, 4f - _elapsed) / 0.25f);
    }
}
