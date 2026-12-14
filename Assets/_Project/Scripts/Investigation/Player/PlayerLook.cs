using System.Collections;
using UnityEngine;

public class PlayerLook : MonoBehaviour
{
    [SerializeField] private Transform _cameraHolder;
    [SerializeField] private float _mouseSensitivity =
        GameSettings.DefaultMouseSensitivity;

    private float _pitch;
    private Vector2 _lookInput;
    private bool _isCursorLocked = true;
    private bool _canLook = true;
    private Coroutine _resetPitchCoroutine;

    private void Awake()
    {
        SetMouseSensitivity(GameSettings.MouseSensitivity);
    }

    private void Start()
    {
        SetCursorState(true);
    }

    public void SetMouseSensitivity(float sensitivity)
    {
        _mouseSensitivity = Mathf.Clamp(
            sensitivity,
            GameSettings.MinimumMouseSensitivity,
            GameSettings.MaximumMouseSensitivity
        );
    }

    private void Update()
    {
        if (!_isCursorLocked || !_canLook || _cameraHolder == null)
        {
            return;
        }

        float mouseX = _lookInput.x * _mouseSensitivity * Time.deltaTime;
        float mouseY = _lookInput.y * _mouseSensitivity * Time.deltaTime;

        _pitch -= mouseY;
        _pitch = Mathf.Clamp(_pitch, -80f, 80f);

        _cameraHolder.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        transform.Rotate(Vector3.up * mouseX);
    }

    public void SetLookInput(Vector2 input)
    {
        _lookInput = input;
    }

    public void SetCanLook(bool canLook)
    {
        _canLook = canLook;
        if (!_canLook)
        {
            _lookInput = Vector2.zero;
        }
    }

    public void SetCursorLocked(bool isLocked)
    {
        _isCursorLocked = isLocked;

        Cursor.lockState = isLocked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !isLocked;
    }

    private void SetCursorState(bool isLocked)
    {
        _isCursorLocked = isLocked;

        Cursor.lockState = isLocked
            ? CursorLockMode.Locked
            : CursorLockMode.None;

        Cursor.visible = !isLocked;
    }

    public void ResetPitchSmooth(float duration)
    {
        if (_resetPitchCoroutine != null)
        {
            StopCoroutine(_resetPitchCoroutine);
        }
        _resetPitchCoroutine = StartCoroutine(ResetPitchRoutine(duration));
    }

    private IEnumerator ResetPitchRoutine(float duration)
    {
        float startPitch = _pitch;
        float elapsedTime = 0f;

        while (elapsedTime < duration)
        {
            elapsedTime += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsedTime / duration);

            _pitch = Mathf.Lerp(startPitch, 0f, t);
            _cameraHolder.localRotation = Quaternion.Euler(_pitch, 0f, 0f);

            yield return null;
        }

        _pitch = 0f;
        _cameraHolder.localRotation = Quaternion.Euler(0f, 0f, 0f);
    }
}
