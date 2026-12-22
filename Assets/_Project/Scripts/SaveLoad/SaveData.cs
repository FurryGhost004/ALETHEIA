// Path: _Project/Scripts/SaveLoad/SaveData.cs

using System;
using System.Collections.Generic;
using UnityEngine;

// ── Wrapper cho Player's Note của từng nghi phạm (Req 6) ─────────────────────
// JsonUtility không hỗ trợ Dictionary → phải dùng class riêng.
//
// Người chơi gõ vào ô Player's Note rồi bấm Enter → note đó hiển thị bên dưới ô.
// Có thể thêm nhiều lần → mỗi lần Enter = 1 phần tử mới trong Notes.
// Mỗi entry = 1 nghi phạm + danh sách các note đã gõ theo thứ tự.
[Serializable]
public class SuspectNoteEntry
{
    public string SuspectId;        // ID của nghi phạm trong Suspect List
    public List<string> Notes;      // Danh sách note theo thứ tự gõ — mỗi Enter = 1 phần tử

    public SuspectNoteEntry()
    {
        Notes = new List<string>();
    }
}

// ── Wrapper cho ghi chú của từng vật chứng (Req 7) ───────────────────────────
// Giống Req 6: gõ vào ô Player's Note rồi Enter → thêm 1 dòng hiện bên dưới ô.
// Mỗi entry = 1 vật chứng + danh sách ghi chú theo thứ tự gõ.
[Serializable]
public class EvidenceNoteEntry
{
    public string KeywordKey;       // KeywordData.SaveKey (Id, nếu trống thì KeywordName)
    public List<string> Notes;      // Mỗi Enter = 1 phần tử

    public EvidenceNoteEntry()
    {
        Notes = new List<string>();
    }
}

/// <summary>
/// Class chứa toàn bộ data của MỘT ô lưu (save_slot_X.json).
/// Đây KHÔNG phải MonoBehaviour — chỉ là data container, được SaveSystem
/// serialize ra JSON và lưu vào file (theo UC03 Continue Case).
///
/// [Serializable] để JsonUtility.ToJson()/FromJson() đọc/ghi được.
///
/// Đáp ứng 6 yêu cầu từ Duy (level designer):
///   Req 1 — Thời gian: CurrentDay, CurrentHour, CurrentMinute
///   Req 2 — Vật phẩm đã bị destroy: DestroyedEvidenceIds
///   Req 3 — Đã tương tác: InteractedNpcIds (nhân chứng + nghi phạm). Vật chứng = keyword ở Req 5
///   Req 7 — Ghi chú của từng vật chứng trong Notebook: EvidenceNotes
///   Req 4 — Đã kết tội những ai: ConvictedSuspectIds
///   Req 5 — Keyword (liên kết với Req 3): CollectedKeywordIds
///   Req 6 — Player's Note của từng nghi phạm: SuspectNotes
/// </summary>
[Serializable]
public class SaveData
{
    // ── Phiên bản định dạng file save ─────────────────────────────────────
    // 0 = file save cũ (trước khi có nhiều ô lưu). 2 = bản hiện tại.
    // SaveLoadManager dựa vào số này để KHÔNG khôi phục những trường mà file cũ chưa có
    // (vd: file cũ không có Score → nếu khôi phục sẽ ra điểm 0).
    public const int CURRENT_VERSION = 2;
    public int SaveVersion;

    // ── Thông tin chung của bản lưu (nhiều ô lưu) ─────────────────────────
    public long SavedAtTicks;           // Thời điểm lưu (DateTime.Now.Ticks)
    public string SceneName;            // Scene đang đứng khi lưu → tải lại đúng scene này
    public float PlayTimeSeconds;       // Tổng thời gian đã chơi (không tính lúc tạm dừng)

    // ── Phần tóm tắt để hiện lên ô lưu (PF_SaveSlot) ──────────────────────
    // Lưu sẵn dạng chữ vì ở Main Menu không có SuspectManager để tra tên nghi phạm.
    public string SummaryCase;          // vd: "Case 1"         → Txt_CaseDay  ("Case 1 - Day 3")
    public string SummaryPhase;         // vd: "Investigation Phase" / "Court Trial Phase" → Txt_Phase
    public string SummaryConvict;       // vd: "None" / "Marcus" → Txt_Convict ("Convict: Marcus")

    // ── Case hiện tại ─────────────────────────────────────────────────────
    public string CurrentCaseId;        // Tên scene điều tra của vụ án (vd: "Investigation-Case 1")

    // ── Vị trí nhân vật (UC06) ────────────────────────────────────────────
    public bool HasPlayerTransform;     // false = lúc lưu không tìm thấy Player (vd: đang ở tòa)
    public Vector3 PlayerPosition;
    public float PlayerRotationY;       // Hướng quay ngang của nhân vật

    // ── Req 1 — Thời gian ─────────────────────────────────────────────────
    // TimeManager không có TimeRemaining — chỉ có CurrentDay, CurrentHour, CurrentMinute.
    // Save: TimeManager.Instance.CurrentDay / CurrentHour / CurrentMinute
    // Load: TimeManager.Instance.SetTimeAndDay(CurrentDay, CurrentHour, CurrentMinute)
    public int CurrentDay;
    public int CurrentHour;
    public int CurrentMinute;

    // Điểm số và số lần thua ở tòa (nằm trong TimeManager)
    // Load: TimeManager.Instance.RestoreProgress(LossCount, Score)
    public int Score;
    public int LossCount;

    // ── Req 1 (phần sự kiện) — ĐÃ XÁC NHẬN, KHÔNG CẦN THÊM FIELD ──────────
    // NPCEventData là ScriptableObject baked sẵn — Active Days và Day Locations
    // là dữ liệu tĩnh trong asset, không phải state runtime.
    // Khi load lại game, hệ thống NPC Event tự đọc CurrentDay → đối chiếu với
    // Active Days → tính ra NPC nào xuất hiện ở đâu. Không có "event đã fire"
    // nào cần lưu riêng. CurrentDay + CurrentHour + CurrentMinute ở trên là đủ cho Req 1.

    // ── Req 2 — Vật phẩm đã bị destroy ──────────────────────────────────
    // EvidenceObject (_destroyOnCollected = true): sau khi inspect xong → Destroy(gameObject).
    // Khi load lại scene, các object có ID trong list này sẽ KHÔNG được spawn lại.
    //
    // ID dùng: EvidenceObject.EvidenceId = _evidenceId (nếu Duy điền) → nếu trống thì SaveKey của _keywordData.
    // Chỉ cần điền _evidenceId cho vật KHÔNG có Keyword Data (vd: shelfbox) hoặc 2 vật dùng chung 1 keyword.
    // Save: trước Destroy(gameObject) → SaveLoadManager.NotifyEvidenceDestroyed(EvidenceId)
    // Load: EvidenceObject.Start() → ID có trong list → tự Destroy (kéo theo cả object con).
    public List<string> DestroyedEvidenceIds = new List<string>();

    // ── Req 3 — Danh sách đã tương tác ───────────────────────────────────
    // Nhân chứng VÀ nghi phạm đều là SuspectData, đều nằm trong SuspectManager.
    // → Gộp chung vào một list InteractedNpcIds (không tách riêng).
    //
    // Save: SuspectManager.Instance.DiscoveredSuspects → lấy NpcId từng item
    // Load: foreach id → SuspectManager.Instance.GetSuspectById(id) → AddSuspect()
    //
    // Vật chứng cố định (_destroyOnCollected = false): KHÔNG lưu — Duy xác nhận Load lại thì giữ nguyên.
    // Danh sách vật chứng trong Notebook chính là keyword đã mở khóa → nằm ở CollectedKeywordIds (Req 5).
    public List<string> InteractedNpcIds = new List<string>();      // nhân chứng + nghi phạm

    // ── Req 4 — Đã kết tội những ai ──────────────────────────────────────
    // Khi người chơi bấm Convict → SuspectId đó được thêm vào list.
    // Khi load lại, những nghi phạm này vẫn hiển thị trạng thái "đã bị kết tội".
    // Khác với HasScheduledCourtTrial (phiên tòa đang PENDING, chưa diễn ra).
    //
    // Save: gọi SaveConviction(suspectId) trong SaveLoadManager
    // Load: foreach id → đánh dấu suspect đó là "Convicted" trong SuspectManager
    public List<string> ConvictedSuspectIds = new List<string>();

    // ── Req 5 — Keyword (liên kết Req 3) ─────────────────────────────────
    // Keyword được mở khóa khi tương tác với nhân chứng / vật chứng / nghi phạm.
    // Về mặt logic thì liên kết với Req 3, nhưng KeywordManager quản lý riêng
    // → vẫn cần lưu danh sách ID rõ ràng để load lại đúng.
    //
    // Lưu KeywordData.SaveKey (Id, nếu trống thì KeywordName) — nhiều asset đang để trống Id.
    // Load cần Duy điền ĐỦ mọi KeywordData của case vào KeywordManager._allKeywords.
    //
    // Save: foreach kw in KeywordManager.Instance.UnlockedKeywords → lưu kw.SaveKey
    // Load: foreach key → KeywordManager.Instance.GetKeywordById(key) → UnlockKeyword(result)
    public List<string> CollectedKeywordIds = new List<string>();

    // ── Chìa khóa đã nhặt (KeyManager) ───────────────────────────────────
    // Save: KeyManager.Instance.CollectedKeys
    // Load: KeyManager.Instance.ClearAllKeys() → AddKey() từng chìa
    public List<string> CollectedKeyIds = new List<string>();

    // ── Req 6 — Player's Note của từng nghi phạm ─────────────────────────
    // Trong Suspect List, mỗi nghi phạm có ô "Player's Note" để người chơi tự gõ ghi chú.
    // Đây là text tự do, không phải ID → cần lưu cả SuspectId lẫn danh sách Notes.
    //
    // JsonUtility không hỗ trợ Dictionary → dùng List<SuspectNoteEntry>.
    // Mỗi entry = 1 nghi phạm + danh sách ghi chú theo thứ tự gõ.
    //
    // Save: SuspectListUI (Enter) → SaveLoadManager.AddSuspectNote(npcId, text)
    // Load: SuspectListUI chọn nghi phạm → SaveLoadManager.GetSuspectNotes(npcId) → hiện từng dòng
    public List<SuspectNoteEntry> SuspectNotes = new List<SuspectNoteEntry>();

    // ── Req 7 — Ghi chú của từng vật chứng (Notebook) ────────────────────
    // Save: NotebookDetailUI (Enter hoặc nút lưu) → SaveLoadManager.AddEvidenceNote(kw.SaveKey, text)
    // Load: NotebookDetailUI.DisplayDetails() → SaveLoadManager.GetEvidenceNotes(kw.SaveKey) → hiện từng dòng
    public List<EvidenceNoteEntry> EvidenceNotes = new List<EvidenceNoteEntry>();

    // ── Court Trial: lịch phiên tòa đang PENDING (UC15) ──────────────────
    // HasScheduledCourtTrial = true: có phiên tòa đã lên lịch nhưng CHƯA diễn ra.
    // Tách biệt với ConvictedSuspectIds (phiên tòa đã xong, có kết quả).
    public bool HasScheduledCourtTrial;
    public string ScheduledSuspectId;     // SuspectData.NpcId của nghi phạm đang chờ xét xử
    public int ScheduledCourtDay;

    // ── Court Trial: số lần đã hoãn phiên tòa (UC18) ─────────────────────
    public int PostponeCount;

    // ── Scene điều tra cuối cùng (dùng cho ReturnToExplorationScene) ──────
    // TimeManager.LastExplorationScene là static string — mất khi tắt game.
    // Lưu lại để sau khi tòa xử xong (Win hoặc Lose) biết quay về scene nào.
    //
    // Save: gọi SaveLastExplorationScene(TimeManager.LastExplorationScene)
    //       → nên gọi ngay trước khi LoadScene vào tòa án
    // Load: TimeManager.LastExplorationScene = data.LastExplorationScene
    public string LastExplorationScene;
}