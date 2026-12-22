// Path: _Project/Scripts/SaveLoad/SaveSlotUI.cs

using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Gắn vào prefab PF_SaveSlot (gắn 1 lần ở prefab → mọi ô trong cả 2 panel đều có).
/// Chỉ lo HIỂN THỊ 1 ô lưu và báo cho SaveLoadPanelUI biết khi người chơi bấm vào ô.
/// Không tự đọc/ghi file — việc đó do SaveLoadPanelUI + SaveSystem làm.
///
/// 4 ô chữ tự tìm theo tên con nếu không kéo vào Inspector:
///   Txt_CaseDay, Txt_Phase, Txt_PlayTime, Txt_Convict
///
/// NỐI NÚT TRONG INSPECTOR (làm 1 lần trong prefab PF_SaveSlot):
///   Button → On Click () → kéo chính PF_SaveSlot vào → chọn SaveSlotUI → OnSlotButtonPressed
/// </summary>
[RequireComponent(typeof(Button))]
public class SaveSlotUI : MonoBehaviour
{
    // ── Serialized Fields ────────────────────────
    [Header("Text (để trống = tự tìm theo tên con)")]
    [SerializeField] private TMP_Text _txtCaseDay;
    [SerializeField] private TMP_Text _txtPhase;
    [SerializeField] private TMP_Text _txtPlayTime;
    [SerializeField] private TMP_Text _txtConvict;

    [Header("Highlight khi được chọn")]
    [Tooltip("Màu nền của ô đang được chọn. Ô không được chọn giữ màu gốc của Image.")]
    [SerializeField] private Color _selectedColor = new Color(1f, 0.85f, 0.55f, 1f);

    // ── Private Fields ───────────────────────────
    private Button _button;
    private Image _background;
    private Color _normalColor = Color.white;
    private bool _initialized;
    private int _slotIndex = -1;
    private Action<int> _onClicked;

    // ── Public Properties ────────────────────────
    public int SlotIndex => _slotIndex;

    // ── Public Methods ───────────────────────────

    /// <summary>Gán số thứ tự ô và hàm sẽ gọi khi người chơi bấm vào ô.</summary>
    public void Bind(int slotIndex, Action<int> onClicked)
    {
        EnsureInitialized();
        _slotIndex = slotIndex;
        _onClicked = onClicked;
    }

    /// <summary>Hiện thông tin bản lưu. data = null → hiện ô trống.</summary>
    public void Display(SaveData data)
    {
        EnsureInitialized();

        if (data == null)
        {
            SetText(_txtCaseDay, "Empty Slot");
            SetText(_txtPhase, string.Empty);
            SetText(_txtPlayTime, string.Empty);
            SetText(_txtConvict, string.Empty);
            return;
        }

        string caseLabel = string.IsNullOrEmpty(data.SummaryCase) ? "Case ?" : data.SummaryCase;
        string convict = string.IsNullOrEmpty(data.SummaryConvict) ? "None" : data.SummaryConvict;

        SetText(_txtCaseDay, $"{caseLabel} - Day {data.CurrentDay}");
        SetText(_txtPhase, data.SummaryPhase ?? string.Empty);
        // Giờ trong game lúc lưu (giống đồng hồ góc trên trái màn hình: DAY 1 / 06:00).
        // Ngày đã hiện ở Txt_CaseDay nên ở đây chỉ hiện giờ:phút.
        SetText(_txtPlayTime, $"Time: {data.CurrentHour:00}:{data.CurrentMinute:00}");
        SetText(_txtConvict, $"Convict: {convict}");
    }

    public void SetInteractable(bool interactable)
    {
        EnsureInitialized();
        _button.interactable = interactable;
    }

    public void SetSelected(bool selected)
    {
        EnsureInitialized();
        if (_background != null)
            _background.color = selected ? _selectedColor : _normalColor;
    }

    // ── Private Methods ──────────────────────────

    // Không dùng Awake() vì panel có thể gọi Bind() trước khi Awake() của ô chạy
    // (thứ tự Awake giữa các object khác nhau không cố định).
    private void EnsureInitialized()
    {
        if (_initialized) return;
        _initialized = true;

        _button = GetComponent<Button>();
        _background = GetComponent<Image>();
        if (_background != null) _normalColor = _background.color;

        if (_txtCaseDay == null) _txtCaseDay = FindChildText("Txt_CaseDay");
        if (_txtPhase == null) _txtPhase = FindChildText("Txt_Phase");
        if (_txtPlayTime == null) _txtPlayTime = FindChildText("Txt_PlayTime");
        if (_txtConvict == null) _txtConvict = FindChildText("Txt_Convict");
    }

    // ── Public Methods (nối trong Inspector) ─────

    /// <summary>Nối vào On Click () của Button trên PF_SaveSlot. Báo cho panel biết ô này được chọn.</summary>
    public void OnSlotButtonPressed()
    {
        _onClicked?.Invoke(_slotIndex);
    }

    private TMP_Text FindChildText(string childName)
    {
        Transform child = transform.Find(childName);
        if (child == null)
        {
            Debug.LogWarning($"[SaveSlotUI] '{name}' không có con tên '{childName}'.", this);
            return null;
        }
        return child.GetComponent<TMP_Text>();
    }

    private static void SetText(TMP_Text target, string value)
    {
        if (target != null) target.text = value;
    }
}
