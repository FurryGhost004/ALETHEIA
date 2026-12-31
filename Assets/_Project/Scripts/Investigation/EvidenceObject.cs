using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class EvidenceObject : Interactable
{
    [Header("Evidence Configuration")]
    [SerializeField] private KeywordData _keywordData;
    [SerializeField] private DialogueDatabase _collectDialogue; // Dialogue hiển thị khi nhặt/tương tác vật phẩm
    [SerializeField] private bool _destroyOnCollected = true; // True: Soi/Xoay/Phá hủy | False: Cố định
    [Tooltip("Chỉ điền khi vật KHÔNG có Keyword Data (vd: shelfbox) hoặc 2 vật dùng chung 1 Keyword Data. Để trống thì tự lấy khóa của Keyword Data.")]
    [SerializeField] private string _evidenceId;

    // ID dùng cho Save/Load: ưu tiên _evidenceId → nếu trống thì lấy SaveKey của _keywordData
    public string EvidenceId =>
        !string.IsNullOrEmpty(_evidenceId) ? _evidenceId
        : (_keywordData != null ? _keywordData.SaveKey : null);

    [Header("Inspect Settings")]
    [SerializeField] private float _moveDuration = GameConstants.DEFAULT_MOVE_DURATION;
    [SerializeField] private float _distanceFromCamera = GameConstants.DEFAULT_CAMERA_DISTANCE;
    [SerializeField] private float _rotateSensitivity = GameConstants.DEFAULT_ROTATE_SENSITIVITY;

    [Header("References")]
    [SerializeField] private PlayerLook _playerLook;

    private bool _isInteracted;
    private bool _hasClickedHotspot; // Đánh dấu đã click trúng điểm Hotspot (vết máu) chưa
    private Collider _collider;
    private Camera _mainCamera;
    private PlayerInputHandler _playerInputHandler;

    private void Awake()
    {
        _collider = GetComponent<Collider>();

        if (_playerLook == null)
        {
            _playerLook = FindFirstObjectByType<PlayerLook>();
        }

        _mainCamera = Camera.main;
        _playerInputHandler = FindFirstObjectByType<PlayerInputHandler>();

        // Lắng nghe sự kiện từ tất cả các Hotspot con (nếu có)
        InspectionHotspot[] childHotspots = GetComponentsInChildren<InspectionHotspot>();
        foreach (var hotspot in childHotspots)
        {
            hotspot.OnHotspotClicked += HandleHotspotClicked;
        }
    }

    private void Start()
    {
        // Req 2 Load: nếu vật phẩm này đã bị destroy trong lần chơi trước → tự hủy ngay
        // (Unity hủy luôn cả object con — vd: shelfbox kéo theo shoe/knife, Duy đã xác nhận)
        string id = EvidenceId;

        if (_destroyOnCollected && string.IsNullOrEmpty(id))
        {
            Debug.LogWarning($"[EvidenceObject] '{gameObject.name}' không có Evidence Id lẫn Keyword Data → sẽ xuất hiện lại sau khi Load.", this);
            return;
        }

        if (_destroyOnCollected && SaveLoadManager.Instance != null)
        {
            SaveData saved = SaveLoadManager.Instance.CurrentSaveData;
            if (saved != null && saved.DestroyedEvidenceIds.Contains(id))
            {
                Destroy(gameObject);
            }
        }
    }

    private void OnDestroy()
    {
        InspectionHotspot[] childHotspots = GetComponentsInChildren<InspectionHotspot>();
        foreach (var hotspot in childHotspots)
        {
            hotspot.OnHotspotClicked -= HandleHotspotClicked;
        }
    }

    public override void Interact()
    {
        if (_isInteracted) return;

        // LOẠI 1: ĐỒ CỐ ĐỊNH (Giường, Ghế...)
        if (!_destroyOnCollected)
        {
            if (!IsGameplayInputBlocked())
            {
                CheckClickHotspot();
            }
            return;
        }

        // LOẠI 2: ĐỒ BỊ PHÁ HỦY (Gậy, Mảnh giấy...)
        _isInteracted = true;
        _hasClickedHotspot = false; // Reset trạng thái click hotspot

        if (_collider != null)
        {
            _collider.enabled = false;
        }

        StartCoroutine(InspectRoutine());
        if (TimeManager.Instance != null)
        {
            TimeManager.Instance.AdvanceTime();
        }
    }

    private void HandleHotspotClicked()
    {
        _hasClickedHotspot = true;
    }

    private IEnumerator InspectRoutine()
    {
        if (_mainCamera == null)
        {
            _mainCamera = Camera.main;
        }

        if (_mainCamera == null) yield break;
        Transform mainCamTransform = _mainCamera.transform;

        // 1. Khóa xoay Camera & Mở con trỏ chuột
        if (_playerLook != null)
        {
            _playerLook.SetCursorLocked(false);
            _playerLook.ResetPitchSmooth(_moveDuration);
        }

        Vector3 centerOffset = GetLocalCenterOffset();

        // GIAI ĐOẠN 1: Bay mượt mà lên trước mặt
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

        // GIAI ĐOẠN 2: Giữ chuột trái để xoay & Nhấp chuột phải để kiểm tra Hotspot
        bool isInspecting = true;
        while (isInspecting)
        {
            if (mainCamTransform == null) yield break;

            bool gameplayInputBlocked = SceneLoader.IsLoading || IsGameplayInputBlocked();

            if (!gameplayInputBlocked && Mouse.current != null)
            {
                // Giữ chuột trái để xoay đồ vật
                if (Mouse.current.leftButton.isPressed)
                {
                    Vector2 mouseDelta = Mouse.current.delta.ReadValue();
                    float rotX = mouseDelta.x * _rotateSensitivity;
                    float rotY = mouseDelta.y * _rotateSensitivity;

                    transform.Rotate(mainCamTransform.up, -rotX, Space.World);
                    transform.Rotate(mainCamTransform.right, rotY, Space.World);
                }

                // Nhấp chuột phải để tương tác / kiểm tra Hotspot
                if (Mouse.current.rightButton.wasPressedThisFrame)
                {
                    CheckClickHotspot();
                }
            }

            Vector3 targetCenterPos = mainCamTransform.position + mainCamTransform.forward * _distanceFromCamera;
            transform.position = targetCenterPos - transform.TransformVector(centerOffset);

            // Bấm Space / E để thoát
            if (!gameplayInputBlocked && Keyboard.current != null)
            {
                bool isSpacePressed = Keyboard.current.spaceKey.wasPressedThisFrame;
                bool isEPressed = Keyboard.current.eKey.wasPressedThisFrame;

                if (isSpacePressed || isEPressed)
                {
                    // Chỉ cho phép kết thúc/xóa đồ NẾU ĐÃ CLICK VÀO HOTSPOT ÍT NHẤT 1 LẦN
                    if (_hasClickedHotspot)
                    {
                        isInspecting = false;
                    }
                    else
                    {
                        // Nhắc nhở người chơi phải tìm đúng vị trí
                        if (ThinkingFeatureUI.Instance != null)
                        {
                            ThinkingFeatureUI.Instance.ShowThinking("Cần kiểm tra kỹ vật thể này trước khi cất đi...");
                        }
                    }
                }
            }

            yield return null;
        }

        // GIAI ĐOẠN 3: Thu thập Keyword & Phá hủy vật thể
        if (_playerLook != null)
        {
            _playerLook.SetCursorLocked(true);
        }

        if (_keywordData != null && KeywordManager.Instance != null)
        {
            KeywordManager.Instance.UnlockKeyword(_keywordData);
        }

        Debug.Log($"{GameConstants.LOG_EVIDENCE_COLLECTED}{gameObject.name}");
        if (SaveLoadManager.Instance != null) SaveLoadManager.Instance.NotifyEvidenceDestroyed(EvidenceId);
        Destroy(gameObject);
    }

    private void CheckClickHotspot()
    {
        if (_mainCamera == null) _mainCamera = Camera.main;
        if (_mainCamera == null || Mouse.current == null) return;

        Vector2 mousePos = Mouse.current.position.ReadValue();
        Ray ray = _mainCamera.ScreenPointToRay(mousePos);

        Debug.DrawRay(ray.origin, ray.direction * 10f, Color.red, 2f);

        if (Physics.Raycast(ray, out RaycastHit hit, 100f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
        {
            InspectionHotspot hotspot = hit.collider.GetComponentInParent<InspectionHotspot>();
            if (hotspot != null)
            {
                hotspot.OnDiscovered();
            }
            else
            {
                Debug.Log($"[Inspect] Click trúng: '{hit.collider.name}' nhưng GameObject này KHÔNG CÓ script InspectionHotspot.");
            }
        }
        else
        {
            Debug.Log("[Inspect] Raycast không bắn trúng bất kỳ Collider nào trên màn hình.");
        }
    }

    public void CollectItem()
    {
        // 1. Kích hoạt Dialogue thông tin khi nhặt vật phẩm (nếu có cấu hình)
        if (_collectDialogue != null && DialogueManager.Instance != null)
        {
            DialogueManager.Instance.StartDialogue(_collectDialogue);
        }
        else
        {
            InspectionHotspot hotspot = GetComponentInChildren<InspectionHotspot>();
            if (hotspot != null)
            {
                hotspot.OnDiscovered();
            }
        }

        // 2. Mở khóa Keyword tương ứng
        if (_keywordData != null && KeywordManager.Instance != null)
        {
            KeywordManager.Instance.UnlockKeyword(_keywordData);
        }

        // 3. Log và xóa vật phẩm khỏi hộp
        Debug.Log($"{GameConstants.LOG_EVIDENCE_COLLECTED}{gameObject.name}");
        if (SaveLoadManager.Instance != null) SaveLoadManager.Instance.NotifyEvidenceDestroyed(EvidenceId);
        Destroy(gameObject);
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
            _playerInputHandler = FindFirstObjectByType<PlayerInputHandler>();
        }

        return _playerInputHandler != null &&
               _playerInputHandler.IsInteractingOrUILocked;
    }
}