using System;
using System.Collections.Generic;
using UnityEngine;

public enum SfxId
{
    None = 0,
    Footstep = 1,
    DoorOpen = 2,
    DoorClose = 3,
    FridgeOpen = 4,
    FridgeClose = 5,
    DrawerOpen = 6,
    DrawerClose = 7,
    CabinetOpen = 8,
    CabinetClose = 9,
    EvidencePickup = 10,
    KeyPickup = 11,
    NotebookOpen = 12,
    NotebookClose = 13,
    PageTurn = 14,
    UIButtonClick = 15,
    ChestOpen = 16,
    GlassDoorOpen = 17,
    GlassDoorClose = 18,
    OvenOpen = 19,
    OvenClose = 20
}

[Serializable]
public sealed class SfxEntry
{
    [SerializeField] private SfxId _id = SfxId.None;
    [SerializeField] private AudioClip[] _clips;

    [Header("Playback")]
    [SerializeField, Range(0f, 1f)] private float _volume = 1f;
    [SerializeField, Range(0.5f, 2f)] private float _minimumPitch = 1f;
    [SerializeField, Range(0.5f, 2f)] private float _maximumPitch = 1f;

    [Header("3D Distance")]
    [SerializeField, Min(0.01f)] private float _minimumDistance = 1f;
    [SerializeField, Min(0.01f)] private float _maximumDistance = 20f;

    public SfxId Id => _id;
    public float Volume => _volume;
    public float MinimumDistance => _minimumDistance;
    public float MaximumDistance => Mathf.Max(_minimumDistance, _maximumDistance);

    public float GetRandomPitch()
    {
        float minimum = Mathf.Min(_minimumPitch, _maximumPitch);
        float maximum = Mathf.Max(_minimumPitch, _maximumPitch);
        return UnityEngine.Random.Range(minimum, maximum);
    }

    public bool TryGetRandomClip(AudioClip previousClip, out AudioClip selectedClip)
    {
        selectedClip = null;

        if (_clips == null || _clips.Length == 0)
        {
            return false;
        }

        int validClipCount = 0;
        int alternativeClipCount = 0;

        foreach (AudioClip clip in _clips)
        {
            if (clip == null)
            {
                continue;
            }

            validClipCount++;
            if (clip != previousClip)
            {
                alternativeClipCount++;
            }
        }

        if (validClipCount == 0)
        {
            return false;
        }

        bool excludePrevious = alternativeClipCount > 0;
        int candidateCount = excludePrevious ? alternativeClipCount : validClipCount;
        int selectedCandidate = UnityEngine.Random.Range(0, candidateCount);

        foreach (AudioClip clip in _clips)
        {
            if (clip == null || (excludePrevious && clip == previousClip))
            {
                continue;
            }

            if (selectedCandidate == 0)
            {
                selectedClip = clip;
                return true;
            }

            selectedCandidate--;
        }

        return false;
    }
}

[CreateAssetMenu(
    fileName = "SfxCatalog",
    menuName = "ALETHEIA/Audio/SFX Catalog"
)]
public sealed class SfxCatalog : ScriptableObject
{
    [SerializeField] private List<SfxEntry> _entries = new List<SfxEntry>();

    private Dictionary<SfxId, SfxEntry> _entryLookup;

    public bool TryGetEntry(SfxId id, out SfxEntry entry)
    {
        if (id == SfxId.None)
        {
            entry = null;
            return false;
        }

        EnsureLookupIsBuilt();
        return _entryLookup.TryGetValue(id, out entry);
    }

    private void OnEnable()
    {
        _entryLookup = null;
    }

    private void OnValidate()
    {
        _entryLookup = null;
    }

    private void EnsureLookupIsBuilt()
    {
        if (_entryLookup != null)
        {
            return;
        }

        _entryLookup = new Dictionary<SfxId, SfxEntry>();

        foreach (SfxEntry entry in _entries)
        {
            if (entry == null || entry.Id == SfxId.None)
            {
                continue;
            }

            if (_entryLookup.ContainsKey(entry.Id))
            {
                Debug.LogWarning(
                    $"[SfxCatalog] Duplicate entry for '{entry.Id}' in catalog '{name}'. " +
                    "Only the first entry will be used.",
                    this
                );
                continue;
            }

            _entryLookup.Add(entry.Id, entry);
        }
    }
}
