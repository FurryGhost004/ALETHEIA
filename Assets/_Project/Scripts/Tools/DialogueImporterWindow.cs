#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

public class DialogueImporterWindow : EditorWindow
{
    private TextAsset _csvFile;
    private DialogueDatabase _targetDatabase;
    private SerializedObject _serializedDb;
    private Vector2 _scrollPosition;

    private const string SpriteRoot = "Assets/Art/UI/keyword";
    private const string AudioRoot = "Assets";      // narrow this, e.g. "Assets/Audio"
    private const char ListSeparator = '|';          // separates multiple animation triggers

    private readonly HashSet<string> _warnedFields = new HashSet<string>();

    [MenuItem("Tools/Dialogue Importer Tool")]
    public static void ShowWindow()
    {
        GetWindow<DialogueImporterWindow>("Dialogue Importer");
    }

    private void OnGUI()
    {
        GUILayout.Label("IMPORT DIALOGUE FROM CSV", EditorStyles.boldLabel);
        EditorGUILayout.Space(10);

        EditorGUI.BeginChangeCheck();
        _targetDatabase = (DialogueDatabase)EditorGUILayout.ObjectField(
            "Target Database", _targetDatabase, typeof(DialogueDatabase), false);
        if (EditorGUI.EndChangeCheck())
        {
            _serializedDb = _targetDatabase != null ? new SerializedObject(_targetDatabase) : null;
        }

        _csvFile = (TextAsset)EditorGUILayout.ObjectField("CSV File", _csvFile, typeof(TextAsset), false);

        EditorGUILayout.Space(10);

        if (GUILayout.Button("Import CSV to Database", GUILayout.Height(30)))
        {
            if (_targetDatabase == null || _csvFile == null)
            {
                EditorUtility.DisplayDialog("Lỗi", "Vui lòng chọn đầy đủ Target Database và File CSV!", "OK");
                return;
            }
            ImportCSV();
        }

        EditorGUILayout.Space(20);
        GUILayout.Label("XEM TRƯỚC VÀ CHỈNH SỬA TẠI CỬA SỔ", EditorStyles.boldLabel);

        if (_serializedDb != null)
        {
            _serializedDb.Update();
            SerializedProperty linesProp = _serializedDb.FindProperty("_lines");
            if (linesProp != null)
            {
                _scrollPosition = EditorGUILayout.BeginScrollView(_scrollPosition);
                EditorGUILayout.PropertyField(linesProp, true);
                EditorGUILayout.EndScrollView();
                _serializedDb.ApplyModifiedProperties();
            }
        }
    }

    // ───────────────────────── Asset lookup ─────────────────────────

    // Accepts "bed", "Melody/bed" or "Melody/bed.png" (same for audio)
    private static List<string> FindAssetPaths(string key, string typeFilter, string root, out string name)
    {
        key = key.Replace('\\', '/').Trim();
        name = Path.GetFileNameWithoutExtension(key);
        string folderHint = Path.GetDirectoryName(key)?.Replace('\\', '/');

        var matches = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets($"{name} {typeFilter}", new[] { root }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);

            // FindAssets matches substrings, so keep only the exact file name
            if (!string.Equals(Path.GetFileNameWithoutExtension(path), name,
                    System.StringComparison.OrdinalIgnoreCase)) continue;

            // If a folder was given ("Melody/bed"), it must be in the path
            if (!string.IsNullOrEmpty(folderHint) &&
                path.IndexOf("/" + folderHint + "/", System.StringComparison.OrdinalIgnoreCase) < 0) continue;

            matches.Add(path);
        }
        return matches;
    }

    private Sprite FindSprite(string key, int row)
    {
        List<string> matches = FindAssetPaths(key, "t:Sprite", SpriteRoot, out string name);

        if (matches.Count == 0)
        {
            Debug.LogWarning($"[DialogueImporter] Row {row}: no sprite '{key}' under {SpriteRoot}");
            return null;
        }
        if (matches.Count > 1)
        {
            Debug.LogWarning($"[DialogueImporter] Row {row}: sprite '{key}' matches {matches.Count} files, " +
                             $"using {matches[0]}. Add the folder (e.g. Melody/{name}) to be specific.");
        }

        // Works for Single and Multiple sprite modes
        Sprite fallback = null;
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(matches[0]))
        {
            if (asset is Sprite s)
            {
                if (s.name.Equals(name, System.StringComparison.OrdinalIgnoreCase)) return s;
                if (fallback == null) fallback = s;
            }
        }
        return fallback;
    }

    private AudioClip FindAudioClip(string key, int row)
    {
        List<string> matches = FindAssetPaths(key, "t:AudioClip", AudioRoot, out string name);

        if (matches.Count == 0)
        {
            Debug.LogWarning($"[DialogueImporter] Row {row}: no audio clip '{key}' under {AudioRoot}");
            return null;
        }
        if (matches.Count > 1)
        {
            Debug.LogWarning($"[DialogueImporter] Row {row}: audio '{key}' matches {matches.Count} files, " +
                             $"using {matches[0]}. Add the folder (e.g. Music/{name}) to be specific.");
        }
        return AssetDatabase.LoadAssetAtPath<AudioClip>(matches[0]);
    }

    // ───────────────────────── Import ─────────────────────────

    private void ImportCSV()
    {
        var db = new SerializedObject(_targetDatabase);
        SerializedProperty linesProp = db.FindProperty("_lines");
        if (linesProp == null)
        {
            EditorUtility.DisplayDialog("Lỗi", "Không tìm thấy field '_lines' trong DialogueDatabase.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Xác nhận",
                $"Thao tác này sẽ XÓA toàn bộ dòng thoại hiện có trong '{_targetDatabase.name}' và thay bằng nội dung CSV.",
                "Import", "Hủy"))
        {
            return;
        }

        _warnedFields.Clear();
        List<List<string>> rows = ParseCsv(_csvFile.text);

        Undo.RecordObject(_targetDatabase, "Import Dialogue CSV");
        db.Update();
        linesProp.ClearArray();

        int imported = 0, skipped = 0;

        // Columns: 0 CharacterName | 1 Content | 2 AnimationTriggers (a|b|c) | 3 SpritePath
        //          4 AudioClip | 5 LoopAudio | 6 AudioVolume
        // i = 1 skips the header row
        for (int i = 1; i < rows.Count; i++)
        {
            List<string> data = rows[i];
            if (data.Count < 2 || string.IsNullOrWhiteSpace(data[1])) { skipped++; continue; }

            string charName = Col(data, 0);
            string content = Col(data, 1);
            string triggers = Col(data, 2);
            string spriteKey = Col(data, 3);
            string audioKey = Col(data, 4);
            bool loop = ParseBool(Col(data, 5));
            float volume = ParseVolume(Col(data, 6), i + 1);

            Sprite portrait = string.IsNullOrEmpty(spriteKey) ? null : FindSprite(spriteKey, i + 1);
            AudioClip clip = string.IsNullOrEmpty(audioKey) ? null : FindAudioClip(audioKey, i + 1);

            linesProp.InsertArrayElementAtIndex(linesProp.arraySize);
            SerializedProperty element = linesProp.GetArrayElementAtIndex(linesProp.arraySize - 1);

            // InsertArrayElementAtIndex copies the previous row, so EVERY field is set explicitly
            SetString(element, "_characterName", charName);
            SetString(element, "_content", content);
            SetStringList(element, "_animationTriggers", triggers);
            SetObject(element, "_characterPortrait", portrait);
            SetObject(element, "_audioClip", clip);
            SetBool(element, "_loopAudio", loop);
            SetFloat(element, "_audioVolume", volume);

            imported++;
        }

        db.ApplyModifiedProperties();
        EditorUtility.SetDirty(_targetDatabase);
        AssetDatabase.SaveAssets();
        _serializedDb = new SerializedObject(_targetDatabase);

        EditorUtility.DisplayDialog("Thành công",
            $"Đã import {imported} dòng thoại. Bỏ qua {skipped} dòng trống/không hợp lệ.", "OK");
    }

    // ───────────────────────── Helpers ─────────────────────────

    private static string Col(List<string> data, int index)
    {
        return data.Count > index ? data[index].Trim() : string.Empty;
    }

    private static bool ParseBool(string s)
    {
        if (string.IsNullOrEmpty(s)) return false;
        s = s.ToLowerInvariant();
        return s == "true" || s == "1" || s == "yes" || s == "y";
    }

    private static float ParseVolume(string s, int row)
    {
        if (string.IsNullOrEmpty(s)) return 1f;   // blank = full volume (not 0)

        // Vietnamese Excel may write 0,5 instead of 0.5
        s = s.Replace(',', '.');
        if (float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float v))
            return Mathf.Clamp01(v);

        Debug.LogWarning($"[DialogueImporter] Row {row}: invalid AudioVolume '{s}', using 1.");
        return 1f;
    }

    private SerializedProperty Prop(SerializedProperty element, string field)
    {
        SerializedProperty prop = element.FindPropertyRelative(field);
        if (prop == null && _warnedFields.Add(field))
            Debug.LogWarning($"[DialogueImporter] DialogueLine has no field '{field}' - that column was ignored.");
        return prop;
    }

    private void SetString(SerializedProperty element, string field, string value)
    {
        SerializedProperty p = Prop(element, field);
        if (p != null) p.stringValue = value;
    }

    private void SetBool(SerializedProperty element, string field, bool value)
    {
        SerializedProperty p = Prop(element, field);
        if (p != null) p.boolValue = value;
    }

    private void SetFloat(SerializedProperty element, string field, float value)
    {
        SerializedProperty p = Prop(element, field);
        if (p != null) p.floatValue = value;
    }

    private void SetObject(SerializedProperty element, string field, Object value)
    {
        SerializedProperty p = Prop(element, field);
        if (p != null) p.objectReferenceValue = value;
    }

    private void SetStringList(SerializedProperty element, string field, string joined)
    {
        SerializedProperty list = Prop(element, field);
        if (list == null) return;

        list.ClearArray();   // removes the values copied from the previous row
        if (string.IsNullOrEmpty(joined)) return;

        foreach (string part in joined.Split(ListSeparator))
        {
            string trigger = part.Trim();
            if (trigger.Length == 0) continue;

            list.InsertArrayElementAtIndex(list.arraySize);
            list.GetArrayElementAtIndex(list.arraySize - 1).stringValue = trigger;
        }
    }

    // Handles quotes, commas inside content, line breaks inside cells, and BOM
    private static List<List<string>> ParseCsv(string text)
    {
        text = text.TrimStart('\uFEFF');

        string header = text.Split('\n')[0];
        char delimiter = header.Contains(";") && !header.Contains(",") ? ';' : ',';

        var rows = new List<List<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];

            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                    else inQuotes = false;
                }
                else field.Append(c);
            }
            else if (c == '"') inQuotes = true;
            else if (c == delimiter) { row.Add(field.ToString()); field.Clear(); }
            else if (c == '\r') { }
            else if (c == '\n')
            {
                row.Add(field.ToString()); field.Clear();
                rows.Add(row); row = new List<string>();
            }
            else field.Append(c);
        }

        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            rows.Add(row);
        }

        return rows;
    }
}
#endif