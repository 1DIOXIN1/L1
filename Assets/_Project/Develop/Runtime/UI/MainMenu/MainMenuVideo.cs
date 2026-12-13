using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace _Project.Develop.Runtime.UI.MainMenu
{
    [RequireComponent(typeof(RawImage), typeof(VideoPlayer))]
    public sealed class MainMenuVideo : MonoBehaviour
    {
        [SerializeField] private VideoClip opening;
        private VideoPlayer intro, loop;
        private RawImage screen;
        private RenderTexture introBuffer;
        private bool switching;
        private bool showingLoop;
        private void Awake()
        {
            screen = GetComponent<RawImage>();
            screen.raycastTarget = false;
            loop = GetComponent<VideoPlayer>();
            // Keep the existing player and texture for the permanent menu loop.
            intro = transform.parent.gameObject.AddComponent<VideoPlayer>();
            intro.playOnAwake = false;
            intro.clip = opening;
            intro.isLooping = false;
            intro.audioOutputMode = VideoAudioOutputMode.None;
            intro.renderMode = VideoRenderMode.RenderTexture;
            intro.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            loop.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            loop.isLooping = true;
        }

        private void OnEnable()
        {
            switching = showingLoop = false;
            screen.enabled = false;
            Fit();
            introBuffer = new RenderTexture(loop.targetTexture.descriptor);
            intro.targetTexture = introBuffer;
            intro.loopPointReached += OnEnd;
            intro.errorReceived += OnError;
            loop.errorReceived += OnError;
            intro.frameReady += OnFrame;
            loop.frameReady += OnFrame;
            intro.sendFrameReadyEvents = loop.sendFrameReadyEvents = true;
            if (opening) intro.Play();
            else OnEnd(intro);
            if (!switching) loop.Prepare();
        }

        private void OnFrame(VideoPlayer player, long frame)
        {
            if (!isActiveAndEnabled || showingLoop || (player == loop && !switching)) return;
            player.sendFrameReadyEvents = false;
            screen.texture = player.targetTexture;
            screen.enabled = true;
            if (player != loop) return;
            showingLoop = true;
            ReleaseIntro();
        }

        private void OnEnd(VideoPlayer player)
        {
            if (switching || !isActiveAndEnabled) return;
            switching = true;
            // Keep the last intro frame visible until the loop has a decoded frame.
            loop.Play();
        }

        private void OnError(VideoPlayer player, string reason)
        {
            Debug.LogWarning("Menu video: " + reason, this);
            if (player == intro) OnEnd(player);
        }

        private void OnRectTransformDimensionsChange()
        {
            if (screen && isActiveAndEnabled) Fit();
        }

        private void Fit()
        {
            // Centre-crop the full-screen video independently of the overlay UI.
            var size = screen.rectTransform.rect.size;
            if (size.x <= 0 || size.y <= 0) return;
            var target = loop.targetTexture;
            float ratio = size.x * target.height / (size.y * target.width);
            float width = Mathf.Min(1f, ratio);
            float height = Mathf.Min(1f, 1f / ratio);
            screen.uvRect = new Rect((1f - width) * .5f, (1f - height) * .5f, width, height);
        }

        private void ReleaseIntro()
        {
            intro.Stop();
            intro.targetTexture = null;
            if (introBuffer) Destroy(introBuffer);
            introBuffer = null;
        }

        private void OnDisable()
        {
            intro.loopPointReached -= OnEnd;
            intro.errorReceived -= OnError;
            loop.errorReceived -= OnError;
            intro.frameReady -= OnFrame;
            loop.frameReady -= OnFrame;
            intro.sendFrameReadyEvents = loop.sendFrameReadyEvents = false;
            loop.Stop();
            screen.enabled = false;
            screen.texture = loop.targetTexture;
            ReleaseIntro();
        }

        private void OnDestroy()
        {
            if (intro) Destroy(intro);
        }
    }
}
