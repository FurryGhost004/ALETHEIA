// Path: _Project/Scripts/SaveLoad/SaveSystem.cs

using System;
using System.IO;
using UnityEngine;

/// <summary>
/// Tầng THẤP NHẤT của Save/Load — chỉ lo việc đọc/ghi file thật trên disk.
/// KHÔNG biết gì về logic game (vị trí player, evidence...) — chỉ nhận
/// vào/trả ra đúng 1 đối tượng SaveData.
///
/// NHIỀU Ô LƯU: mỗi ô là 1 file riêng trong Application.persistentDataPath
///   ô 0 → save_slot_0.json, ô 1 → save_slot_1.json, ...
/// Số thứ tự ô = thứ tự PF_SaveSlot trong Content_SaveSlots (từ trên xuống, bắt đầu từ 0).
///
/// GHI AN TOÀN: ghi ra file tạm (.tmp) trước, ghi xong mới thay file thật.
/// Nếu game tắt đột ngột giữa lúc ghi → file thật (bản cũ) vẫn còn nguyên, không bị hỏng.
///
/// Ghi đè: lưu vào ô đã có bản lưu → file cũ bị thay TOÀN BỘ bằng bản mới (không hỏi lại — đã chốt).
/// </summary>
public class SaveSystem : SingletonBase<SaveSystem>
{
    // ── Public Methods ───────────────────────────

    /// <summary>Đường dẫn file của 1 ô lưu.</summary>
    public string GetSlotPath(int slotIndex)
    {
        return Path.Combine(Application.persistentDataPath, string.Format(GameConstants.SAVE_SLOT_FILE_FORMAT, slotIndex));
    }

    /// <summary>Ô này đã có bản lưu chưa.</summary>
    public bool HasSave(int slotIndex)
    {
        return slotIndex >= 0 && File.Exists(GetSlotPath(slotIndex));
    }

    /// <summary>
    /// Đọc 1 ô lưu. Trả về null nếu ô trống HOẶC file bị hỏng (không đọc được JSON).
    /// File hỏng không làm game bị lỗi — ô đó chỉ hiện như ô trống, kèm cảnh báo trong Console.
    /// </summary>
    public SaveData ReadSlot(int slotIndex)
    {
        if (slotIndex < 0) return null;

        string path = GetSlotPath(slotIndex);
        if (!File.Exists(path)) return null;

        try
        {
            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json)) return null;

            return JsonUtility.FromJson<SaveData>(json);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[SaveSystem] Không đọc được ô lưu {slotIndex} ({path}): {e.Message}");
            return null;
        }
    }

    /// <summary>
    /// Ghi SaveData vào 1 ô lưu (ghi đè nếu đã có). Trả về true nếu ghi thành công.
    /// </summary>
    public bool WriteSlot(int slotIndex, SaveData data)
    {
        if (slotIndex < 0 || data == null) return false;

        string path = GetSlotPath(slotIndex);
        string tempPath = path + ".tmp";

        try
        {
            string json = JsonUtility.ToJson(data, true);

            // Bước 1: ghi trọn vẹn ra file tạm
            File.WriteAllText(tempPath, json);

            // Bước 2: thay file thật bằng file tạm
            if (File.Exists(path))
            {
                try
                {
                    File.Replace(tempPath, path, null);   // Thay một lần, an toàn nhất trên Windows
                }
                catch (Exception)
                {
                    // Một số hệ điều hành / ổ đĩa không hỗ trợ Replace → chép đè rồi xóa file tạm
                    File.Copy(tempPath, path, true);
                    File.Delete(tempPath);
                }
            }
            else
            {
                File.Move(tempPath, path);
            }

            Debug.Log($"[SaveSystem] Đã lưu vào ô {slotIndex}: {path}");
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"[SaveSystem] Lưu vào ô {slotIndex} THẤT BẠI: {e.Message}");
            return false;
        }
    }

    // ── Hàm cũ (1 file duy nhất) — giữ lại để code cũ không bị lỗi biên dịch ──

    [Obsolete("Dùng ReadSlot(slotIndex). Hàm này chỉ đọc file save cũ (savegame.json).")]
    public SaveData ReadSaveFile()
    {
        string legacyPath = Path.Combine(Application.persistentDataPath, GameConstants.SAVE_FILE_NAME);
        if (!File.Exists(legacyPath)) return null;
        return JsonUtility.FromJson<SaveData>(File.ReadAllText(legacyPath));
    }

    [Obsolete("Dùng WriteSlot(slotIndex, data). Hàm này chỉ ghi vào file save cũ (savegame.json).")]
    public void SaveData(SaveData data)
    {
        string legacyPath = Path.Combine(Application.persistentDataPath, GameConstants.SAVE_FILE_NAME);
        File.WriteAllText(legacyPath, JsonUtility.ToJson(data, true));
    }

    [Obsolete("Nhóm đã chốt KHÔNG tự động lưu. Hàm này không làm gì cả.")]
    public void AutoSave()
    {
        Debug.LogWarning("[SaveSystem] AutoSave() đã bị tắt — nhóm chốt không tự động lưu. Người chơi tự lưu qua Panel Save Game.");
    }
}
