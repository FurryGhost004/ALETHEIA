using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class NotebookDetailUI : MonoBehaviour
{
    [Header("UI Text References")]
    [SerializeField] private TextMeshProUGUI _txtEvidenceName;
    [SerializeField] private TextMeshProUGUI _txtLocationValue;
    [SerializeField] private TextMeshProUGUI _txtSizeValue;
    [SerializeField] private TextMeshProUGUI _txtKeywordValue; // TextMeshPro hiển thị ở mục Relate Keyword
    [SerializeField] private TextMeshProUGUI _txtDescriptionValue;

    [Header("Player Note Customization")]
    [SerializeField] private TMP_InputField _inputNoteValue; // Kéo Txt_PlayerInput_Note (InputField) vào đây
    [SerializeField] private Button _btnSaveNote;            // Không bắt buộc — để None thì chỉ lưu bằng Enter

    [Header("Player Note List (Req 7)")]
    [SerializeField] private Transform _noteListParent;      // Content_NoteList (nằm trong Viewport_NoteList)
    [SerializeField] private TextMeshProUGUI _notePrefab;    // Prefab PF_NoteLine — 1 dòng ghi chú
    [SerializeField] private ScrollRect _noteScrollRect;     // Scroll_NoteList — khung cuộn riêng, cao cố định

    private KeywordData _currentSelectedKeyword;

    private void Awake()
    {
        EnsureNoteInputField();

        if (_inputNoteValue != null)
        {
            _inputNoteValue.restoreOriginalTextOnEscape = false;

            // Req 7: bấm Enter = thêm 1 dòng ghi chú (cần Line Type = Multi Line Submit).
            // KHÔNG dùng onEndEdit để tự lưu: bấm Enter cũng kích hoạt onEndEdit → ghi chú bị thêm 2 lần.
            _inputNoteValue.onSubmit.AddListener(OnNoteSubmitted);
        }

        if (_btnSaveNote != null)
        {
            _btnSaveNote.onClick.AddListener(SavePlayerNote);
        }
    }

    private void OnDestroy()
    {
        if (_inputNoteValue != null)
        {
            _inputNoteValue.onSubmit.RemoveListener(OnNoteSubmitted);
        }

        if (_btnSaveNote != null)
        {
            _btnSaveNote.onClick.RemoveListener(SavePlayerNote);
        }
    }

    public void DisplayDetails(KeywordData data)
    {
        _currentSelectedKeyword = data;

        if (_currentSelectedKeyword == null)
        {
            ClearDetails();
            return;
        }

        // 1. Tiêu đề lớn: Lấy ItemName ("Chìa Khóa Phòng")
        if (_txtEvidenceName != null) _txtEvidenceName.text = data.ItemName;

        // 2. Ô Relate Keyword: Lấy KeywordName ("ChiaKhoa")
        if (_txtKeywordValue != null) _txtKeywordValue.text = data.KeywordName;

        // 3. Mô tả vật phẩm
        if (_txtDescriptionValue != null) _txtDescriptionValue.text = data.Description;

        // 4. Req 7: ô nhập để trống cho ghi chú mới, ghi chú cũ hiện thành danh sách bên dưới
        if (_inputNoteValue != null)
        {
            _inputNoteValue.SetTextWithoutNotify(string.Empty);
        }
        RefreshNoteDisplay();
    }

    private void EnsureNoteInputField()
    {
        if (_inputNoteValue == null)
        {
            _inputNoteValue = GetComponentInChildren<TMP_InputField>(true);
        }
    }

    /// <summary>
    /// Nút lưu (nếu có gán vào _btnSaveNote) gọi hàm này: thêm nội dung đang gõ thành 1 dòng ghi chú.
    /// Giữ nguyên tên hàm cũ để không làm hỏng chỗ nào đang gọi nó.
    /// </summary>
    public void SavePlayerNote()
    {
        if (_inputNoteValue != null)
        {
            OnNoteSubmitted(_inputNoteValue.text);
        }
    }

    private void OnNoteSubmitted(string text)
    {
        if (_currentSelectedKeyword == null || string.IsNullOrWhiteSpace(text)) return;
        if (SaveLoadManager.Instance == null) return;

        SaveLoadManager.Instance.AddEvidenceNote(_currentSelectedKeyword.SaveKey, text);
        Debug.Log($"[Notebook] Đã thêm ghi chú cho {_currentSelectedKeyword.KeywordName}: '{text}'");

        _inputNoteValue.SetTextWithoutNotify(string.Empty);
        _inputNoteValue.ActivateInputField(); // Giữ con trỏ trong ô để gõ tiếp
        RefreshNoteDisplay();
    }

    private void RefreshNoteDisplay()
    {
        ClearNoteDisplay();

        if (_currentSelectedKeyword != null && SaveLoadManager.Instance != null
            && _notePrefab != null && _noteListParent != null)
        {
            IReadOnlyList<string> notes = SaveLoadManager.Instance.GetEvidenceNotes(_currentSelectedKeyword.SaveKey);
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

    public void ClearDetails()
    {
        _currentSelectedKeyword = null;
        if (_txtEvidenceName != null) _txtEvidenceName.text = string.Empty;
        if (_txtKeywordValue != null) _txtKeywordValue.text = string.Empty;
        if (_txtLocationValue != null) _txtLocationValue.text = string.Empty;
        if (_txtSizeValue != null) _txtSizeValue.text = string.Empty;
        if (_txtDescriptionValue != null) _txtDescriptionValue.text = string.Empty;
        if (_inputNoteValue != null) _inputNoteValue.SetTextWithoutNotify(string.Empty);
        ClearNoteDisplay();
    }
    // Thêm vào script chi tiết Bằng chứng khi Player nhấn nút "Trình Bằng Chứng"
    public void OnClickPresentEvidence()
    {
        CourtTrialController trialController = FindFirstObjectByType<CourtTrialController>();
        if (trialController != null && _currentSelectedKeyword != null)
        {
            trialController.    SubmitEvidence(_currentSelectedKeyword);
        }
    }
}
