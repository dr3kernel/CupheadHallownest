#if UNITY_WEBGL && !UNITY_EDITOR
using UnityEngine;
using UnityEngine.Video;

internal sealed class HorizonWebGLVideoPlayer : CinematicVideoPlayer
{
    private const string TextureProperty = "_MainTex";
    private const float Timeout = 30f;
    private readonly VideoPlayer player;
    private readonly Material material;
    private readonly Texture originalTexture;
    private float deadline;
    private bool preparing = true;
    private bool requested;
    private bool started;
    private bool finished;
    private float volume;

    public HorizonWebGLVideoPlayer(CinematicVideoPlayerConfig config) : base(config)
    {
        material = config.MeshRenderer.material;
        originalTexture = material.GetTexture(TextureProperty);
        player = config.MeshRenderer.gameObject.AddComponent<VideoPlayer>();
        player.playOnAwake = false;
        player.renderMode = VideoRenderMode.MaterialOverride;
        player.targetMaterialRenderer = config.MeshRenderer;
        player.targetMaterialProperty = TextureProperty;
        player.source = VideoSource.Url;
        player.url = Application.streamingAssetsPath.TrimEnd('/') + "/Cinematics/" +
                     System.Uri.EscapeDataString(config.VideoReference.VideoFileName) + ".webm";
        player.audioOutputMode = VideoAudioOutputMode.Direct;
        player.controlledAudioTrackCount = 1;
        player.EnableAudioTrack(0, true);
        Volume = config.ImplicitVolume;
        player.prepareCompleted += Prepared;
        player.started += Started;
        player.loopPointReached += ReachedEnd;
        player.errorReceived += OnError;
        deadline = Time.realtimeSinceStartup + Timeout;
        player.Prepare();
    }

    public override bool IsLoading => preparing;

    public override bool IsPlaying => requested && !finished;

    public override bool IsLooping
    {
        get => player.isLooping;
        set => player.isLooping = value;
    }

    public override float CurrentTime => (float)player.time;

    public override float Volume
    {
        get => volume;
        set
        {
            volume = Mathf.Clamp01(value);
            player.SetDirectAudioVolume(0, volume);
        }
    }

    public override void Play()
    {
        if (finished) return;
        requested = true;
        if (!preparing) StartPlayback();
    }

    private void StartPlayback()
    {
        deadline = Time.realtimeSinceStartup + Timeout;
        player.Play();
    }

    public override void Update()
    {
        if (!finished && (preparing || (requested && !started)) && Time.realtimeSinceStartup >= deadline)
            OnError(player, "Timed out preparing or starting the video.");
    }

    public override void Stop()
    {
        preparing = false;
        finished = true;
        player.Stop();
    }

    public override void Dispose()
    {
        player.prepareCompleted -= Prepared;
        player.started -= Started;
        player.loopPointReached -= ReachedEnd;
        player.errorReceived -= OnError;
        Stop();
        Object.Destroy(player);
        if (material != null) material.SetTexture(TextureProperty, originalTexture);
    }

    private void Prepared(VideoPlayer source)
    {
        if (finished) return;
        preparing = false;
        Debug.Log("HORIZON_VIDEO_PREPARED=" + Config.VideoReference.VideoFileName);
        if (requested) StartPlayback();
    }

    private void Started(VideoPlayer source)
    {
        started = true;
        Debug.Log("HORIZON_VIDEO_STARTED=" + Config.VideoReference.VideoFileName);
    }

    private void ReachedEnd(VideoPlayer source)
    {
        if (!source.isLooping) finished = true;
    }

    private void OnError(VideoPlayer source, string message)
    {
        if (finished) return;
        Debug.LogError("HORIZON_VIDEO_FAILED=" + Config.VideoReference.VideoFileName + " " + message);
        Stop();
    }
}
#endif
