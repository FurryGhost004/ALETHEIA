
using UnityEngine;
using UnityEngine.Video;
using UnityEngine.UI;

public class EndingVideoController : MonoBehaviour
{
    [Header("Ending Video")]
    [SerializeField] private GameObject endingVideoPanel;
    [SerializeField] private VideoPlayer videoPlayer;

    [Header("Final Result")]
    [SerializeField] private GameObject finalResultPanel;

    [Header("Video Controls")]
    [SerializeField] private GameObject timelineContainer;
    [SerializeField] private Slider seekSlider;

    [Header("Timeline Settings")]
    [SerializeField] private float hideDelay = 3f;

    private bool isEndingActive;
    private bool isTransitioning;
    private bool isSeeking;
    private bool isVideoFinished;

    private float lastMouseMoveTime;
    private Vector3 lastMousePosition;

    private void Awake()
    {
        videoPlayer.loopPointReached += OnVideoFinished;
        videoPlayer.prepareCompleted += OnVideoPrepared;

        seekSlider.onValueChanged.AddListener(SeekVideo);
    }

    private void Start()
    {
        endingVideoPanel.SetActive(false);
        timelineContainer.SetActive(false);
    }

    private void Update()
    {
        if (SceneLoader.IsLoading) return;
        // Chỉ xử lý input khi đang xem Ending Video
        if (!isEndingActive)
            return;

        // Nhấn Enter để tiếp tục
        if (Input.GetKeyDown(KeyCode.Return) ||
            Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            ContinueToFinalResult();
            return;
        }

        HandleTimelineVisibility();

        // Cập nhật tiến độ video
        if (videoPlayer.isPrepared &&
            videoPlayer.length > 0 &&
            !isSeeking &&
            !isVideoFinished)
        {
            float progress =
                (float)(videoPlayer.time / videoPlayer.length);

            seekSlider.SetValueWithoutNotify(
                Mathf.Clamp01(progress)
            );
        }
    }

    private void HandleTimelineVisibility()
    {
        Vector3 currentMousePosition = Input.mousePosition;

        bool mouseMoved =
            (currentMousePosition - lastMousePosition)
            .sqrMagnitude > 0.1f;

        if (mouseMoved || isSeeking ||
            Input.GetMouseButton(0))
        {
            lastMouseMoveTime = Time.unscaledTime;

            if (!timelineContainer.activeSelf)
                timelineContainer.SetActive(true);
        }
        else if (Time.unscaledTime - lastMouseMoveTime
                 >= hideDelay)
        {
            timelineContainer.SetActive(false);
        }

        lastMousePosition = currentMousePosition;
    }

    public void PlayEndingVideo()
    {
        if (isEndingActive)
            return;

        isEndingActive = true;
        isTransitioning = false;
        isSeeking = false;
        isVideoFinished = false;

        finalResultPanel.SetActive(false);
        endingVideoPanel.SetActive(true);
        timelineContainer.SetActive(false);

        // Cho phép sử dụng chuột
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        lastMousePosition = Input.mousePosition;
        lastMouseMoveTime = Time.unscaledTime;

        seekSlider.SetValueWithoutNotify(0);

        videoPlayer.Stop();
        videoPlayer.Prepare();
    }

    private void OnVideoPrepared(VideoPlayer player)
    {
        if (!isEndingActive)
            return;

        player.time = 0;
        player.Play();
    }

    public void SeekVideo(float value)
    {
        if (!isEndingActive ||
            !videoPlayer.isPrepared ||
            !videoPlayer.canSetTime ||
            videoPlayer.length <= 0)
        {
            return;
        }

        double targetTime = value * videoPlayer.length;

        // Tránh tua vượt quá khung hình cuối
        double frameDuration =
            1.0 / Mathf.Max(1f, videoPlayer.frameRate);

        targetTime = System.Math.Min(
            targetTime,
            System.Math.Max(
                0,
                videoPlayer.length - frameDuration
            )
        );

        videoPlayer.time = targetTime;

        if (isVideoFinished)
        {
            isVideoFinished = false;
            videoPlayer.Play();
        }

        lastMouseMoveTime = Time.unscaledTime;
    }

    public void BeginSeeking()
    {
        if (!isEndingActive)
            return;

        isSeeking = true;
        lastMouseMoveTime = Time.unscaledTime;
    }

    public void EndSeeking()
    {
        isSeeking = false;
        lastMouseMoveTime = Time.unscaledTime;
    }

    private void OnVideoFinished(VideoPlayer player)
    {
        if (!isEndingActive)
            return;

        isVideoFinished = true;

        player.Pause();

        seekSlider.SetValueWithoutNotify(1f);

        // Không tự động chuyển sang Final Result
        // Chờ người chơi nhấn Enter
    }

    public void ContinueToFinalResult()
    {
        if (!isEndingActive || isTransitioning)
            return;

        isTransitioning = true;
        isEndingActive = false;
        isSeeking = false;

        videoPlayer.Stop();

        timelineContainer.SetActive(false);
        endingVideoPanel.SetActive(false);
        finalResultPanel.SetActive(true);
    }

    private void OnDestroy()
    {
        if (videoPlayer != null)
        {
            videoPlayer.loopPointReached -= OnVideoFinished;
            videoPlayer.prepareCompleted -= OnVideoPrepared;
        }

        if (seekSlider != null)
        {
            seekSlider.onValueChanged.RemoveListener(SeekVideo);
        }
    }
}
