using UnityEngine;
using UnityEngine.UI;

public class NotebookHubUI : MonoBehaviour
{
    [Header("Notebook Root & Choose Panel")]
    [SerializeField] private GameObject _notebookRoot;
    [SerializeField] private GameObject _panelChooseNotebook;

    [Header("Sub Panels")]
    [SerializeField] private GameObject _panelEvidenceList;
    [SerializeField] private GameObject _panelSuspectList;

    [Header("Evidence Manager Reference")]
    [SerializeField] private NotebookManagerUI _notebookManagerUI; // Bổ sung Manager này

    [Header("Tab Buttons")]
    [SerializeField] private Button _btnEvidence;
    [SerializeField] private Button _btnSuspect;

    private PlayerInputHandler _playerInputHandler;

    public bool IsOpen => _notebookRoot != null && _notebookRoot.activeSelf;
    public bool IsSubPanelOpen =>
        (_panelEvidenceList != null && _panelEvidenceList.activeSelf) ||
        (_panelSuspectList != null && _panelSuspectList.activeSelf);

    private void Awake()
    {
        if (_btnEvidence != null) _btnEvidence.onClick.AddListener(() => SwitchTab(_panelEvidenceList));
        if (_btnSuspect != null) _btnSuspect.onClick.AddListener(() => SwitchTab(_panelSuspectList));
    }

    public void OpenHub()
    {
        bool wasOpen = IsOpen;

        EnsurePlayerInputHandler();

        OpenChoosePanel();
        if (_notebookRoot != null) _notebookRoot.SetActive(true);

        if (!wasOpen && IsOpen)
        {
            PlayNotebookSfx(SfxId.NotebookOpen);
        }

        if (_playerInputHandler != null)
        {
            _playerInputHandler.SetInterrogating(true);
        }

        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
    }

    public void CloseHub()
    {
        bool wasOpen = IsOpen;

        if (_panelChooseNotebook != null) _panelChooseNotebook.SetActive(false);
        if (_panelEvidenceList != null) _panelEvidenceList.SetActive(false);
        if (_panelSuspectList != null) _panelSuspectList.SetActive(false);
        if (_notebookRoot != null) _notebookRoot.SetActive(false);

        if (wasOpen && !IsOpen)
        {
            PlayNotebookSfx(SfxId.NotebookClose);
        }

        if (_playerInputHandler != null)
        {
            _playerInputHandler.SetInterrogating(false);
        }

        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;
    }

    public void OpenChoosePanel()
    {
        if (_panelChooseNotebook != null) _panelChooseNotebook.SetActive(true);
        if (_panelEvidenceList != null) _panelEvidenceList.SetActive(false);
        if (_panelSuspectList != null) _panelSuspectList.SetActive(false);
    }

    public void ReturnToChoose()
    {
        if (!IsOpen) return;

        bool wasSubPanelOpen = IsSubPanelOpen;
        OpenChoosePanel();

        if (wasSubPanelOpen && !IsSubPanelOpen)
        {
            PlayNotebookSfx(SfxId.NotebookClose);
        }
    }

    private void EnsurePlayerInputHandler()
    {
        if (_playerInputHandler == null)
        {
            _playerInputHandler = FindFirstObjectByType<PlayerInputHandler>();
        }
    }

    private void PlayNotebookSfx(SfxId sfxId)
    {
        AudioManager audioManager = AudioManager.Instance;
        if (audioManager != null)
        {
            audioManager.PlaySfx2D(sfxId);
        }
    }

    private void SwitchTab(GameObject targetTab)
    {
        Debug.Log($"[NotebookHubUI] Bấm chuyển Tab -> Target: {(targetTab != null ? targetTab.name : "NULL")}");

        if (targetTab == null)
        {
            Debug.LogError("[NotebookHubUI] LỖI: Target Tab đang bị NULL! Hãy kiểm tra gán Reference trong Inspector.");
            return;
        }

        if (_panelChooseNotebook != null) _panelChooseNotebook.SetActive(false);
        if (_panelEvidenceList != null) _panelEvidenceList.SetActive(false);
        if (_panelSuspectList != null) _panelSuspectList.SetActive(false);

        targetTab.SetActive(true);
        Debug.Log($"[NotebookHubUI] Đã SetActive(true) cho {targetTab.name}");

        if (targetTab == _panelEvidenceList)
        {
            if (_notebookManagerUI != null && KeywordManager.Instance != null)
            {
                _notebookManagerUI.PopulateNotebook(KeywordManager.Instance.UnlockedKeywords);
            }
        }
        else if (targetTab == _panelSuspectList)
        {
            SuspectListUI suspectUI = targetTab.GetComponent<SuspectListUI>();
            if (suspectUI != null) suspectUI.RefreshList();
        }
    }

}
