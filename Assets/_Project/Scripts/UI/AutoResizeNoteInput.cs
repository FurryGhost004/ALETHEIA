using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class AutoResizeNoteInput : MonoBehaviour
{
    [Header("References")]
    public TMP_InputField inputField;
    public RectTransform textRect;
    public LayoutElement layoutElement;

    [Header("Size Settings")]
    public float minHeight = 80f;
    public float maxHeight = 250f;
    public float extraPadding = 24f;

    private void Start()
    {
        Resize();
        inputField.onValueChanged.AddListener(delegate { Resize(); });
    }

    public void Resize()
    {
        if (inputField == null || inputField.textComponent == null || layoutElement == null)
            return;

        Canvas.ForceUpdateCanvases();

        float preferredTextHeight = inputField.textComponent.preferredHeight;
        float targetHeight = preferredTextHeight + extraPadding;

        targetHeight = Mathf.Clamp(targetHeight, minHeight, maxHeight);

        layoutElement.minHeight = targetHeight;
        layoutElement.preferredHeight = targetHeight;

        LayoutRebuilder.ForceRebuildLayoutImmediate(transform as RectTransform);

        RectTransform parentRect = transform.parent as RectTransform;
        if (parentRect != null)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(parentRect);
        }
    }
}