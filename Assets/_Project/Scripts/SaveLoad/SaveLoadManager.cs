// Path: _Project/Scripts/SaveLoad/SaveLoadManager.cs

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Tầng CAO của Save/Load — gom dữ liệu game thật thành SaveData,
/// rồi giao cho SaveSystem ghi xuống disk (theo từng ô lưu).
///
/// LUỒNG CHÍNH:
///   Start vụ án mới (Main Menu)  → StartNewCase(sceneName)
///   Lưu (Panel Save Game)        → SaveToSlot(slotIndex)
///   Tải (Panel Load Game)        → LoadFromSlot(slotIndex)
///
/// XÓA DỮ LIỆU CŨ:
///   Các manager giữ tiến trình (TimeManager, KeywordManager, SuspectManager, KeyManager,
///   PlayerInventory, InterrogationManager) nằm trên object "GameManager" và được giữ lại
///   qua mọi scene (DontDestroyOnLoad). Khi Start vụ mới hoặc Tải bản lưu, object đó bị HỦY
///   trước khi nạp scene → scene mới tự tạo bộ manager MỚI, dữ liệu sạch.
///   Khi đi từ Điều tra sang Tòa án thì KHÔNG hủy → dữ liệu vẫn được mang theo như cũ.
///
/// KHÔI PHỤC KHI TẢI (2 lượt):
///   Lượt 1 — ngay khi scene vừa nạp (SceneManager.sceneLoaded), TRƯỚC mọi Start():
///            để các script đọc dữ liệu trong Start() (EvidenceObject, DayEvidenceEventManager...)
///            thấy đúng ngày, đúng vật đã bị hủy, đúng từ khóa.
///   Lượt 2 — sau 1 khung hình, khi mọi Start() đã chạy xong:
///            đặt lại thời gian / điểm / vị trí nhân vật lần nữa, phòng trường hợp
///            Start() của script khác ghi đè, và để giao diện (TimeUI) nhận được sự kiện đổi giờ.
/// </summary>
public class SaveLoadManager : SingletonBase<SaveLoadManager>
{
    // ── Serialized Fields ────────────────────────
    [Header("Load Options")]
    [Tooltip("Khi tải bản lưu, đưa nhân vật về đúng vị trí lúc lưu. Tắt nếu muốn luôn bắt đầu ở điểm xuất phát của scene.")]
    [SerializeField] private bool _restorePlayerPosition = true;

    // ── Private Fields ───────────────────────────
    // Dữ liệu của lần chơi HIỆN TẠI, giữ trong RAM (ghi chú, vật đã hủy, lịch tòa...).
    // Chỉ được ghi xuống ổ đĩa khi người chơi bấm lưu vào một ô.
    private SaveData _currentSaveData = new SaveData();

    private SaveData _pendingRestore;       // Bản lưu đang chờ khôi phục sau khi nạp scene
    private string _pendingSceneName;
    private float _playTimeSeconds;

    // ── Public Properties ────────────────────────
    public SaveData CurrentSaveData => _currentSaveData;
    public float PlayTimeSeconds => _playTimeSeconds;

    private bool IsActiveInstance => Instance == this;

    // ── Unity Lifecycle ──────────────────────────
    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    private void Update()
    {
        if (!IsActiveInstance) return;

        // Đếm thời gian chơi. Không đếm ở Main Menu.
        // Dùng Time.deltaTime nên khi tạm dừng (timeScale = 0) thời gian không tăng.
        if (SceneManager.GetActiveScene().name == GameConstants.SCENE_MAIN_MENU) return;
        _playTimeSeconds += Time.deltaTime;
    }

    // ─────────────────────────────────────────────────────────────────────
    // START / SAVE / LOAD
    // ─────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Bắt đầu vụ án mới: xóa sạch dữ liệu của lần chơi trước rồi nạp scene.
    /// Gọi từ MainMenuUI.loadToCase1().
    /// </summary>
    public void StartNewCase(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName))
        {
            Debug.LogError("[SaveLoad] StartNewCase: tên scene trống.");
            return;
        }

        _currentSaveData = new SaveData();
        _currentSaveData.CurrentCaseId = sceneName;
        _playTimeSeconds = 0f;
        _pendingRestore = null;
        _pendingSceneName = null;

        ResetStaticState();
        DestroyPersistentProgressManagers();

        Time.timeScale = 1f;
        SceneLoader.Instance.LoadScene(sceneName);
    }

    /// <summary>
    /// Lưu trạng thái hiện tại vào 1 ô (ghi đè nếu ô đã có bản lưu).
    /// Trả về true nếu ghi file thành công.
    /// </summary>
    public bool SaveToSlot(int slotIndex)
    {
        SaveData data = BuildSaveData();
        return SaveSystem.Instance.WriteSlot(slotIndex, data);
    }

    /// <summary>
    /// Tải 1 ô lưu: xóa dữ liệu hiện tại → nạp scene đã lưu → khôi phục dữ liệu.
    /// Trả về false nếu ô trống hoặc file hỏng.
    /// </summary>
    public bool LoadFromSlot(int slotIndex)
    {
        SaveData data = SaveSystem.Instance.ReadSlot(slotIndex);
        if (data == null)
        {
            Debug.LogWarning($"[SaveLoad] Ô lưu {slotIndex} trống hoặc không đọc được.");
            return false;
        }

        string sceneName = ResolveSceneToLoad(data);
        EnsureListsNotNull(data);

        _currentSaveData = data;                 // Ghi chú, vật đã hủy... có sẵn ngay cho scene mới
        _playTimeSeconds = data.PlayTimeSeconds;
        _pendingRestore = data;
        _pendingSceneName = sceneName;

        ResetStaticState();
        DestroyPersistentProgressManagers();

        Time.timeScale = 1f;                     // Đang ở menu tạm dừng thì timeScale = 0
        SceneLoader.Instance.LoadScene(sceneName);
        return true;
    }

    // ─────────────────────────────────────────────────────────────────────
    // GOM DỮ LIỆU
    // ─────────────────────────────────────────────────────────────────────

    private SaveData BuildSaveData()
    {
        SaveData data = _currentSaveData ?? new SaveData();
        EnsureListsNotNull(data);

        string activeScene = SceneManager.GetActiveScene().name;
        bool isCourtScene = activeScene == GameConstants.SCENE_COURT_TRIAL;

        // ── Thông tin chung ──────────────────────────────────────────────
        data.SaveVersion = SaveData.CURRENT_VERSION;
        data.SavedAtTicks = DateTime.Now.Ticks;
        data.SceneName = activeScene;
        data.PlayTimeSeconds = _playTimeSeconds;

        // Vụ án: ở scene điều tra thì lấy chính scene đó; ở tòa thì giữ vụ án đang có
        if (!isCourtScene)
            data.CurrentCaseId = activeScene;
        else if (string.IsNullOrEmpty(data.CurrentCaseId))
            data.CurrentCaseId = TimeManager.LastExplorationScene;

        // ── Vị trí nhân vật ──────────────────────────────────────────────
        Transform player = FindPlayerTransform();
        data.HasPlayerTransform = player != null;
        if (player != null)
        {
            data.PlayerPosition = player.position;
            data.PlayerRotationY = player.eulerAngles.y;
        }

        // ── Req 1: Thời gian + điểm + số lần thua ────────────────────────
        if (TimeManager.Instance != null)
        {
            data.CurrentDay = TimeManager.Instance.CurrentDay;
            data.CurrentHour = TimeManager.Instance.CurrentHour;
            data.CurrentMinute = TimeManager.Instance.CurrentMinute;
            data.Score = TimeManager.Instance.CurrentScore;
            data.LossCount = TimeManager.Instance.LossCount;
        }
        if (!string.IsNullOrEmpty(TimeManager.LastExplorationScene))
            data.LastExplorationScene = TimeManager.LastExplorationScene;

        // ── Req 2: Vật đã bị hủy ─────────────────────────────────────────
        // Không gom ở đây — EvidenceObject gọi NotifyEvidenceDestroyed() ngay lúc vật bị hủy.

        // ── Req 3: Nhân chứng + nghi phạm đã tương tác ───────────────────
        if (SuspectManager.Instance != null)
        {
            data.InteractedNpcIds = new List<string>();
            foreach (SuspectData s in SuspectManager.Instance.DiscoveredSuspects)
            {
                if (s != null && !string.IsNullOrEmpty(s.NpcId))
                    data.InteractedNpcIds.Add(s.NpcId);
            }
        }

        // ── Req 4: Đã kết tội — ghi ngay khi kết tội qua SaveConviction() ─

        // ── Req 5: Từ khóa đã mở ─────────────────────────────────────────
        KeywordManager keywordManager = FindKeywordManager();
        if (keywordManager != null)
        {
            data.CollectedKeywordIds = new List<string>();
            foreach (KeywordData kw in keywordManager.UnlockedKeywords)
            {
                if (kw == null) continue;

                if (string.IsNullOrEmpty(kw.SaveKey))
                {
                    Debug.LogWarning($"[SaveLoad] Keyword '{kw.name}' trống cả Id lẫn KeywordName → KHÔNG lưu được.");
                    continue;
                }
                data.CollectedKeywordIds.Add(kw.SaveKey);
            }
        }

        // ── Chìa khóa ────────────────────────────────────────────────────
        if (KeyManager.Instance != null)
            data.CollectedKeyIds = new List<string>(KeyManager.Instance.CollectedKeys);

        // ── Req 6, Req 7: Ghi chú — đã cập nhật ngay khi người chơi bấm Enter ──

        // ── Phần tóm tắt cho ô lưu ───────────────────────────────────────
        data.SummaryCase = ExtractCaseLabel(data.CurrentCaseId);
        data.SummaryPhase = isCourtScene ? "Court Trial Phase" : "Investigation Phase";
        data.SummaryConvict = BuildConvictSummary(data);

        _currentSaveData = data;
        return data;
    }

    // ─────────────────────────────────────────────────────────────────────
    // KHÔI PHỤC
    // ─────────────────────────────────────────────────────────────────────

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!IsActiveInstance || _pendingRestore == null) return;
        if (scene.name != _pendingSceneName) return;

        SaveData data = _pendingRestore;
        _pendingRestore = null;
        _pendingSceneName = null;

        RestoreState(data);                              // Lượt 1: trước Start()
        StartCoroutine(FinishRestoreNextFrame(data));    // Lượt 2: sau Start()
    }

    private IEnumerator FinishRestoreNextFrame(SaveData data)
    {
        yield return null;

        RestoreTimeAndProgress(data);
        RestorePlayerTransform(data);

        if (SceneLoader.Instance != null)
            SceneLoader.Instance.NotifySceneRestored();

        Debug.Log($"[SaveLoad] Đã tải xong bản lưu: {data.SummaryCase} - Day {data.CurrentDay}");
    }

    /// <summary>Đổ dữ liệu từ SaveData vào các manager của scene vừa nạp.</summary>
    public void RestoreState(SaveData data)
    {
        if (data == null) return;
        EnsureListsNotNull(data);

        // Req 1: Thời gian + điểm + số lần thua
        RestoreTimeAndProgress(data);

        if (!string.IsNullOrEmpty(data.LastExplorationScene))
            TimeManager.LastExplorationScene = data.LastExplorationScene;

        // Req 3: Nhân chứng + nghi phạm đã tương tác
        if (SuspectManager.Instance != null)
        {
            foreach (string id in data.InteractedNpcIds)
            {
                SuspectData s = SuspectManager.Instance.GetSuspectById(id);
                if (s != null) SuspectManager.Instance.AddSuspect(s);
            }

            // Req 4: Đánh dấu đã kết tội
            foreach (string id in data.ConvictedSuspectIds)
                SuspectManager.Instance.MarkAsConvicted(id);

            // Req 4: Phiên tòa đang chờ
            if (data.HasScheduledCourtTrial && !string.IsNullOrEmpty(data.ScheduledSuspectId))
            {
                SuspectData pending = SuspectManager.Instance.GetSuspectById(data.ScheduledSuspectId);
                if (pending != null) CourtTrialController.ConvictedSuspect = pending;
            }
        }

        // Req 5: Từ khóa đã mở (UnlockKeyword tự đồng bộ sang PlayerInventory)
        KeywordManager keywordManager = FindKeywordManager();
        if (keywordManager != null)
        {
            foreach (string id in data.CollectedKeywordIds)
            {
                KeywordData kw = keywordManager.GetKeywordById(id);
                if (kw != null) keywordManager.UnlockKeyword(kw);
                else Debug.LogWarning($"[SaveLoad] Không tìm thấy keyword '{id}' trong _allKeywords của KeywordManager.");
            }
        }

        // Chìa khóa
        if (KeyManager.Instance != null)
        {
            KeyManager.Instance.ClearAllKeys();
            foreach (string keyId in data.CollectedKeyIds)
                KeyManager.Instance.AddKey(keyId);
        }

        // Vị trí nhân vật
        RestorePlayerTransform(data);

        // Req 2: EvidenceObject tự kiểm tra DestroyedEvidenceIds trong Start() — dữ liệu đã có sẵn.
        // Req 6, Req 7: SuspectListUI / NotebookDetailUI tự đọc ghi chú khi mở — dữ liệu đã có sẵn.
    }

    private void RestoreTimeAndProgress(SaveData data)
    {
        if (TimeManager.Instance == null) return;

        TimeManager.Instance.SetTimeAndDay(data.CurrentDay, data.CurrentHour, data.CurrentMinute);

        // File save cũ không có Score/LossCount → bỏ qua, nếu không điểm sẽ bị đặt về 0
        if (data.SaveVersion >= SaveData.CURRENT_VERSION)
            TimeManager.Instance.RestoreProgress(data.LossCount, data.Score);
    }

    private void RestorePlayerTransform(SaveData data)
    {
        if (!_restorePlayerPosition || !data.HasPlayerTransform) return;

        Transform player = FindPlayerTransform();
        if (player == null) return;

        // CharacterController tự giữ vị trí cũ nếu đang bật → tắt tạm rồi bật lại
        CharacterController controller = player.GetComponent<CharacterController>();
        bool wasEnabled = controller != null && controller.enabled;
        if (controller != null) controller.enabled = false;

        player.position = data.PlayerPosition;
        player.rotation = Quaternion.Euler(0f, data.PlayerRotationY, 0f);

        if (controller != null) controller.enabled = wasEnabled;
    }

    // ─────────────────────────────────────────────────────────────────────
    // CẬP NHẬT TỪNG PHẦN — ghi vào RAM, xuống ổ đĩa khi người chơi lưu vào một ô
    // ─────────────────────────────────────────────────────────────────────

    /// <summary>Req 2 — Gọi bởi EvidenceObject ngay TRƯỚC Destroy(gameObject).</summary>
    public void NotifyEvidenceDestroyed(string evidenceId)
    {
        if (string.IsNullOrEmpty(evidenceId)) return;

        SaveData data = GetOrCreateCurrentData();
        if (!data.DestroyedEvidenceIds.Contains(evidenceId))
            data.DestroyedEvidenceIds.Add(evidenceId);
    }

    /// <summary>Req 7 — Thêm 1 ghi chú cho vật chứng. Mỗi lần Enter gọi 1 lần.</summary>
    public void AddEvidenceNote(string keywordKey, string note)
    {
        if (string.IsNullOrEmpty(keywordKey) || string.IsNullOrWhiteSpace(note)) return;

        SaveData data = GetOrCreateCurrentData();

        EvidenceNoteEntry entry = data.EvidenceNotes.Find(e => e.KeywordKey == keywordKey);
        if (entry == null)
        {
            entry = new EvidenceNoteEntry { KeywordKey = keywordKey };
            data.EvidenceNotes.Add(entry);
        }

        entry.Notes.Add(note.Trim());
    }

    /// <summary>Req 7 — Lấy ghi chú của 1 vật chứng theo thứ tự đã gõ. Không bao giờ trả null.</summary>
    public IReadOnlyList<string> GetEvidenceNotes(string keywordKey)
    {
        if (_currentSaveData == null || _currentSaveData.EvidenceNotes == null || string.IsNullOrEmpty(keywordKey))
            return new List<string>();

        EvidenceNoteEntry entry = _currentSaveData.EvidenceNotes.Find(e => e.KeywordKey == keywordKey);
        return entry != null && entry.Notes != null ? entry.Notes : new List<string>();
    }

    /// <summary>Req 6 — Thêm 1 ghi chú cho nghi phạm. Mỗi lần Enter gọi 1 lần.</summary>
    public void AddSuspectNote(string suspectId, string note)
    {
        if (string.IsNullOrEmpty(suspectId) || string.IsNullOrWhiteSpace(note)) return;

        SaveData data = GetOrCreateCurrentData();

        SuspectNoteEntry entry = data.SuspectNotes.Find(e => e.SuspectId == suspectId);
        if (entry == null)
        {
            entry = new SuspectNoteEntry { SuspectId = suspectId };
            data.SuspectNotes.Add(entry);
        }

        entry.Notes.Add(note.Trim());
    }

    /// <summary>Req 6 — Lấy ghi chú của 1 nghi phạm theo thứ tự đã gõ. Không bao giờ trả null.</summary>
    public IReadOnlyList<string> GetSuspectNotes(string suspectId)
    {
        if (_currentSaveData == null || _currentSaveData.SuspectNotes == null || string.IsNullOrEmpty(suspectId))
            return new List<string>();

        SuspectNoteEntry entry = _currentSaveData.SuspectNotes.Find(e => e.SuspectId == suspectId);
        return entry != null && entry.Notes != null ? entry.Notes : new List<string>();
    }

    /// <summary>
    /// Lưu tên scene điều tra cuối cùng — gọi ngay trước khi vào tòa (SuspectListUI, nút Convict).
    /// Thay đổi so với bản cũ: chỉ ghi vào RAM, KHÔNG tự ghi xuống ổ đĩa nữa
    /// (nhóm chốt không tự động lưu; ghi xuống ổ đĩa khi người chơi lưu vào một ô).
    /// </summary>
    public void SaveLastExplorationScene(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName)) return;
        GetOrCreateCurrentData().LastExplorationScene = sceneName;
    }

    /// <summary>
    /// UC15 — Lưu lịch phiên tòa sau khi bấm Convict.
    /// Thay đổi so với bản cũ: chỉ ghi vào RAM, KHÔNG tự ghi xuống ổ đĩa nữa.
    /// </summary>
    public void SaveCourtSchedule(string suspectId, int courtDay)
    {
        SaveData data = GetOrCreateCurrentData();
        data.HasScheduledCourtTrial = true;
        data.ScheduledSuspectId = suspectId;
        data.ScheduledCourtDay = courtDay;
    }

    /// <summary>
    /// Req 4 — Gọi khi phiên tòa kết thúc và nghi phạm bị kết tội chính thức (CourtTrialController).
    /// Thay đổi so với bản cũ: chỉ ghi vào RAM, KHÔNG tự ghi xuống ổ đĩa nữa.
    /// </summary>
    public void SaveConviction(string suspectId)
    {
        if (string.IsNullOrEmpty(suspectId)) return;

        SaveData data = GetOrCreateCurrentData();
        if (!data.ConvictedSuspectIds.Contains(suspectId))
            data.ConvictedSuspectIds.Add(suspectId);

        if (data.ScheduledSuspectId == suspectId)
        {
            data.HasScheduledCourtTrial = false;
            data.ScheduledSuspectId = string.Empty;
            data.ScheduledCourtDay = 0;
        }
    }

    // ── Hàm cũ — giữ lại để code cũ (vd TestSave.cs) không bị lỗi biên dịch ──

    [Obsolete("Dùng SaveToSlot(slotIndex). Hàm này lưu vào ô đầu tiên (ô 0).")]
    public void SaveGame()
    {
        SaveToSlot(0);
    }

    [Obsolete("Dùng LoadFromSlot(slotIndex). Hàm này chỉ đọc ô 0, không nạp scene.")]
    public SaveData LoadGame()
    {
        return SaveSystem.Instance.ReadSlot(0);
    }

    // ─────────────────────────────────────────────────────────────────────
    // HỖ TRỢ
    // ─────────────────────────────────────────────────────────────────────

    private SaveData GetOrCreateCurrentData()
    {
        if (_currentSaveData == null) _currentSaveData = new SaveData();
        EnsureListsNotNull(_currentSaveData);
        return _currentSaveData;
    }

    /// <summary>File save cũ hoặc bị sửa tay có thể thiếu danh sách → tạo rỗng để không lỗi khi duyệt.</summary>
    private static void EnsureListsNotNull(SaveData data)
    {
        if (data.DestroyedEvidenceIds == null) data.DestroyedEvidenceIds = new List<string>();
        if (data.InteractedNpcIds == null) data.InteractedNpcIds = new List<string>();
        if (data.ConvictedSuspectIds == null) data.ConvictedSuspectIds = new List<string>();
        if (data.CollectedKeywordIds == null) data.CollectedKeywordIds = new List<string>();
        if (data.CollectedKeyIds == null) data.CollectedKeyIds = new List<string>();
        if (data.SuspectNotes == null) data.SuspectNotes = new List<SuspectNoteEntry>();
        if (data.EvidenceNotes == null) data.EvidenceNotes = new List<EvidenceNoteEntry>();
    }

    private static string ResolveSceneToLoad(SaveData data)
    {
        if (!string.IsNullOrEmpty(data.SceneName)) return data.SceneName;
        if (!string.IsNullOrEmpty(data.CurrentCaseId)) return data.CurrentCaseId;
        return GameConstants.SCENE_CASE_1;
    }

    /// <summary>Đặt lại các biến static — chúng KHÔNG bị xóa khi hủy object.</summary>
    private static void ResetStaticState()
    {
        TimeManager.LastExplorationScene = "";
        CourtTrialController.ConvictedSuspect = null;
    }

    /// <summary>
    /// Hủy object chứa các manager giữ tiến trình (đang nằm trong DontDestroyOnLoad).
    /// Scene sắp nạp sẽ tự tạo bộ manager mới với dữ liệu sạch.
    /// </summary>
    private void DestroyPersistentProgressManagers()
    {
        HashSet<GameObject> targets = new HashSet<GameObject>();

        AddDestroyTarget(targets, TimeManager.Instance);
        AddDestroyTarget(targets, SuspectManager.Instance);
        AddDestroyTarget(targets, KeyManager.Instance);
        AddDestroyTarget(targets, PlayerInventory.Instance);
        AddDestroyTarget(targets, FindKeywordManager());
        AddDestroyTarget(targets, UnityEngine.Object.FindFirstObjectByType<InterrogationManager>(FindObjectsInactive.Include));

        foreach (GameObject target in targets)
        {
            Debug.Log($"[SaveLoad] Hủy '{target.name}' để xóa dữ liệu của lần chơi trước.");
            Destroy(target);
        }
    }

    private void AddDestroyTarget(HashSet<GameObject> targets, Component component)
    {
        if (component == null) return;

        GameObject target = component.gameObject;
        if (target == gameObject)
        {
            Debug.LogWarning($"[SaveLoad] '{component.GetType().Name}' nằm chung object với SaveLoadManager → KHÔNG hủy được. " +
                             "Hãy để các manager giữ tiến trình ở object khác.");
            return;
        }

        targets.Add(target);
    }

    /// <summary>
    /// Tìm KeywordManager mà không qua KeywordManager.Instance —
    /// vì Instance của SingletonBase in lỗi đỏ khi không tìm thấy (vd: đang ở Main Menu).
    /// </summary>
    private static KeywordManager FindKeywordManager()
    {
        return UnityEngine.Object.FindFirstObjectByType<KeywordManager>(FindObjectsInactive.Include);
    }

    private static Transform FindPlayerTransform()
    {
        PlayerInputHandler handler = UnityEngine.Object.FindFirstObjectByType<PlayerInputHandler>();
        return handler != null ? handler.transform : null;
    }

    /// <summary>"Investigation-Case 1" → "Case 1". Không tìm thấy chữ "Case" thì trả về "Case ?".</summary>
    private static string ExtractCaseLabel(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName)) return "Case ?";

        int index = sceneName.IndexOf("Case", StringComparison.OrdinalIgnoreCase);
        return index >= 0 ? sceneName.Substring(index).Trim() : "Case ?";
    }

    private static string BuildConvictSummary(SaveData data)
    {
        if (data.ConvictedSuspectIds == null || data.ConvictedSuspectIds.Count == 0) return "None";

        List<string> names = new List<string>();
        foreach (string id in data.ConvictedSuspectIds)
        {
            SuspectData suspect = SuspectManager.Instance != null ? SuspectManager.Instance.GetSuspectById(id) : null;
            names.Add(suspect != null && !string.IsNullOrEmpty(suspect.NpcName) ? suspect.NpcName : id);
        }
        return string.Join(", ", names);
    }
}
