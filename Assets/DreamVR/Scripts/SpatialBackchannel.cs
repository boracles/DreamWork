using UnityEngine;

public sealed class SpatialBackchannel : MonoBehaviour
{
    public const float MaximumOneShotDuration = 4.4f;
    private const float ContinueCycleDuration = 2.8f;
    private const float ContinueRippleDuration = 2.0f;
    public static readonly int CueProperty = Shader.PropertyToID("_ListeningCue");

    private Renderer roomSurface;
    private MaterialPropertyBlock properties;
    private SpatialBackchannelParticles particles;
    private ListeningCue? activeCue;
    private double startedAt;
    private float duration;

    public void Configure(Renderer surface, Mesh mesh, Shader particleShader)
    {
        roomSurface = surface;
        properties = new MaterialPropertyBlock();
        roomSurface.GetPropertyBlock(properties);
        particles = new SpatialBackchannelParticles(surface.transform, mesh, particleShader);
        Clear();
    }

    public void Play(ListeningCue cue, double startTime)
    {
        if (cue == activeCue && (cue == ListeningCue.Continue || cue == ListeningCue.Hold))
            return;

        duration = cue switch
        {
            ListeningCue.Continue => ContinueCycleDuration,
            ListeningCue.Notice => 1.5f,
            ListeningCue.Acknowledge => MaximumOneShotDuration,
            _ => 0f
        };
        activeCue = cue;
        startedAt = startTime;
        particles.SetShape(cue);
        UpdateSurface(cue);
    }

    public void Clear()
    {
        activeCue = null;
        if (roomSurface != null)
            SetCue(Vector4.zero);
        particles?.Clear();
    }

    private void Update()
    {
        if (activeCue is ListeningCue cue)
            UpdateSurface(cue);
    }

    private void UpdateSurface(ListeningCue cue)
    {
        // Sample the scheduled playback clock so a late frame still shows the right phase.
        float elapsed = (float)System.Math.Max(0d, Time.realtimeSinceStartupAsDouble - startedAt);
        bool holds = cue == ListeningCue.Hold;
        bool continues = cue == ListeningCue.Continue;
        if (!holds && !continues && elapsed >= duration)
        {
            Clear();
            return;
        }

        Vector4 wave;
        if (holds)
        {
            // x lets the particles ease off the surface; the surface itself does not respond.
            float rise = Mathf.SmoothStep(0f, 1f, elapsed / 1.6f);
            float fade = Mathf.SmoothStep(0f, 1f, elapsed / 0.9f);
            wave = new Vector4(rise, 0f, 1f, fade);
        }
        else if (continues)
        {
            // z is the resting presence. w is a ripple that leaves the listener once per cycle, slows
            // toward the walls and fades out, with a short rest before the next one.
            float progress = Mathf.Clamp01(elapsed % duration / ContinueRippleDuration);
            float front = Mathf.Lerp(1.8f, 6.2f, 1f - (1f - progress) * (1f - progress));
            float ripple = Mathf.SmoothStep(0f, 1f, progress / 0.22f)
                * (1f - Mathf.SmoothStep(0f, 1f, (progress - 0.40f) / 0.60f));
            float breath = Mathf.SmoothStep(0f, 1f, elapsed / 0.9f);
            wave = new Vector4(front, (float)cue, breath, ripple);
        }
        else if (cue == ListeningCue.Notice)
        {
            // Quick but not sharp: the lift opens outward from the listener in about 0.7 s, then lingers.
            float progress = elapsed / duration;
            float opening = 1f - Mathf.Pow(1f - Mathf.Clamp01(progress / 0.48f), 2f);
            float fade = Mathf.SmoothStep(0f, 1f, progress / 0.12f)
                * (1f - Mathf.SmoothStep(0f, 1f, (progress - 0.58f) / 0.42f));
            wave = new Vector4(Mathf.Lerp(0.2f, 6.6f, opening), (float)cue, 1.5f, fade);
        }
        else
        {
            // Acknowledge is slow on purpose. It fades in over a second while the front (x) takes
            // 2.7 s to come down the walls to the seat, then w carries two soft, wide beats.
            float progress = elapsed / duration;
            float front = Mathf.Lerp(5.6f, 0.5f, Mathf.SmoothStep(0f, 1f, progress / 0.62f));
            float first = (elapsed - 2.85f) / 0.20f;
            float second = (elapsed - 3.35f) / 0.20f;
            float beat = Mathf.Max(Mathf.Exp(-first * first), 0.8f * Mathf.Exp(-second * second));
            float fade = Mathf.SmoothStep(0f, 1f, progress / 0.26f)
                * (1f - Mathf.SmoothStep(0f, 1f, (progress - 0.72f) / 0.28f));
            wave = new Vector4(front, (float)cue, 0.9f, fade * (0.80f + 0.20f * beat));
        }

        SetCue(wave);
        particles.Draw(cue, wave, elapsed);
    }

    private void SetCue(Vector4 cue)
    {
        properties.SetVector(CueProperty, cue);
        roomSurface.SetPropertyBlock(properties);
    }

    private void OnDisable() => Clear();
    private void OnDestroy() => particles?.Destroy();
}
