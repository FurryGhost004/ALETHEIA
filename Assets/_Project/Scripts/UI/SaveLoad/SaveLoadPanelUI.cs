// Path: _Project/Scripts/SaveLoad/SaveLoadPanelUI.cs

using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Script DÙNG CHUNG cho Panel_SaveGame và Panel_LoadGame (cả trong game lẫn ở Main Menu).
/// Chọn chế độ ở ô Mode trong Inspector: Save hoặc Load.
///
/// Cách dùng của người chơi: bấm chọn 1 ô → bấm nút ở góc dưới (SAVE / LOAD).
///
/// Chế độ Save:
///   - Hiện cả 7 ô, ô trống ghi "Empty Slot". Ô nào cũng chọn được.
///   - Ô đã có bản lưu → ghi đè luôn, không hỏi lại (nhóm đã chốt).
///   - Lưu xong ô đó cập nhật ngay, nút hiện "SAVED!" trong chốc lát.
/// Chế độ Load:
///   - Chỉ hiện những ô CÓ bản lưu. Không có ô nào → hiện Txt_NoSaveData.
///
/// Số thứ tự ô = thứ tự PF_SaveSlot trong Content_SaveSlots (trên cùng = ô 0).
/// Hai panel phải có CÙNG thứ tự ô thì "lưu vào ô 3" mới "tải ra từ ô 3".
///
/// NỐI NÚT TRONG INSPECTOR (giống các nút khác của nhóm):
///   Btn_SaveSelected / Btn_LoadSelected → On Click () → kéo chính panel này vào
///   → chọn SaveLoadPanelUI → OnActionButtonPressed
/// Script KHÔNG tự gắn sự kiện bằng code, nên nếu quên nối thì bấm nút sẽ không có gì xảy ra.
/// </summary>
public class SaveLoadPanelUI : MonoBehaviour
{
    public enum PanelMode { Save, Load }

    // ── Serialized Fields ────────────────────────
    [Header("Mode")]
    [SerializeField] private PanelMode _mode = PanelMode.Load;

    [Header("References")]
    [Tooltip("Content_SaveSlots — nơi chứa các PF_SaveSlot.")]
    [SerializeField] private Transform _slotContainer;
    [Tooltip("Nút SAVE/LOAD ở góc dưới. Script chỉ bật/tắt nút; việc nối On Click làm trong Inspector.")]
    [SerializeField] private Button _actionButton;
    [Tooltip("Txt_ButtonLabel — chữ trên nút. Script tự đặt thành SAVE hoặc LOAD.")]
    [SerializeField] private TMP_Text _actionButtonLabel;
    [Tooltip("Txt_NoSaveData — chỉ hiện ở chế độ Load khi chưa có bản lưu nào.")]
    [SerializeField] private GameObject _noSaveDataText;

    [Header("Feedback")]
    [Tooltip("Số giây chữ \"SAVED!\" hiện trên nút sau khi lưu xong (tính theo giờ thật, vẫn chạy khi game tạm dừng).")]
    [SerializeField] private float _savedFeedbackSeconds = 1.2f;

    // ── Private Fields ───────────────────────────
    private readonly List<SaveSlotUI> _slots = new List<SaveSlotUI>();
    private bool _initialized;
    private int _selectedSlot = -1;
    private bool _isBusy;
    private Coroutine _feedbackRoutine;

    private string ActionLabel => _mode == PanelMode.Save ? "SAVE" : "LOAD";

    // ── Unity Lifecycle ──────────────────────────
    private void OnEnable()
    {
        EnsureInitialized();

        _selectedSlot = -1;
        _isBusy = false;
        SetActionLabel(ActionLabel);
        Refresh();
    }

    private void OnDisable()
    {
        if (_feedbackRoutine != null)
        {
            StopCoroutine(_feedbackRoutine);
            _feedbackRoutine = null;
        }
    }

    // ── Public Methods ───────────────────────────

    /// <summary>Đọc lại toàn bộ ô lưu từ ổ đĩa và vẽ lại.</summary>
    public void Refresh()
    {
        EnsureInitialized();

        SaveSystem saveSystem = Object.FindFirstObjectByType<SaveSystem>();
        bool anySave = false;

        for (int i = 0; i < _slots.Count; i++)
        {
            SaveData data = saveSystem != null ? saveSystem.ReadSlot(i) : null;
            bool hasData = data != null;
            anySave |= hasData;

            SaveSlotUI slot = _slots[i];
            slot.Display(data);
            slot.SetSelected(i == _selectedSlot);

            if (_mode == PanelMode.Load)
            {
                // Chế độ Load: ẩn ô trống
                slot.gameObject.SetActive(hasData);
                slot.SetInteractable(hasData);
            }
            else
            {
                slot.gameObject.SetActive(true);
                slot.SetInteractable(true);
            }
        }

        // Ô đang chọn không còn hợp lệ (vd: file bị xóa) → bỏ chọn
        if (_mode == PanelMode.Load && _selectedSlot >= 0 && !_slots[_selectedSlot].gameObject.activeSelf)
            _selectedSlot = -1;

        if (_noSaveDataText != null)
            _noSaveDataText.SetActive(_mode == PanelMode.Load && !anySave);

        if (saveSystem == null)
            Debug.LogError("[SaveLoadPanelUI] Không tìm thấy SaveSystem — kiểm tra object Managers có trong scene chưa.");

        UpdateActionButton();
    }

    // ── Private Methods ──────────────────────────

    private void EnsureInitialized()
    {
        if (_initialized) return;
        _initialized = true;

        if (_slotContainer == null)
        {
            Debug.LogError($"[SaveLoadPanelUI] '{name}': chưa kéo Content_SaveSlots vào ô Slot Container.", this);
        }
        else
        {
            // Lấy cả ô đang ẩn; thứ tự = thứ tự trong Hierarchy
            SaveSlotUI[] found = _slotContainer.GetComponentsInChildren<SaveSlotUI>(true);
            for (int i = 0; i < found.Length; i++)
            {
                found[i].Bind(i, HandleSlotClicked);
                _slots.Add(found[i]);
            }

            if (_slots.Count == 0)
                Debug.LogError($"[SaveLoadPanelUI] '{name}': không thấy ô nào có SaveSlotUI — đã gắn SaveSlotUI vào prefab PF_SaveSlot chưa?", this);
        }

        if (_actionButton == null)
            Debug.LogError($"[SaveLoadPanelUI] '{name}': chưa kéo nút SAVE/LOAD vào ô Action Button.", this);
    }

    private void HandleSlotClicked(int slotIndex)
    {
        if (_isBusy) return;

        _selectedSlot = slotIndex;
        for (int i = 0; i < _slots.Count; i++)
            _slots[i].SetSelected(i == _selectedSlot);

        UpdateActionButton();
    }

    /// <summary>
    /// Nối vào On Click () của nút SAVE/LOAD trong Inspector.
    /// Lưu hoặc tải ô đang chọn, tùy Mode của panel.
    /// </summary>
    public void OnActionButtonPressed()
    {
        if (SceneLoader.IsLoading || _isBusy || _selectedSlot < 0) return;

        SaveLoadManager saveLoad = Object.FindFirstObjectByType<SaveLoadManager>();
        if (saveLoad == null)
        {
            Debug.LogError("[SaveLoadPanelUI] Không tìm thấy SaveLoadManager — kiểm tra object Managers có trong scene chưa.");
            return;
        }

        if (_mode == PanelMode.Save)
        {
            bool saved = saveLoad.SaveToSlot(_selectedSlot);
            Refresh();
            ShowFeedback(saved ? "SAVED!" : "FAILED");
        }
        else
        {
            // Khóa panel lại: scene sắp được nạp lại, tránh bấm 2 lần
            _isBusy = true;
            UpdateActionButton();

            if (!saveLoad.LoadFromSlot(_selectedSlot, HandleLoadFailure))
                HandleLoadFailure();
        }
    }

    private void HandleLoadFailure()
    {
        if (this == null || !isActiveAndEnabled) return;
        _isBusy = false;
        Refresh();
        ShowFeedback("FAILED");
    }

    private void UpdateActionButton()
    {
        if (_actionButton != null)
            _actionButton.interactable = !_isBusy && _selectedSlot >= 0;
    }

    private void SetActionLabel(string text)
    {
        if (_actionButtonLabel != null) _actionButtonLabel.text = text;
    }

    private void ShowFeedback(string text)
    {
        if (_feedbackRoutine != null) StopCoroutine(_feedbackRoutine);
        _feedbackRoutine = StartCoroutine(FeedbackRoutine(text));
    }

    private IEnumerator FeedbackRoutine(string text)
    {
        SetActionLabel(text);
        yield return new WaitForSecondsRealtime(_savedFeedbackSeconds);   // Game đang tạm dừng → phải dùng giờ thật
        SetActionLabel(ActionLabel);
        _feedbackRoutine = null;
    }
}
