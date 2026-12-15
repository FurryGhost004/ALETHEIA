using System.Collections.Generic;
using TMPro;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SuspectListUI : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private Transform _contentSuspectParent; // Content_Suspect trong ScrollView
    [SerializeField] private SuspectItemUI _suspectItemPrefab; // PF_SuspectList Prefab

    [Header("Detail Panel References (Bảng bên phải)")]
    [SerializeField] private TextMeshProUGUI _txtName;
    [SerializeField] private TextMeshProUGUI _txtAddress;
    [SerializeField] private TextMeshProUGUI _txtHeight;
    [SerializeField] private TextMeshProUGUI _txtDescription;
    [SerializeField] private Image _imgPortrait;

    [Header("Player Note")]
    [SerializeField] private TMP_InputField _inputNoteValue; // Txt_PlayerInput_Note — Line Type phải là Multi Line Submit

    [Header("Conviction Settings")]
    [SerializeField] private Button _btnConvict; // Kéo Btn_Convict vào đây

    [Header("Player's Note List (Req 6)")]
    [SerializeField] private Transform _noteListParent;     // Content_NoteList (nằm trong Viewport_NoteList)
    [SerializeField] private TextMeshProUGUI _notePrefab;   // Prefab PF_NoteLine — 1 dòng ghi chú
    [SerializeField] private ScrollRect _noteScrollRect;    // ScrollView_NoteList — khung cuộn riêng, cao cố định

    private readonly List<SuspectItemUI> _spawnedItems = new List<SuspectItemUI>();
    private SuspectData _selectedSuspect; // Quản lý nghi phạm đang được chọn

    private void Awake()
    {
        EnsureNoteInputField();

        if (_inputNoteValue != null)
        {
            _inputNoteValue.restoreOriginalTextOnEscape = false;

            // Req 6: bấm Enter = thêm 1 dòng ghi chú (cần Line Type = Multi Line Submit).
            // KHÔNG dùng onEndEdit để tự lưu: bấm Enter cũng kích hoạt onEndEdit → ghi chú bị xử lý 2 lần.
            _inputNoteValue.onSubmit.AddListener(OnNoteSubmitted);
        }

        if (_btnConvict != null)
        {
            _btnConvict.onClick.AddListener(OnConvictClicked);
            _btnConvict.interactable = false; // Mặc định khóa nút khi chưa chọn nghi phạm
        }
    }

    private void OnEnable()
    {
        // Tự động làm mới danh sách khi bật Panel UI nghi phạm
        RefreshList();
    }

    private void OnDestroy()
    {
        if (_inputNoteValue != null)
        {
            _inputNoteValue.onSubmit.RemoveListener(OnNoteSubmitted);
        }

        if (_btnConvict != null)
        {
            _btnConvict.onClick.RemoveListener(OnConvictClicked);
        }
    }

    public void RefreshList()
    {
        ClearList();

        if (SuspectManager.Instance == null) return;

        IReadOnlyList<SuspectData> list = SuspectManager.Instance.DiscoveredSuspects;

        if (_suspectItemPrefab == null || _contentSuspectParent == null)
        {
            Debug.LogError("[SuspectListUI] Thiếu Prefab hoặc Content parent!");
            return;
        }

        for (int i = 0; i < list.Count; i++)
        {
            SuspectData data = list[i];
            SuspectItemUI itemInstance = Instantiate(_suspectItemPrefab, _contentSuspectParent);
            itemInstance.Setup(data, OnSuspectSelected);
            _spawnedItems.Add(itemInstance);
        }

        // Chọn nghi phạm đầu tiên mặc định nếu danh sách không rỗng
        if (list.Count > 0)
        {
            OnSuspectSelected(list[0]);
        }
        else
        {
            ClearDetails();
        }
    }

    private void OnSuspectSelected(SuspectData selectedData)
    {
        _selectedSuspect = selectedData;

        if (_selectedSuspect == null)
        {
            ClearDetails();
            return;
        }

        // 1. Cập nhật thông tin chi tiết bảng bên phải
        if (_txtName != null) _txtName.text = _selectedSuspect.NpcName;
        if (_txtAddress != null) _txtAddress.text = $"ADDRESS: {_selectedSuspect.Address}";
        if (_txtHeight != null) _txtHeight.text = $"HEIGHT: {_selectedSuspect.Height}";
        if (_txtDescription != null) _txtDescription.text = $"DESCRIPTION:\n{_selectedSuspect.Description}";

        if (_imgPortrait != null)
        {
            _imgPortrait.sprite = _selectedSuspect.Portrait;
            _imgPortrait.gameObject.SetActive(_selectedSuspect.Portrait != null);
        }

        // Req 6: ô nhập để trống cho ghi chú mới, ghi chú cũ hiện thành danh sách bên dưới
        if (_inputNoteValue != null)
        {
            _inputNoteValue.SetTextWithoutNotify(string.Empty);
        }

        // 2. Kích hoạt nút buộc tội Btn_Convict
        if (_btnConvict != null)
        {
            _btnConvict.interactable = true;
        }

        // 3. Cập nhật trạng thái Highlight cho danh sách bên trái
        for (int i = 0; i < _spawnedItems.Count; i++)
        {
            if (_spawnedItems[i] != null)
            {
                _spawnedItems[i].SetSelected(_spawnedItems[i].Data == selectedData);
            }
        }

        // 4. Hiện ghi chú của nghi phạm vừa chọn (Req 6)
        RefreshNoteDisplay();
    }

    private void OnConvictClicked()
    {
        if (_selectedSuspect == null) return;

        // === BỔ SUNG DÒNG NÀY ĐỂ GHI NHỚ MÀN CHƠI HIỆN TẠI ===
        TimeManager.LastExplorationScene = SceneManager.GetActiveScene().name;
        Debug.Log($"[SuspectListUI] Đã lưu màn chơi trước khi vào tòa: {TimeManager.LastExplorationScene}");
        if (SaveLoadManager.Instance != null)
            SaveLoadManager.Instance.SaveLastExplorationScene(TimeManager.LastExplorationScene);

        // 1. Lưu nghi phạm bị buộc tội vào bộ nhớ tĩnh để dùng ở Scene CourtTrial
        CourtTrialController.ConvictedSuspect = _selectedSuspect;
        if (SaveLoadManager.Instance != null)
        {
            int courtDay = TimeManager.Instance != null ? TimeManager.Instance.CurrentDay : 0;
            SaveLoadManager.Instance.SaveCourtSchedule(_selectedSuspect.NpcId, courtDay);
        }

        // 2. Đóng Notebook
        NotebookHubUI notebookHub = Object.FindFirstObjectByType<NotebookHubUI>();
        if (notebookHub != null)
        {
            notebookHub.CloseHub();
        }

        // 3. Chuyển sang Scene phiên tòa
        SceneManager.LoadScene("CourtTrial");
    }

    private void ClearList()
    {
        for (int i = 0; i < _spawnedItems.Count; i++)
        {
            if (_spawnedItems[i] != null)
            {
                Destroy(_spawnedItems[i].gameObject);
            }
        }
        _spawnedItems.Clear();
    }

    private void ClearDetails()
    {
        _selectedSuspect = null;

        if (_txtName != null) _txtName.text = string.Empty;
        if (_txtAddress != null) _txtAddress.text = string.Empty;
        if (_txtHeight != null) _txtHeight.text = string.Empty;
        if (_txtDescription != null) _txtDescription.text = string.Empty;
        if (_imgPortrait != null) _imgPortrait.gameObject.SetActive(false);
        if (_inputNoteValue != null) _inputNoteValue.SetTextWithoutNotify(string.Empty);

        if (_btnConvict != null) _btnConvict.interactable = false;

        // Req 6: xóa ghi chú đang hiển thị khi không còn nghi phạm nào được chọn
        ClearNoteDisplay();
    }

    // ─────────────────────────────────────────────────────────────────────
    // Req 6 — PLAYER'S NOTE (kiểu nhật ký: mỗi Enter = 1 dòng)
    // ─────────────────────────────────────────────────────────────────────

    private void OnNoteSubmitted(string text)
    {
        if (_selectedSuspect == null || string.IsNullOrWhiteSpace(text)) return;
        if (SaveLoadManager.Instance == null) return;

        SaveLoadManager.Instance.AddSuspectNote(_selectedSuspect.NpcId, text);

        _inputNoteValue.SetTextWithoutNotify(string.Empty);
        _inputNoteValue.ActivateInputField(); // Giữ con trỏ trong ô để gõ tiếp
        RefreshNoteDisplay();
    }

    private void RefreshNoteDisplay()
    {
        ClearNoteDisplay();

        if (_selectedSuspect != null && SaveLoadManager.Instance != null
            && _notePrefab != null && _noteListParent != null)
        {
            IReadOnlyList<string> notes = SaveLoadManager.Instance.GetSuspectNotes(_selectedSuspect.NpcId);
            for (int i = 0; i < notes.Count; i++)
            {
                TextMeshProUGUI line = Instantiate(_notePrefab, _noteListParent);
                line.text = notes[i];
            }
        }

        ScrollNotesToNewest();
    }

    private void ClearNoteDisplay()
    {
        if (_noteListParent == null) return;

        for (int i = _noteListParent.childCount - 1; i >= 0; i--)
        {
            GameObject child = _noteListParent.GetChild(i).gameObject;
            child.SetActive(false); // Tắt ngay để bố cục không tính dòng cũ (Destroy chỉ xóa ở cuối frame)
            Destroy(child);
        }
    }

    /// <summary>
    /// Cuộn khung ghi chú xuống đáy để luôn thấy dòng mới nhất.
    /// Khung cao cố định (vd: 3 dòng) → có dòng thứ 4 thì dòng 1 bị đẩy khuất lên trên.
    /// Người chơi để chuột lên khung và lăn chuột để xem lại dòng cũ.
    /// </summary>
    private void ScrollNotesToNewest()
    {
        if (_noteScrollRect == null) return;

        RectTransform listRect = _noteListParent as RectTransform;
        if (listRect != null)
        {
            // Tính lại chiều cao danh sách ngay, không chờ tới frame sau
            LayoutRebuilder.ForceRebuildLayoutImmediate(listRect);
        }

        _noteScrollRect.verticalNormalizedPosition = 0f; // 0 = đáy, 1 = đỉnh
    }

    private void EnsureNoteInputField()
    {
        if (_inputNoteValue == null)
        {
            _inputNoteValue = GetComponentInChildren<TMP_InputField>(true);
        }
    }
}
