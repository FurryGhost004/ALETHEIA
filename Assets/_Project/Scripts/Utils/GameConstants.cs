// Path: _Project/Scripts/Utils/GameConstants.cs

/// <summary>
/// Hằng số dùng chung toàn project — KHÔNG hardcode số/string trực tiếp trong các script khác.
/// Mọi giá trị cố định liên quan đến gameplay phải khai báo ở đây.
/// Khi cần điều chỉnh cân bằng gameplay (ví dụ tăng/giảm số lần hoãn phiên tòa)
/// chỉ cần sửa 1 chỗ duy nhất ở file này.
/// </summary>
public static class GameConstants
{
    // ── Time System ──────────────────────────────
    public const float DAY_DURATION = 300f;          // 1 ngày trong game = 300 giây thực

    // ── Court Trial System ───────────────────────
    public const int MAX_POSTPONE_COUNT = 2;          // Tối đa 2 lần hoãn phiên tòa
    public const int MAX_REPUTATION = 100;            // Danh tiếng tối đa
    public const int MIN_REPUTATION = 0;              // Danh tiếng tối thiểu (0 = trigger Postpone)

    // ── Scene Names ───────────────────────────────
    public const string SCENE_MAIN_MENU = "MainMenu";
    public const string SCENE_INVESTIGATION = "Investigation";
    public const string SCENE_COURT_TRIAL = "CourtTrial";
    // [QUANG THÊM - Save/Load] 15/12/2026 — tên scene thật của Case 1
    // (SCENE_INVESTIGATION = "Investigation" ở trên KHÔNG khớp tên scene thật, giữ lại để không ảnh hưởng chỗ khác)
    public const string SCENE_CASE_1 = "Investigation-Case 1(Map)";

    // ── Save System ───────────────────────────────
    public const string SAVE_FILE_NAME = "savegame.json";   // File save cũ (1 file) — chỉ còn dùng cho hàm cũ đã đánh dấu Obsolete
    // [QUANG THÊM - Save/Load] 15/12/2026 — mỗi ô lưu là 1 file: save_slot_0.json ... save_slot_6.json
    public const string SAVE_SLOT_FILE_FORMAT = "save_slot_{0}.json";

    // ── Evidence / Inspection System ─────────────
    public const float DEFAULT_MOVE_DURATION = 0.6f;
    public const float DEFAULT_CAMERA_DISTANCE = 1.2f;
    public const float DEFAULT_ROTATE_SENSITIVITY = 0.2f;

    // ── Keyword / Interrogation System ────────────
    public const string LOG_KEYWORD_UNLOCKED = "[Keyword Manager] Đã mở khóa từ khóa mới: ";
    public const string LOG_KEYWORD_DUPLICATE = "[Keyword Manager] Từ khóa đã tồn tại: ";

    // ── Debug / Log Messages ──────────────────────
    public const string LOG_EVIDENCE_COLLECTED = "[Evidence] Đã thu thập: ";
    public const string LOG_DETECTIVE_THOUGHT = "[Thám tử suy nghĩ]: ";

    // Bổ sung hằng số tốc độ gõ chữ mặc định (giây / ký tự)
    public const float DEFAULT_TYPEWRITER_SPEED = 0.03f;

    // ── Door System ───────────────────────────────
    public const float INTERACT_DISTANCE = 3.0f;
    public const float DOOR_OPEN_ANGLE = 90.0f;
    public const float DOOR_OPEN_SPEED = 2.0f;
}
