using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public class SceneLoader : SingletonBase<SceneLoader>
{
    [SerializeField] private LoadingPanelUI _loadingPanelPrefab;

    public static bool IsLoading { get; private set; }
    private LoadingPanelUI _panel;
    private EventSystem _blockedEvents;
    private bool _ownsTransition;
    private string _currentCaseId;

    private void Start()
    {
        if (Instance == this) EnsurePanel();
    }

    private void EnsurePanel()
    {
        if (_panel != null || _loadingPanelPrefab == null) return;
        _panel = Instantiate(_loadingPanelPrefab, transform);
        _panel.gameObject.SetActive(false);
    }

    public void LoadScene(string sceneName)
    {
        TryLoad(sceneName);
    }

    private static string MessageFor(string sceneName)
    {
        string message = "Opening case files...";
        if (sceneName == GameConstants.SCENE_COURT_TRIAL) message = "Preparing the trial...";
        if (sceneName == GameConstants.SCENE_MAIN_MENU) message = "Returning to main menu...";
        return message;
    }

    public bool TryLoad(string sceneName, string message = null, Action prepare = null,
        Action beforeStart = null, Action afterStart = null)
    {
        if (IsLoading || !isActiveAndEnabled) return false;
        if (string.IsNullOrWhiteSpace(sceneName) || !Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError($"[SceneLoader] Scene unavailable: '{sceneName}'. Check Build Profiles.");
            return false;
        }

        return BeginTransition(() => sceneName, message ?? MessageFor(sceneName), prepare,
            beforeStart, afterStart, null);
    }

    // The destination for a saved game is only known after reading the selected slot.
    public bool BeginTransition(Func<string> resolveScene, string message, Action prepare,
        Action beforeStart, Action afterStart, Action onFailure)
    {
        if (IsLoading || !isActiveAndEnabled) return false;
        IsLoading = _ownsTransition = true;
        try
        {
            EnsurePanel();
            if (_panel != null) _panel.Show(message);
            BlockUI();
            StartCoroutine(Transition(resolveScene, prepare, beforeStart, afterStart, onFailure));
            return true;
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            Release();
            return false;
        }
    }

    private IEnumerator Transition(Func<string> resolveScene, Action prepare, Action beforeStart,
        Action afterStart, Action onFailure)
    {
        double shownAt = Time.realtimeSinceStartupAsDouble;
        AsyncOperation operation = null;
        bool activated = false;
        Exception failure = null;
        void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single ||
                (!string.Equals(scene.name, _currentCaseId, StringComparison.OrdinalIgnoreCase) &&
                 !string.Equals(scene.path, _currentCaseId, StringComparison.OrdinalIgnoreCase))) return;
            activated = true;
            try
            {
                BlockUI();
                if (failure == null) beforeStart?.Invoke();
            }
            catch (Exception error) { failure = error; }
        }

        SceneManager.sceneLoaded += OnLoaded;
        try
        {
            if (_panel != null)
            {
                yield return _panel.Fade(0f, 1f, 0.25f);
                // Resume next frame so the opaque 0% state reaches the display first.
                yield return null;
            }

            try
            {
                _currentCaseId = resolveScene();
                if (string.IsNullOrWhiteSpace(_currentCaseId) ||
                    !Application.CanStreamedLevelBeLoaded(_currentCaseId))
                    throw new InvalidOperationException($"Scene unavailable: '{_currentCaseId}'.");
                operation = SceneManager.LoadSceneAsync(_currentCaseId);
                if (operation == null) throw new InvalidOperationException("Scene load did not start.");
                operation.allowSceneActivation = false;
            }
            catch (Exception error) { failure = error; }

            if (operation != null)
            {
                while (operation.progress < 0.9f)
                {
                    if (_panel != null) _panel.SetProgressTarget(operation.progress);
                    yield return null;
                }
                if (_panel != null) _panel.SetProgressTarget(0.9f);
                try { prepare?.Invoke(); }
                catch (Exception error) { failure = error; }
                // Allow deferred Destroy of old progress managers before destination Awake.
                yield return null;
                operation.allowSceneActivation = true;
                yield return operation;
                yield return null; // Destination Start methods run before the final restore pass.

                try
                {
                    if (!activated) throw new InvalidOperationException("Scene activation was not observed.");
                    if (failure == null)
                    {
                        afterStart?.Invoke();
                        EventBus.Publish(new SceneReadyEvent(_currentCaseId));
                        if (afterStart != null) NotifySceneRestored();
                    }
                }
                catch (Exception error) { failure = error; }

            }

            if (failure != null)
            {
                Debug.LogException(failure);
                if (_panel != null)
                {
                    _panel.ShowError();
                    yield return new WaitForSecondsRealtime(2f);
                }
            }
            else if (_panel != null)
            {
                while (Time.realtimeSinceStartupAsDouble - shownAt < 2.0)
                    yield return null;
                _panel.SetProgressTarget(1f);
                while (!_panel.ProgressComplete) yield return null;
                yield return new WaitForSecondsRealtime(0.3f);
            }
            if (_panel != null) yield return _panel.Fade(1f, 0f, 0.35f);
        }
        finally
        {
            SceneManager.sceneLoaded -= OnLoaded;
            if (operation != null) operation.allowSceneActivation = true;
            Release();
            if (failure != null) onFailure?.Invoke();
        }
    }

    private void BlockUI()
    {
        var events = EventSystem.current;
        if (events == null || !events.enabled) return;
        events.enabled = false;
        _blockedEvents = events;
    }

    private void Release()
    {
        if (!_ownsTransition) return;
        if (_panel != null) _panel.gameObject.SetActive(false);
        if (_blockedEvents != null) _blockedEvents.enabled = true;
        _blockedEvents = null;
        IsLoading = _ownsTransition = false;
    }

    protected override void OnDestroy()
    {
        Release();
        base.OnDestroy();
    }

    public void NotifySceneRestored()
    {
        EventBus.Publish(new SceneRestoredEvent(_currentCaseId));
    }
}
