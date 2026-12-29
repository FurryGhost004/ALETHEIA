using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class TimeUI : MonoBehaviour
{
    [Header("Text Display")]
    [SerializeField] private TextMeshProUGUI _txtDay;
    [SerializeField] private TextMeshProUGUI _txtTime;

    [Header("Day +1 Popup Animation")]
    [SerializeField] private TextMeshProUGUI _txtDayPlus; // Đặt ngay kế bên _txtDay
    [SerializeField] private float _plusMoveUpDistance = 24f;
    [SerializeField] private float _plusAnimDuration = 0.85f;

    [Header("Clock Hands Animation (Optional)")]
    [SerializeField] private RectTransform _hourHand;
    [SerializeField] private RectTransform _minuteHand;
    [SerializeField] private float _clockAnimDuration = 0.55f;

    [Header("Button")]
    [SerializeField] private Button _btnNextDay;

    private Coroutine _plusRoutine;
    private Coroutine _clockRoutine;
    private Vector2 _plusOriginPos;
    private bool _hasCachedPlusOrigin;

    private void Awake()
    {
        CachePlusOrigin();
        HidePlusImmediate();

        if (_btnNextDay != null)
        {
            _btnNextDay.onClick.AddListener(GoToNextDay);
        }
    }

    private void OnEnable()
    {
        if (TimeManager.Instance != null)
        {
            TimeManager.Instance.OnTimeChanged += UpdateTimeDisplay;
            TimeManager.Instance.OnDayAdvanced += HandleDayAdvanced;

            UpdateTimeDisplay(
                TimeManager.Instance.CurrentDay,
                TimeManager.Instance.CurrentHour,
                TimeManager.Instance.CurrentMinute
            );
        }
    }

    private void OnDisable()
    {
        if (TimeManager.Instance != null)
        {
            TimeManager.Instance.OnTimeChanged -= UpdateTimeDisplay;
            TimeManager.Instance.OnDayAdvanced -= HandleDayAdvanced;
        }
    }

    private void OnDestroy()
    {
        if (_btnNextDay != null)
        {
            _btnNextDay.onClick.RemoveListener(GoToNextDay);
        }
    }

    public void GoToNextDay()
    {
        if (TimeManager.Instance == null) return;

        int fromHour = TimeManager.Instance.CurrentHour;
        int fromMinute = TimeManager.Instance.CurrentMinute;

        TimeManager.Instance.AdvanceToNextDay();

        // Chạy hiệu ứng trừ/quay đồng hồ ngược về giờ bắt đầu của ngày mới
        StartClockResetAnimation(
            fromHour,
            fromMinute,
            TimeManager.Instance.CurrentHour,
            TimeManager.Instance.CurrentMinute
        );
    }

    private void HandleDayAdvanced(int newDay)
    {
        PlayDayPlusAnimation(1);
    }

    private void UpdateTimeDisplay(int day, int hour, int minute)
    {
        if (_txtDay != null)
        {
            _txtDay.text = $"DAY {day}";
        }

        if (_txtTime != null)
        {
            _txtTime.text = $"{hour:D2}:{minute:D2}";
        }

        if (_clockRoutine == null)
        {
            ApplyHandsRotation(hour, minute);
        }
    }

    public void PlayDayPlusAnimation(int deltaDay = 1)
    {
        if (_txtDayPlus == null) return;

        CachePlusOrigin();

        if (_plusRoutine != null)
        {
            StopCoroutine(_plusRoutine);
        }

        _plusRoutine = StartCoroutine(DayPlusRoutine(deltaDay));
    }

    private IEnumerator DayPlusRoutine(int deltaDay)
    {
        RectTransform rt = _txtDayPlus.rectTransform;
        _txtDayPlus.text = deltaDay >= 0 ? $"+{deltaDay}" : deltaDay.ToString();
        _txtDayPlus.gameObject.SetActive(true);

        Color baseColor = _txtDayPlus.color;
        baseColor.a = 1f;
        _txtDayPlus.color = baseColor;
        rt.anchoredPosition = _plusOriginPos;

        Vector2 targetPos = _plusOriginPos + Vector2.up * _plusMoveUpDistance;
        float elapsed = 0f;

        while (elapsed < _plusAnimDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / _plusAnimDuration);
            float ease = 1f - Mathf.Pow(1f - t, 3f); // EaseOutCubic

            rt.anchoredPosition = Vector2.Lerp(_plusOriginPos, targetPos, ease);

            Color c = baseColor;
            c.a = 1f - Mathf.SmoothStep(0.35f, 1f, t);
            _txtDayPlus.color = c;

            yield return null;
        }

        HidePlusImmediate();
        _plusRoutine = null;
    }

    private void StartClockResetAnimation(int fromHour, int fromMinute, int toHour, int toMinute)
    {
        if (_minuteHand == null && _hourHand == null) return;

        if (_clockRoutine != null)
        {
            StopCoroutine(_clockRoutine);
        }

        _clockRoutine = StartCoroutine(ClockResetRoutine(fromHour, fromMinute, toHour, toMinute));
    }

    private IEnumerator ClockResetRoutine(int fromHour, int fromMinute, int toHour, int toMinute)
    {
        float fromMinAngle = -(fromMinute / 60f) * 360f;
        float toMinAngle = -(toMinute / 60f) * 360f;

        // Đảm bảo kim phút quay ngược chiều kim đồng hồ về vị trí bắt đầu (ví dụ :00)
        if (toMinAngle < fromMinAngle)
        {
            toMinAngle += 360f;
        }

        float fromHrAngle = -(((fromHour % 12) + fromMinute / 60f) / 12f) * 360f;
        float toHrAngle = -(((toHour % 12) + toMinute / 60f) / 12f) * 360f;

        float elapsed = 0f;
        while (elapsed < _clockAnimDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / _clockAnimDuration));

            if (_minuteHand != null)
                _minuteHand.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(fromMinAngle, toMinAngle, t));

            if (_hourHand != null)
                _hourHand.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(fromHrAngle, toHrAngle, t));

            yield return null;
        }

        ApplyHandsRotation(toHour, toMinute);
        _clockRoutine = null;
    }

    private void ApplyHandsRotation(int hour, int minute)
    {
        float minuteAngle = -(minute / 60f) * 360f;
        float hourAngle = -(((hour % 12) + minute / 60f) / 12f) * 360f;

        if (_minuteHand != null)
            _minuteHand.localEulerAngles = new Vector3(0f, 0f, minuteAngle);

        if (_hourHand != null)
            _hourHand.localEulerAngles = new Vector3(0f, 0f, hourAngle);
    }

    private void CachePlusOrigin()
    {
        if (_txtDayPlus == null || _hasCachedPlusOrigin) return;
        _plusOriginPos = _txtDayPlus.rectTransform.anchoredPosition;
        _hasCachedPlusOrigin = true;
    }

    private void HidePlusImmediate()
    {
        if (_txtDayPlus == null) return;
        Color c = _txtDayPlus.color;
        c.a = 0f;
        _txtDayPlus.color = c;
        _txtDayPlus.gameObject.SetActive(false);
    }
}