using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] private float _moveSpeed = 5f;
    [SerializeField] private float _kneelMoveSpeed = 2.2f;
    [SerializeField] private float _gravity = -9.81f;
    [SerializeField] private bool _lockMovementWhileKneeling = false;

    [Header("Camera Kneel Settings")]
    [SerializeField] private Transform _cameraHolder;
    [SerializeField] private float _kneelHeightOffset = -0.65f; // Độ hạ thấp trục Y so với vị trí đứng ban đầu của CameraHolder
    [SerializeField] private float _kneelTransitionSpeed = 10f; // Tốc độ hạ/nâng camera mượt mà

    [Header("Kneel Input Settings")]
    [SerializeField] private bool _enableShiftInput = true;
    [SerializeField] private bool _holdShiftToKneel = false; // false = bấm Shift bật/tắt; true = giữ Shift để quỳ

    private CharacterController _controller;
    private Vector2 _moveInput;
    private float _verticalVelocity;
    private Vector3 _standingCameraLocalPos;
    private bool _hasCameraHolder;

    private bool _canMove = true;
    private bool _isKneeling = false;

    public bool IsKneeling => _isKneeling;

    private void Awake()
    {
        _controller = GetComponent<CharacterController>();

        if (_cameraHolder == null)
        {
            Transform foundHolder = transform.Find("CameraHolder");
            if (foundHolder != null)
            {
                _cameraHolder = foundHolder;
            }
            else
            {
                Camera cam = GetComponentInChildren<Camera>();
                if (cam != null && cam.transform.parent != null)
                {
                    _cameraHolder = cam.transform.parent;
                }
            }
        }

        if (_cameraHolder != null)
        {
            _standingCameraLocalPos = _cameraHolder.localPosition;
            _hasCameraHolder = true;
        }
    }

    public void SetMoveInput(Vector2 input)
    {
        _moveInput = input;
    }

    // Hàm Bật/Tắt di chuyển từ UI / Inspect / Hội thoại
    public void SetCanMove(bool canMove)
    {
        _canMove = canMove;
        if (!_canMove)
        {
            _moveInput = Vector2.zero;
        }
    }

    // Bật/tắt trạng thái quỳ (hạ/nâng CameraHolder) từ code hoặc phím Shift
    public void SetKneeling(bool isKneeling)
    {
        _isKneeling = isKneeling;

        if (_isKneeling && _lockMovementWhileKneeling)
        {
            _moveInput = Vector2.zero;
        }
    }

    private void Update()
    {
        if (SceneLoader.IsLoading) return;
        HandleKneelInput();
        UpdateCameraHolderHeight();
        ApplyGravity();

        Vector3 move = Vector3.zero;
        bool canActivelyMove = _canMove && !(_isKneeling && _lockMovementWhileKneeling);

        if (canActivelyMove)
        {
            Vector2 clampedInput = Vector2.ClampMagnitude(_moveInput, 1f);
            float activeSpeed = _isKneeling ? _kneelMoveSpeed : _moveSpeed;

            move = (transform.right * clampedInput.x + transform.forward * clampedInput.y) * activeSpeed;
        }

        move.y = _verticalVelocity;
        _controller.Move(move * Time.deltaTime);
    }

    private void HandleKneelInput()
    {
        if (!_enableShiftInput || !_canMove || Keyboard.current == null) return;

        var leftShift = Keyboard.current.leftShiftKey;
        var rightShift = Keyboard.current.rightShiftKey;

        if (_holdShiftToKneel)
        {
            bool isHolding = (leftShift != null && leftShift.isPressed) ||
                             (rightShift != null && rightShift.isPressed);
            if (isHolding != _isKneeling)
            {
                SetKneeling(isHolding);
            }
        }
        else
        {
            bool pressedThisFrame = (leftShift != null && leftShift.wasPressedThisFrame) ||
                                    (rightShift != null && rightShift.wasPressedThisFrame);
            if (pressedThisFrame)
            {
                SetKneeling(!_isKneeling);
            }
        }
    }

    private void UpdateCameraHolderHeight()
    {
        if (!_hasCameraHolder || _cameraHolder == null) return;

        Vector3 targetLocalPos = _standingCameraLocalPos;
        if (_isKneeling)
        {
            targetLocalPos.y += _kneelHeightOffset;
        }

        float lerpFactor = 1f - Mathf.Exp(-_kneelTransitionSpeed * Time.deltaTime);
        _cameraHolder.localPosition = Vector3.Lerp(_cameraHolder.localPosition, targetLocalPos, lerpFactor);
    }

    private void ApplyGravity()
    {
        if (_controller.isGrounded)
        {
            _verticalVelocity = -2f;
        }
        else
        {
            _verticalVelocity += _gravity * Time.deltaTime;
        }
    }
}