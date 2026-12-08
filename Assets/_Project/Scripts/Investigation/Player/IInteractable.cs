using UnityEngine;

public interface IInteractable
{
    bool CanInteract { get; }
    string PromptText { get; }
    Sprite CustomIcon { get; }
    void Interact();
}