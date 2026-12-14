using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class InteractPromptUI : MonoBehaviour
{
    public static InteractPromptUI Instance { get; private set; }

    [SerializeField] private GameObject _promptRoot;
    [SerializeField] private Image _iconImage;
    [SerializeField] private Sprite _defaultIcon;
    [SerializeField] private TextMeshProUGUI _labelText;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        Hide();
    }

    public void Show(string text = "", Sprite customIcon = null)
    {
        if (_promptRoot != null && !_promptRoot.activeSelf)
            _promptRoot.SetActive(true);

        if (_iconImage != null)
        {
            Sprite targetSprite = customIcon != null ? customIcon : _defaultIcon;
            _iconImage.sprite = targetSprite;
            _iconImage.enabled = targetSprite != null;
        }

        if (_labelText != null)
        {
            _labelText.text = text;
            _labelText.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }
    }

    public void Hide()
    {
        if (_promptRoot != null && _promptRoot.activeSelf)
            _promptRoot.SetActive(false);
    }
}