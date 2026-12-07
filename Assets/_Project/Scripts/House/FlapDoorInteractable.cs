using System.Collections;
using UnityEngine;

public class FlapDoorInteractable : Interactable
{
    public enum FlapDirection
    {
        OpenDownwards, // Gập xuống dưới (Cửa lò nướng, cửa lò vi sóng)
        OpenUpwards,   // Gập ngược lên trên (Nắp bồn cầu, nắp rương, nắp thùng rác)
        CustomAxis     // Trục xoay tự chỉnh
    }

    [Header("Flap Settings")]
    [SerializeField] private float _openAngle = 90f;
    [SerializeField] private float _openSpeed = 3f;
    [SerializeField] private FlapDirection _flapDirection = FlapDirection.OpenDownwards;

    [Header("Custom Settings (If FlapDirection = CustomAxis)")]
    [SerializeField] private Vector3 _customRotationAxis = Vector3.right;

    [Header("Interaction SFX")]
    [SerializeField] private SfxId _openSfxId = SfxId.None;
    [SerializeField] private SfxId _closeSfxId = SfxId.None;
    [SerializeField, Range(0f, 2f)] private float _sfxVolumeMultiplier = 1f;
    [SerializeField, Range(0.5f, 2f)] private float _sfxPitchMultiplier = 1f;

    private bool _isOpen;
    private bool _isRotating;
    private Quaternion _closedRotation;
    private Quaternion _openRotation;

    private void Awake()
    {
        _closedRotation = transform.localRotation;
        Vector3 axis = GetRotationAxis();
        _openRotation = _closedRotation * Quaternion.Euler(axis * _openAngle);
    }

    private void Start()
    {
    }

    public override void Interact()
    {
        if (_isRotating) return;

        _isOpen = !_isOpen;
        Quaternion targetRotation = _isOpen ? _openRotation : _closedRotation;
        StartCoroutine(RotateFlapRoutine(targetRotation));
    }

    private void PlayInteractionSfx()
    {
        SfxId sfxId = _isOpen ? _openSfxId : _closeSfxId;
        if (sfxId == SfxId.None)
        {
            return;
        }

        AudioManager audioManager = AudioManager.Instance;
        if (audioManager == null)
        {
            return;
        }

        audioManager.PlaySfx3D(
            sfxId,
            transform.position,
            _sfxVolumeMultiplier,
            _sfxPitchMultiplier
        );
    }

    private Vector3 GetRotationAxis()
    {
        return _flapDirection switch
        {
            FlapDirection.OpenDownwards => Vector3.right,  // Trục +X (Gập xuống)
            FlapDirection.OpenUpwards => Vector3.left,     // Trục -X (Gập lên)
            FlapDirection.CustomAxis => _customRotationAxis.normalized,
            _ => Vector3.right
        };
    }

    private IEnumerator RotateFlapRoutine(Quaternion targetRotation)
    {
        _isRotating = true;
        bool hasTriggeredSfx = false;

        while (Quaternion.Angle(transform.localRotation, targetRotation) > 0.01f)
        {
            Quaternion previousRotation = transform.localRotation;

            transform.localRotation = Quaternion.Slerp(
                transform.localRotation,
                targetRotation,
                Time.deltaTime * _openSpeed
            );

            if (!hasTriggeredSfx &&
                Quaternion.Angle(previousRotation, transform.localRotation) > 0.0001f)
            {
                hasTriggeredSfx = true;
                PlayInteractionSfx();
            }

            yield return null;
        }

        transform.localRotation = targetRotation;
        _isRotating = false;
    }
}
