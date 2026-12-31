using SojaExiles;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class PlayerInputHandler : MonoBehaviour
{
    [SerializeField] private PlayerMovement _movement;
    [SerializeField] private PlayerInteraction _interaction;
    [SerializeField] private PlayerLook _playerLook;
    [SerializeField] private NotebookHubUI _notebookHub; // Đổi sang NotebookHubUI

    private PlayerInputActions _input;
    private bool _isInterrogating;
    private bool _isTalkingToNPC = false;
    private bool _wasTypingInInputField;

    public bool IsInteractingOrUILocked =>
        SceneLoader.IsLoading || _isInterrogating || IsTypingInInputField();

    private void Awake()
    {
        _input = new PlayerInputActions();
    }

    private void Update()
    {
        TMP_InputField focusedInputField = GetFocusedInputField();
        bool isTyping = focusedInputField != null;

        if (isTyping)
        {
            HandlePointerClickOutsideInputField(focusedInputField);
            isTyping = focusedInputField.isFocused;
        }

        if (isTyping && !_wasTypingInInputField)
        {
            if (_movement != null)
                _movement.SetMoveInput(Vector2.zero);

            if (_playerLook != null)
                _playerLook.SetLookInput(Vector2.zero);
        }

        _wasTypingInInputField = isTyping;
    }

    private void OnEnable()
    {
        _input.Enable();

        _input.Player.Move.performed += OnMove;
        _input.Player.Move.canceled += OnMove;

        _input.Player.Look.performed += OnLook;
        _input.Player.Look.canceled += OnLook;

        _input.Player.Interact.performed += OnInteract;

        _input.Player.ToggleCursor.performed += OnCursorPressed;
        _input.Player.ToggleCursor.canceled += OnCursorReleased;

        _input.Player.ToggleNotebook.performed += OnToggleNotebook;
    }

    private void OnDisable()
    {
        _input.Player.Move.performed -= OnMove;
        _input.Player.Move.canceled -= OnMove;

        _input.Player.Look.performed -= OnLook;
        _input.Player.Look.canceled -= OnLook;

        _input.Player.Interact.performed -= OnInteract;

        _input.Player.ToggleCursor.performed -= OnCursorPressed;
        _input.Player.ToggleCursor.canceled -= OnCursorReleased;

        _input.Player.ToggleNotebook.performed -= OnToggleNotebook;

        _input.Disable();

        if (_playerLook != null)
            _playerLook.SetLookInput(Vector2.zero);
    }

    public void SetInterrogating(bool isInterrogating)
    {
        _isInterrogating = isInterrogating;
        _isTalkingToNPC = isInterrogating;

        // 1. Quản lý di chuyển của Player (Dùng _movement đúng với khai báo)
        if (_movement != null)
        {
            _movement.SetCanMove(!isInterrogating);
            if (isInterrogating)
            {
                // Triệt tiêu ngay lập tức hướng di chuyển cũ nếu đang bấm WASD lúc kích hoạt thoại
                _movement.SetMoveInput(Vector2.zero);
            }
        }

        // 2. Quản lý xoay camera & con trỏ chuột
        if (_playerLook != null)
        {
            // Mở khóa chuột để click UI khi isInterrogating = true
            _playerLook.SetCursorLocked(!isInterrogating);

            if (isInterrogating)
            {
                // Cố định góc nhìn camera, tránh xoay khi di chuột vào UI
                _playerLook.SetLookInput(Vector2.zero);
            }
        }
    }

    private void OnMove(InputAction.CallbackContext context)
    {
        if (IsInteractingOrUILocked) return;
        if (_movement != null) _movement.SetMoveInput(context.ReadValue<Vector2>());
    }

    private void OnLook(InputAction.CallbackContext context)
    {
        if (IsInteractingOrUILocked)
        {
            if (_playerLook != null) _playerLook.SetLookInput(Vector2.zero);
            return;
        }
        if (_playerLook != null) _playerLook.SetLookInput(context.ReadValue<Vector2>());
    }

    private void OnInteract(InputAction.CallbackContext context)
    {
        if (IsInteractingOrUILocked) return;
        if (_interaction != null) _interaction.TryInteract();
    }

    private void OnCursorPressed(InputAction.CallbackContext context)
    {
        if (IsInteractingOrUILocked) return;
        if (_playerLook != null) _playerLook.SetCursorLocked(false);
    }

    private void OnCursorReleased(InputAction.CallbackContext context)
    {
        if (IsInteractingOrUILocked) return;
        if (_playerLook != null) _playerLook.SetCursorLocked(true);
    }

    private void OnToggleNotebook(InputAction.CallbackContext context)
    {
        if (SceneLoader.IsLoading || IsTypingInInputField()) return;
        if (_notebookHub == null) return;

        // UI khác đang khóa Player thì không cho mở Notebook.
        // Khi chính Notebook đang mở, Q vẫn được dùng để quay lại màn Choose.
        if (_isInterrogating && !_notebookHub.IsOpen)
            return;

        if (!_notebookHub.IsOpen)
        {
            _notebookHub.OpenHub();
        }
        else if (_notebookHub.IsSubPanelOpen)
        {
            _notebookHub.ReturnToChoose();
        }
    }

    private bool IsTypingInInputField()
    {
        return GetFocusedInputField() != null;
    }

    private TMP_InputField GetFocusedInputField()
    {
        if (EventSystem.current == null)
            return null;

        GameObject selectedObject = EventSystem.current.currentSelectedGameObject;
        if (selectedObject == null)
            return null;

        TMP_InputField inputField = selectedObject.GetComponentInParent<TMP_InputField>();
        return inputField != null && inputField.isFocused ? inputField : null;
    }

    private void HandlePointerClickOutsideInputField(TMP_InputField inputField)
    {
        if (inputField == null || Mouse.current == null ||
            !Mouse.current.leftButton.wasPressedThisFrame)
        {
            return;
        }

        RectTransform inputRect = inputField.transform as RectTransform;
        if (inputRect == null)
            return;

        Camera eventCamera = null;
        Canvas canvas = inputField.GetComponentInParent<Canvas>();
        if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
        {
            eventCamera = canvas.worldCamera;
        }

        Vector2 pointerPosition = Mouse.current.position.ReadValue();
        if (RectTransformUtility.RectangleContainsScreenPoint(
                inputRect,
                pointerPosition,
                eventCamera))
        {
            return;
        }

        inputField.DeactivateInputField();

        if (EventSystem.current != null)
        {
            GameObject selectedObject = EventSystem.current.currentSelectedGameObject;
            if (selectedObject != null &&
                selectedObject.GetComponentInParent<TMP_InputField>() == inputField)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }
    }
}
