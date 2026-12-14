using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class ContainerEvidenceObject : Interactable
{
    [Header("Lock Settings")]
    [SerializeField] private bool _isLocked = false;
    [SerializeField] private string _requiredKeyId = "ChestKey_01";
    [SerializeField] private DialogueDatabase _lockedDialogue;

    [Header("Container Configuration")]
    [SerializeField] private KeywordData _boxKeywordData;
    [SerializeField] private DialogueDatabase _boxDialogueDatabase;

    [Header("Inspect Settings")]
    [SerializeField] private float _moveDuration = GameConstants.DEFAULT_MOVE_DURATION;
    [SerializeField] private float _distanceFromCamera = GameConstants.DEFAULT_CAMERA_DISTANCE;
    [SerializeField] private float _rotateSensitivity = 5f;
    [SerializeField] private bool _showChildItemsImmediatelyWhenInspected = true;

    [Header("References")]
    [SerializeField] private PlayerLook _playerLook;

    private bool _isInteracted;
    private bool _isUnlocked;
    private Collider _collider;
    private Camera _mainCamera;
    private readonly List<EvidenceObject> _childItems = new List<EvidenceObject>();
    private PlayerInputHandler _playerInputHandler;

    private void Awake()
    {
        _collider = GetComponent<Collider>();
        _mainCamera = Camera.main;

        if (_playerLook == null)
        {
            _playerLook = FindFirstObjectByType<PlayerLook>();
        }

        CacheChildItems();
        _playerInputHandler = FindFirstObjectByType<PlayerInputHandler>();
    }

    public override void Interact()
    {
        if (_isInteracted) return;

        // 1. Kiểm tra khóa (nếu rương/hộp cần chìa khóa)
        if (_isLocked && !_isUnlocked)
        {
            if (KeyManager.Instance != null && KeyManager.Instance.HasKey(_requiredKeyId))
            {
                _isUnlocked = true;
                Debug.Log($"<color=green>[Container]</color> Đã mở khóa hộp bằng chìa: {_requiredKeyId}");
            }
            else
            {
                if (_lockedDialogue != null && DialogueManager.Instance != null)
                {
                    DialogueManager.Instance.StartDialogue(_lockedDialogue);
                }
                else
                {
                    Debug.Log($"<color=yellow>[Container]</color> Hộp đang bị khóa! Cần chìa khóa: {_requiredKeyId}");
                }
                return;
            }
        }

        _isInteracted = true;
        InteractPromptUI.Instance?.Hide();

        if (_collider != null)
        {
            _collider.enabled = false;
        }

        StartCoroutine(InspectContainerRoutine());
    }

    private IEnumerator InspectContainerRoutine()
    {
        if (_mainCamera == null)
        {
            _mainCamera = Camera.main;
        }

        Transform mainCamTransform = _mainCamera.transform;

        // 2. Khóa xoay camera, mở con trỏ chuột tự do và ẩn prompt E
        InteractPromptUI.Instance?.Hide();
        if (_playerLook != null)
        {
            _playerLook.SetCanLook(false);
            _playerLook.SetCursorLocked(false);
            _playerLook.ResetPitchSmooth(_moveDuration);
        }

        // Phát hội thoại/suy nghĩ mở hộp
        if (_boxDialogueDatabase != null && DialogueManager.Instance != null)
        {
            DialogueManager.Instance.StartDialogue(_boxDialogueDatabase);
        }

        Vector3 centerOffset = GetLocalCenterOffset();

        // GIAI ĐOẠN 1: Hộp bay mượt mà ra trước mặt camera
        float elapsedTime = 0f;
        while (elapsedTime < _moveDuration)
        {
            if (mainCamTransform == null) yield break;

            elapsedTime += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsedTime / _moveDuration));

            Vector3 targetCenterPos = mainCamTransform.position + mainCamTransform.forward * _distanceFromCamera;
            Vector3 targetPivotPos = targetCenterPos - transform.TransformVector(centerOffset);

            transform.position = Vector3.Lerp(transform.position, targetPivotPos, t);
            yield return null;
        }

        // Mở khóa keyword của chiếc hộp
        if (_boxKeywordData != null && KeywordManager.Instance != null)
        {
            KeywordManager.Instance.UnlockKeyword(_boxKeywordData);
        }

        // Bật sẵn đồ vật con ngay khi hộp lên (nếu cấu hình bật sẵn)
        if (_showChildItemsImmediatelyWhenInspected)
        {
            SetChildItemsActive(true);
        }

        // GIAI ĐOẠN 2: Vòng lặp khi hộp đang ở trước mặt camera
        bool isInspecting = true;
        while (isInspecting)
        {
            if (mainCamTransform == null) yield break;
            bool gameplayInputBlocked = IsGameplayInputBlocked();

            if (!gameplayInputBlocked && Mouse.current != null)
            {
                // Click chuột trái: Ưu tiên nhặt vật phẩm con qua CollectItem(), hoặc mở nắp hộp
                if (Mouse.current.leftButton.wasPressedThisFrame)
                {
                    TryClickInteraction();

                    // Chờ 1 frame để Unity hoàn tất Destroy() nếu vừa nhặt trúng món đồ con
                    yield return null;

                    if (GetRemainingItemCount() == 0)
                    {
                        isInspecting = false;
                        break;
                    }
                }

                // Giữ chuột phải: Xoay hộp quan sát các góc độ
                if (Mouse.current.rightButton.isPressed)
                {
                    Vector2 mouseDelta = Mouse.current.delta.ReadValue();
                    float rotX = mouseDelta.x * _rotateSensitivity;
                    float rotY = mouseDelta.y * _rotateSensitivity;

                    transform.Rotate(mainCamTransform.up, -rotX, Space.World);
                    transform.Rotate(mainCamTransform.right, rotY, Space.World);
                }
            }

            // Bấm phím E hoặc Space: Chỉ cho phép thoát nếu đã thu thập hết toàn bộ đồ con
            if (!gameplayInputBlocked && Keyboard.current != null)
            {
                bool isSpacePressed = Keyboard.current.spaceKey.wasPressedThisFrame;
                bool isEPressed = Keyboard.current.eKey.wasPressedThisFrame;

                if (isSpacePressed || isEPressed)
                {
                    if (GetRemainingItemCount() == 0)
                    {
                        isInspecting = false;
                    }
                    else if (ThinkingFeatureUI.Instance != null)
                    {
                        ThinkingFeatureUI.Instance.ShowThinking("Vẫn còn vật phẩm bên trong hộp chưa thu thập...");
                    }
                    else
                    {
                        Debug.Log("[Container] Vẫn còn vật phẩm bên trong hộp chưa thu thập hết.");
                    }
                }
            }

            // Giữ vị trí hộp cố định trước mặt camera trong lúc soi
            Vector3 targetCenterPos = mainCamTransform.position + mainCamTransform.forward * _distanceFromCamera;
            transform.position = targetCenterPos - transform.TransformVector(centerOffset);

            yield return null;
        }

        // GIAI ĐOẠN 3: Đã tương tác & nhặt hết đồ -> Khôi phục điều khiển và xóa hộp
        if (_playerLook != null)
        {
            _playerLook.SetCursorLocked(true);
            _playerLook.SetCanLook(true);
        }

        Debug.Log($"[ContainerEvidenceObject] Đã thu thập hết đồ, hộp biến mất: {gameObject.name}");
        Destroy(gameObject);
    }

    private void TryClickInteraction()
    {
        if (_mainCamera == null) _mainCamera = Camera.main;
        if (_mainCamera == null || Mouse.current == null) return;

        Vector2 mousePos = Mouse.current.position.ReadValue();
        Ray ray = _mainCamera.ScreenPointToRay(mousePos);

        Debug.DrawRay(ray.origin, ray.direction * 50f, Color.green, 2f);

        if (Physics.Raycast(ray, out RaycastHit hit, 100f, ~0, QueryTriggerInteraction.Collide))
        {
            Debug.Log($"[Container Raycast] Hit: {hit.collider.name}");

            // 1. Ưu tiên click trúng vật phẩm bên trong hộp -> Nhặt luôn qua CollectItem()
            EvidenceObject item = hit.collider.GetComponentInParent<EvidenceObject>();
            if (item != null && item.gameObject != gameObject)
            {
                item.CollectItem();
                return;
            }

            // 2. Nếu click trúng nắp hộp (shelfbox_2) hoặc FlapDoorInteractable -> Mở nắp và bật đồ con
            FlapDoorInteractable flapDoor = hit.collider.GetComponentInParent<FlapDoorInteractable>();
            bool isLidHit = hit.collider.gameObject.name.Contains("shelfbox_2") || flapDoor != null;

            if (isLidHit)
            {
                if (flapDoor != null)
                {
                    flapDoor.Interact();
                }
                else
                {
                    Interactable lidInteractable = hit.collider.GetComponentInParent<Interactable>();
                    if (lidInteractable != null && lidInteractable != this)
                    {
                        lidInteractable.Interact();
                    }
                }

                SetChildItemsActive(true);
            }
        }
    }

    private void CacheChildItems()
    {
        _childItems.Clear();
        EvidenceObject[] foundItems = GetComponentsInChildren<EvidenceObject>(true);
        foreach (EvidenceObject item in foundItems)
        {
            if (item != null && item.gameObject != gameObject)
            {
                _childItems.Add(item);
            }
        }
    }

    private int GetRemainingItemCount()
    {
        int count = 0;
        for (int i = _childItems.Count - 1; i >= 0; i--)
        {
            EvidenceObject item = _childItems[i];
            if (item == null || item.gameObject == null)
            {
                _childItems.RemoveAt(i);
            }
            else
            {
                count++;
            }
        }
        return count;
    }

    private void SetChildItemsActive(bool isActive)
    {
        for (int i = _childItems.Count - 1; i >= 0; i--)
        {
            EvidenceObject item = _childItems[i];
            if (item == null || item.gameObject == null)
            {
                _childItems.RemoveAt(i);
                continue;
            }

            item.gameObject.SetActive(isActive);
        }
    }

    private Vector3 GetLocalCenterOffset()
    {
        Renderer objectRenderer = GetComponentInChildren<Renderer>();
        if (objectRenderer != null)
        {
            return transform.InverseTransformPoint(objectRenderer.bounds.center);
        }

        if (_collider != null)
        {
            return transform.InverseTransformPoint(_collider.bounds.center);
        }

        return Vector3.zero;
    }
    private bool IsGameplayInputBlocked()
    {
        if (_playerInputHandler == null)
        {
            _playerInputHandler = Object.FindFirstObjectByType<PlayerInputHandler>();
        }

        return _playerInputHandler != null &&
               _playerInputHandler.IsInteractingOrUILocked;
    }
}
