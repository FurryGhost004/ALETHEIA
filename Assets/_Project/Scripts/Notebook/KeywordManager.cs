using System;
using System.Collections.Generic;
using UnityEngine;

public class KeywordManager : SingletonBase<KeywordManager>
{
    [SerializeField] private List<KeywordData> _unlockedKeywords = new List<KeywordData>();

    // *** THÊM MỚI cho Save/Load (Req 5) ***
    // Duy điền toàn bộ KeywordData của case vào đây trong Inspector.
    // Cần thiết để Load side resolve ID → KeywordData rồi gọi UnlockKeyword() lại.
    [SerializeField] private List<KeywordData> _allKeywords = new List<KeywordData>();

    public IReadOnlyList<KeywordData> UnlockedKeywords => _unlockedKeywords;

    protected override void Awake()
    {
        base.Awake();
    }

    private void Start() { }

    public KeywordData GetKeyword(string keywordNameOrId)
    {
        if (string.IsNullOrEmpty(keywordNameOrId)) return null;

        foreach (var keyword in _unlockedKeywords)
        {
            if (keyword == null) continue;

            if (string.Equals(keyword.KeywordName, keywordNameOrId, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(keyword.Id, keywordNameOrId, StringComparison.OrdinalIgnoreCase))
            {
                return keyword;
            }
        }

        return null;
    }

    // *** THÊM MỚI cho Save/Load (Req 5) ***
    // Tìm KeywordData theo khóa lưu (KeywordData.SaveKey) trong catalog đầy đủ (_allKeywords).
    // Dùng khi Load: resolve khóa đã lưu → KeywordData → UnlockKeyword()
    // So sánh cả Id lẫn KeywordName để file save cũ (lưu bằng Id) vẫn đọc được.
    public KeywordData GetKeywordById(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;

        foreach (KeywordData kw in _allKeywords)
        {
            if (kw == null) continue;

            if (string.Equals(kw.SaveKey, id, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(kw.Id, id, StringComparison.OrdinalIgnoreCase))
                return kw;
        }

        return null;
    }

    public void UnlockKeyword(KeywordData keyword)
    {
        if (keyword != null && !_unlockedKeywords.Contains(keyword))
        {
            _unlockedKeywords.Add(keyword);

            // TỰ ĐỘNG ĐỒNG BỘ SANG PLAYER INVENTORY
            if (PlayerInventory.Instance != null)
            {
                PlayerInventory.Instance.AddEvidence(keyword);
            }
        }
    }
}
