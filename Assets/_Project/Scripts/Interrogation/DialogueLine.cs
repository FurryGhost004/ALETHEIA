using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class DialogueLine
{
    [SerializeField] private string _characterName;
    [SerializeField] private Sprite _characterPortrait;
    [TextArea(3, 5)]
    [SerializeField] private string _content;

    [Header("Animation Settings")]
    [Tooltip("Danh sách các Trigger trong Animator sẽ được kích hoạt khi chạy câu thoại này")]
    [SerializeField] private List<string> _animationTriggers = new List<string>();

    [Header("Audio Settings")]
    [Tooltip("Nếu có gán clip: sẽ dừng nhạc cũ (nếu khác) và phát clip này. Để trống sẽ giữ nguyên nhạc đang phát.")]
    [SerializeField] private AudioClip _audioClip;
    [SerializeField] private bool _loopAudio = false;
    [Range(0f, 1f)]
    [SerializeField] private float _audioVolume = 1f;

    public string CharacterName => _characterName;
    public Sprite CharacterPortrait => _characterPortrait;
    public string Content => _content;
    public IReadOnlyList<string> AnimationTriggers => _animationTriggers;

    public AudioClip AudioClip => _audioClip;
    public bool LoopAudio => _loopAudio;
    public float AudioVolume => _audioVolume;

    public DialogueLine(
        string characterName,
        Sprite characterPortrait,
        string content,
        List<string> animationTriggers = null,
        AudioClip audioClip = null,
        bool loopAudio = false,
        float audioVolume = 1f)
    {
        _characterName = characterName;
        _characterPortrait = characterPortrait;
        _content = content;
        _animationTriggers = animationTriggers ?? new List<string>();
        _audioClip = audioClip;
        _loopAudio = loopAudio;
        _audioVolume = audioVolume;
    }
}