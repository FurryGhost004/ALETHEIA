using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInteraction : MonoBehaviour
{
    [SerializeField] private Camera _camera;
    [SerializeField] private float _interactDistance = 3f;
    [SerializeField] private LayerMask _interactionLayer = ~0;
    [SerializeField] private LayerMask _obstacleLayer; // Layer của tường hoặc vật cản chắn tầm nhìn

    private Interactable _currentInteractable;
    private IInteractable _currentIInteractable;

    private void Awake()
    {
        if (_camera == null)
        {
            _camera = Camera.main;
        }
    }

    private void Update()
    {
        UpdateInteractPrompt();

        // Chỉ dùng fallback phím E nếu bạn chưa nối sự kiện OnInteract qua PlayerInput Unity Events
        if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
        {
            TryInteract();
        }
    }

    private void UpdateInteractPrompt()
    {
        if (_camera == null) _camera = Camera.main;
        if (_camera == null)
        {
            ClearPrompt();
            return;
        }

        Ray ray = new Ray(_camera.transform.position, _camera.transform.forward);

        if (Physics.Raycast(ray, out RaycastHit hit, _interactDistance, _interactionLayer, QueryTriggerInteraction.Collide))
        {
            float distanceToTarget = hit.distance;

            // Kiểm tra vật cản nằm giữa camera và vật thể
            if (_obstacleLayer.value != 0 &&
                Physics.Raycast(_camera.transform.position, ray.direction, distanceToTarget, _obstacleLayer, QueryTriggerInteraction.Ignore))
            {
                ClearPrompt();
                return;
            }

            // Ưu tiên kiểm tra IInteractable (nếu dùng interface)
            IInteractable iInteractable = hit.collider.GetComponentInParent<IInteractable>();
            if (iInteractable != null)
            {
                if (!iInteractable.CanInteract)
                {
                    ClearPrompt();
                    return;
                }

                _currentIInteractable = iInteractable;
                _currentInteractable = null;
                InteractPromptUI.Instance?.Show();
                return;
            }

            // Hỗ trợ component Interactable (nếu script cửa kế thừa Interactable)
            Interactable interactable = hit.collider.GetComponentInParent<Interactable>();
            if (interactable != null)
            {
                _currentInteractable = interactable;
                _currentIInteractable = null;
                InteractPromptUI.Instance?.Show();
                return;
            }
        }

        ClearPrompt();
    }

    private void ClearPrompt()
    {
        _currentInteractable = null;
        _currentIInteractable = null;
        InteractPromptUI.Instance?.Hide();
    }

    public void OnInteract(InputAction.CallbackContext context)
    {
        if (context.performed)
        {
            TryInteract();
        }
    }

    public void TryInteract()
    {
        if (_currentIInteractable != null)
        {
            if (_currentIInteractable.CanInteract)
            {
                _currentIInteractable.Interact();
            }
            return;
        }

        if (_currentInteractable != null)
        {
            _currentInteractable.Interact();
        }
    }
}