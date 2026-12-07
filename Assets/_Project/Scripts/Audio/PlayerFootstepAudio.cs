using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public sealed class PlayerFootstepAudio : MonoBehaviour
{
    [Header("Footstep Timing")]
    [SerializeField, Min(0.1f)] private float _stepDistance = 1.8f;
    [SerializeField, Min(0f)] private float _minimumMovementPerFrame = 0.001f;
    [SerializeField, Min(0.1f)] private float _teleportDistanceThreshold = 2.5f;
    [SerializeField, Min(0f)] private float _idleResetDelay = 0.3f;

    [Header("Playback")]
    [SerializeField] private SfxId _footstepSfx = SfxId.Footstep;
    [SerializeField, Range(0f, 2f)] private float _volumeMultiplier = 1f;

    private CharacterController _characterController;
    private Vector3 _previousPosition;
    private float _distanceSinceLastStep;
    private float _idleElapsedTime;
    private bool _hasPositionSample;

    private void Awake()
    {
        _characterController = GetComponent<CharacterController>();
    }

    private void OnEnable()
    {
        ResetTracking();
    }

    private void LateUpdate()
    {
        Vector3 currentPosition = transform.position;

        if (!_hasPositionSample)
        {
            _previousPosition = currentPosition;
            _hasPositionSample = true;
            return;
        }

        Vector3 displacement = currentPosition - _previousPosition;
        _previousPosition = currentPosition;

        if (Time.timeScale <= 0f ||
            _characterController == null ||
            !_characterController.enabled ||
            !_characterController.isGrounded)
        {
            ResetStepProgress();
            return;
        }

        Vector3 horizontalDisplacement = Vector3.ProjectOnPlane(displacement, Vector3.up);
        float horizontalDistance = horizontalDisplacement.magnitude;

        if (horizontalDistance >= _teleportDistanceThreshold)
        {
            ResetStepProgress();
            return;
        }

        if (horizontalDistance < _minimumMovementPerFrame)
        {
            _idleElapsedTime += Time.unscaledDeltaTime;
            if (_idleElapsedTime >= _idleResetDelay)
            {
                _distanceSinceLastStep = 0f;
            }

            return;
        }

        _idleElapsedTime = 0f;
        _distanceSinceLastStep += horizontalDistance;

        if (_distanceSinceLastStep < _stepDistance)
        {
            return;
        }

        _distanceSinceLastStep %= _stepDistance;

        AudioManager audioManager = AudioManager.Instance;
        if (audioManager != null)
        {
            audioManager.PlaySfx3D(
                _footstepSfx,
                transform.position,
                _volumeMultiplier
            );
        }
    }

    private void ResetTracking()
    {
        _previousPosition = transform.position;
        _hasPositionSample = true;
        ResetStepProgress();
    }

    private void ResetStepProgress()
    {
        _distanceSinceLastStep = 0f;
        _idleElapsedTime = 0f;
    }
}
