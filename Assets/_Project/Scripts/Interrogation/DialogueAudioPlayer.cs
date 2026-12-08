using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class DialogueAudioPlayer : MonoBehaviour
{
    public static DialogueAudioPlayer Instance { get; private set; }

    [SerializeField] private AudioSource _audioSource;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        if (_audioSource == null)
            _audioSource = GetComponent<AudioSource>();

        _audioSource.playOnAwake = false;
    }

    public void HandleDialogueAudio(AudioClip newClip, bool loop = false, float volume = 1f)
    {
        // Không có trigger âm thanh ở câu thoại này -> giữ nguyên nhạc đang chạy
        if (newClip == null)
            return;

        // Nếu đang phát đúng clip này rồi thì không cắt ngang (trừ khi bạn muốn phát lại từ đầu)
        if (_audioSource.isPlaying && _audioSource.clip == newClip)
        {
            _audioSource.loop = loop;
            _audioSource.volume = volume;
            return;
        }

        // Gặp audio trigger mới -> dừng âm thanh hiện tại và bật âm thanh mới
        _audioSource.Stop();
        _audioSource.clip = newClip;
        _audioSource.loop = loop;
        _audioSource.volume = volume;
        _audioSource.Play();
    }

    public void StopAudio()
    {
        _audioSource.Stop();
        _audioSource.clip = null;
    }
}