using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

internal sealed class SpatialBackchannelParticles
{
    private const int ParticleCount = 1350;
    private const int HoldCount = 900;
    private static readonly int ShapeProperty = Shader.PropertyToID("_CueShape");
    private const float ContinueRippleWidth = 1.4f;
    // Centre of the seat mound, and the head of someone reclined in its hollow against the raised
    // head rest with their feet toward +z, both in room space. The surface shader repeats these points.
    public static readonly Vector3 Seat = new Vector3(0.18f, 0f, 0.65f);
    // Where a gaze about 50 degrees above the horizon from the reclined head meets the canopy.
    private static readonly Vector3 NoticeGaze = new Vector3(0.18f, 3.6f, 2.4f);
    public static readonly Vector3 Listener =new Vector3(0.18f, 0.94f, 0.13f);

    private static readonly Vector3 AcknowledgePool = new Vector3(0.18f, 0.5f, 0.65f);

    private struct Anchor
    {
        public Vector3 Position;
        public Vector3 Inward;
        public Vector3 Drift;
        public float Clearance;
        public float Size;
        public float Phase;
        public float Opacity;
        public float FrontWeight;
    }

    // SpatialBackchannelRoom has 99 latitude rings between two poles.
    private const int Columns = 144;
    private const int Rows = 99;
    private readonly Vector3[] shell;
    private readonly Anchor[] anchors = new Anchor[ParticleCount];
    private readonly Anchor[] holdAnchors = new Anchor[HoldCount];
    private const int EmbraceCount = 810;
    private readonly ParticleSystem.Particle[] frame = new ParticleSystem.Particle[Mathf.Max(ParticleCount + EmbraceCount, HoldCount)];
    private readonly ParticleSystem emitter;
    private readonly Material material;

    public SpatialBackchannelParticles(Transform room, Mesh mesh, Shader shader)
    {
        if (mesh.vertexCount == Rows * Columns + 2)
            shell = mesh.vertices;
        SampleRoom(mesh, anchors, 36);
        SampleRoom(mesh, holdAnchors, 73, 0.95f);
        // Distribute the quiet cue through the interior, leaving space around the headset.
        var centre = new Vector3(0.18f, 1.95f, 0.13f);
        var random = new System.Random(74);
        for (int i = 0; i < holdAnchors.Length; i++)
        {
            ref Anchor dust = ref holdAnchors[i];
            // A deep peripheral band keeps the central viewing volume open.
            float radius = Mathf.Lerp(0.63f, 0.96f, Mathf.Sqrt(Range(random, 0f, 1f)));
            dust.Position = Vector3.Lerp(centre, dust.Position, radius);
            Vector3 direction = (dust.Position - Listener).normalized;
            float focus = Mathf.Max(direction.z, Vector3.Dot(direction, (NoticeGaze - Listener).normalized));
            dust.FrontWeight = 1f - 0.70f * Mathf.SmoothStep(0f, 1f, (focus - 0.76f) / 0.22f);
            dust.Size *= Mathf.Lerp(1.08f, 1.33f, radius);
        }

        var root = new GameObject("Floating Surface Particles");
        root.SetActive(false);
        root.transform.SetParent(room, false);
        emitter = root.AddComponent<ParticleSystem>();

        var main = emitter.main;
        main.playOnAwake = false;
        main.useUnscaledTime = true;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = frame.Length;
        var emission = emitter.emission;
        emission.enabled = false;

        material = new Material(shader);
        var renderer = root.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sortMode = ParticleSystemSortMode.Distance;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        root.SetActive(true);
        emitter.Play(false);
    }

    public void SetShape(ListeningCue cue) => material.SetFloat(ShapeProperty, (float)cue);

    // The room shader uses the same coordinates and coverage so its light follows these particles.
    public void Draw(ListeningCue cue, Vector4 wave, float elapsed)
    {
        int count = 0;
        var points = cue == ListeningCue.Hold ? holdAnchors : anchors;
        // Reuse the surface samples occupied by the moving flecks for the early wall light.
        bool showWalls = cue == ListeningCue.Acknowledge && wave.z > -2.8f;
        int total = points.Length + (showWalls && shell != null ? EmbraceCount : 0);
        for (int i = 0; i < total; i++)
        {
            ref readonly Anchor anchor = ref points[i < points.Length ? i : i - points.Length];
            Vector3 p = anchor.Position;
            float jitter = (anchor.Phase - 0.5f) * 0.26f;
            if (cue != ListeningCue.Acknowledge && anchor.FrontWeight <= 0f) continue;
            float intensity;
            float size;
            float rotation;
            Vector3 position;
            var color = new Color32(255, 235, 211, 255);

            switch (cue)
            {
                case ListeningCue.Hold:
                {
                    float angle = anchor.Phase * 2f * Mathf.PI;
                    float t = elapsed * (0.38f + 0.64f * anchor.Clearance);
                    float wander = Mathf.Sin(t + angle);
                    float bob = Mathf.Sin(t * 0.77f + angle * 3f);
                    intensity = anchor.FrontWeight * wave.w * (0.39f + 0.06f * bob);
                    position = p + anchor.Drift * (0.45f * wander) + Vector3.up * (0.075f * bob)
                        + anchor.Inward * (0.10f * Mathf.Cos(t * 0.61f + angle));
                    size = anchor.Size;
                    rotation = 0f;
                    break;
                }
                case ListeningCue.Notice:
                {
                    // A pleased "oh": the lights perk up and the lift opens outward. Nothing moves
                    // toward the listener, which read as looming.
                    // It starts where the reclined listener is looking, on the canopy ahead and above,
                    // and spreads from there over the upper walls, so all of it happens in view.
                    if (p.y <= 0.7f) continue;
                    float distance = (NoticeGaze - p).magnitude;
                    float coverage = Mathf.SmoothStep(0f, 1f, (p.y - 0.7f) / 0.8f)
                        * anchor.FrontWeight;
                    float offset = (wave.x - distance + jitter) / wave.z;
                    float band = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Abs(offset));
                    float lifted = Mathf.SmoothStep(0f, 1f, offset + 0.5f);
                    intensity = coverage * wave.w * Mathf.Max(0.9f * band, 0.5f * lifted);
                    position = p + anchor.Inward * (anchor.Clearance * (0.75f + 0.20f * lifted))
                        + Vector3.ProjectOnPlane(Vector3.up, anchor.Inward) * (0.22f * lifted);
                    size = anchor.Size * Mathf.Lerp(1.05f, 1.35f, lifted);
                    rotation = 0f;
                    color = new Color32(255, 224, 186, 255);
                    break;
                }
                case ListeningCue.Acknowledge:
                {
                    if (showWalls && (i >= ParticleCount || ((shell == null || i >= EmbraceCount) && p.y >= 2.2f)))
                    {
                        // Illuminate fixed points on the curved shell in succession, never in free fall.
                        if (p.y < 0.65f) continue;
                        float level = p.y - 0.34f * new Vector2(p.x, p.z).magnitude;
                        float gap = Mathf.Abs(level + 2f * jitter - wave.z);
                        float glow = 1f - Mathf.SmoothStep(0f, 1f, gap / 1.32f);
                        intensity = wave.w * glow * 0.86f * Mathf.SmoothStep(0f, 1f, (p.y - 0.65f) / 0.9f);
                        position = p + anchor.Inward * 0.085f;
                        size = anchor.Size * 1.85f;
                        rotation = 0f;
                        color = new Color32(255, 208, 160, 255);
                        break;
                    }
                    if (shell != null && i < EmbraceCount)
                    {
                        // Stagger the streams so the walls still glow when the first flecks rise.
                        float side = (i & 1) == 0 ? -1f : 1f;
                        float layer = (anchor.Clearance - 0.16f) / 0.51f;
                        float spread = Mathf.Repeat(i * 0.618034f, 1f);
                        float t = elapsed - 2.52f * anchor.Phase;
                        if (t < 0f) continue;
                        float travel = 2.15f + 0.38f * layer;
                        float progress = Mathf.Clamp01(t / travel);
                        float lift = Mathf.SmoothStep(0f, 1f, (t - travel + 0.19f) / 1.06f);
                        float column = 36f - side * (3f + 25f * spread);
                        // Begin on the lower walls, leaving the overhead view clear.
                        float row = Mathf.Lerp(50f + 10f * layer, 10f + 3f * spread, progress);
                        Vector3 surface = ShellPoint(row, column);
                        Vector3 inward = (new Vector3(0f, 1.55f, 0f) - surface).normalized;
                        Vector3 path = surface + inward * (0.12f + 0.46f * layer);
                        float settle = Mathf.SmoothStep(0f, 1f, (t - travel - 0.28f) / 2.1f);
                        float reach = spread + 0.38f * settle;
                        Vector3 embrace = Listener + new Vector3(
                            side * (0.14f + 1.27f * Mathf.Sin(1.85f * reach)),
                            0.22f + 1.18f * layer + 0.26f * (anchor.Phase - settle),
                            1.95f - 1.68f * reach + 0.38f * (layer - 0.5f));
                        position = Vector3.Lerp(path, embrace, lift) + anchor.Drift * (0.24f + 1.24f * lift);
                        float visible = Mathf.SmoothStep(0f, 1f, t / 0.72f);
                        intensity = visible * wave.w * Mathf.Lerp(0.34f, 0.45f, lift);
                        size = anchor.Size * Mathf.Lerp(1.32f, 1.06f, lift);
                        rotation = 0f;
                        color = new Color32(255, 208, 160, 255);
                        break;
                    }
                    // Keep a layer of warmth on the floor around the seat.
                    if (p.y >= 2.2f) continue;
                    float seatDistance = new Vector2(p.x - Seat.x, p.z - Seat.z).magnitude;
                    Vector3 toPool = AcknowledgePool - p;
                    float distance = toPool.magnitude;
                    float coverage = (1f - Mathf.SmoothStep(0f, 1f, (p.y - 1.2f) / 1f))
                        * Mathf.SmoothStep(0f, 1f, (seatDistance - 0.35f) / 0.4f);
                    float offset = (distance - wave.x + jitter) / 0.9f;
                    float band = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Abs(offset));
                    float passed = Mathf.SmoothStep(0f, 1f, offset + 0.5f);
                    float pooled = passed * (1f - Mathf.SmoothStep(0f, 1f, (distance - 1.2f) / 2.4f));
                    intensity = coverage * wave.w * Mathf.Max(0.8f * band, pooled);
                    position = p + anchor.Inward * (anchor.Clearance * 0.4f)
                        + Vector3.ProjectOnPlane(toPool / Mathf.Max(distance, 0.01f), anchor.Inward) * (0.35f * passed);
                    size = anchor.Size * 2.0f;
                    rotation = 0f;
                    color = new Color32(255, 208, 160, 255);
                    break;
                }
                default:
                {
                    // Continue stays quiet: a faint resting breath (wave.z) and one soft ripple (wave.w)
                    // that climbs the walls away from the listener. It runs through the walls the
                    // reclined listener can see but leaves the canopy at the centre of their gaze dark.
                    if (p.y <= 0.9f || p.y >= 4f) continue;
                    Vector3 fromListener = p - Listener;
                    float coordinate = fromListener.magnitude;
                    float coverage = Mathf.SmoothStep(0f, 1f, (p.y - 0.9f) / 0.7f)
                        * (1f - Mathf.SmoothStep(0f, 1f, (p.y - 3.0f) / 1.0f))
                        * anchor.FrontWeight;
                    float ripple = wave.w * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Abs(wave.x - coordinate + jitter) / ContinueRippleWidth));
                    intensity = coverage * (0.20f * wave.z + 0.46f * ripple);
                    Vector3 outward = fromListener / Mathf.Max(coordinate, 0.01f) * 0.26f;
                    position = p + anchor.Inward * (anchor.Clearance * (0.62f + 0.16f * wave.z + 0.22f * ripple))
                        + Vector3.ProjectOnPlane(outward, anchor.Inward) * ripple + anchor.Drift * (0.2f * wave.z);
                    size = anchor.Size * 1.35f;
                    rotation = (anchor.Phase - 0.5f) * 20f;
                    break;
                }
            }

            float opacity = intensity * anchor.Opacity;
            if (opacity <= 0.004f)
                continue;

            frame[count++] = new ParticleSystem.Particle
            {
                position = position,
                startSize = size,
                rotation = rotation,
                startColor = new Color32(color.r, color.g, color.b, (byte)(255f * opacity)),
                randomSeed = (uint)(i + 1),
                startLifetime = 1f,
                remainingLifetime = 1f
            };
        }
        emitter.SetParticles(frame, count);
    }

    private Vector3 ShellPoint(float row, float column)
    {
        int r = (int)row;
        int c = (int)column;
        int start = 1 + (r - 1) * Columns + c;
        int next = start + Columns;
        return Vector3.Lerp(Vector3.Lerp(shell[start], shell[start + 1], column - c),
            Vector3.Lerp(shell[next], shell[next + 1], column - c), row - r);
    }

    public void Clear()
    {
        if (emitter != null)
            emitter.Clear(false);
    }

    public void Destroy()
    {
        if (emitter != null)
            Object.Destroy(emitter.gameObject);
        Object.Destroy(material);
    }

    private static void SampleRoom(Mesh mesh, Anchor[] anchors, int seed, float minHeight = float.NegativeInfinity)
    {
        Vector3[] vertices = mesh.vertices;
        Vector3[] normals = mesh.normals;
        int[] triangles = mesh.triangles;
        var areas = new float[triangles.Length / 3];
        float totalArea = 0f;
        for (int i = 0; i < areas.Length; i++)
        {
            int index = i * 3;
            Vector3 a = vertices[triangles[index]];
            Vector3 b = vertices[triangles[index + 1]];
            Vector3 c = vertices[triangles[index + 2]];
            if ((a.y + b.y + c.y) / 3f >= minHeight)
                totalArea += 0.5f * Vector3.Cross(b - a, c - a).magnitude;
            areas[i] = totalArea;
        }

        // Stratify by triangle area so the dense folds in the room mesh do not attract more particles.
        var random = new System.Random(seed);
        for (int i = 0; i < anchors.Length; i++)
        {
            float sample = (i + Range(random, 0.001f, 0.999f)) / anchors.Length * totalArea;
            int triangle = Array.BinarySearch(areas, sample);
            int index = (triangle < 0 ? ~triangle : triangle) * 3;
            int a = triangles[index];
            int b = triangles[index + 1];
            int c = triangles[index + 2];
            float edge = Mathf.Sqrt(Range(random, 0f, 1f));
            float split = Range(random, 0f, 1f);
            var blend = new Vector3(1f - edge, edge * (1f - split), edge * split);
            Vector3 position = vertices[a] * blend.x + vertices[b] * blend.y + vertices[c] * blend.z;
            Vector3 inward = (normals[a] * blend.x + normals[b] * blend.y + normals[c] * blend.z).normalized;
            if (Vector3.Dot(inward, mesh.bounds.center - position) < 0f)
                inward = -inward;

            var direction = new Vector3(Range(random, -1f, 1f), Range(random, -0.45f, 1f), Range(random, -1f, 1f));
            anchors[i] = new Anchor
            {
                Position = position,
                FrontWeight = Mathf.SmoothStep(0f, 1f, (position.z - Listener.z + 3f) / 2f),
                Inward = inward,
                Drift = Vector3.ProjectOnPlane(direction, inward) * Range(random, 0.18f, 0.43f),
                Clearance = Range(random, 0.16f, 0.67f),
                Size = Mathf.Lerp(0.033f, 0.097f, Mathf.Pow(Range(random, 0f, 1f), 1.45f)),
                Phase = Range(random, 0f, 1f),
                Opacity = Range(random, 0.24f, 0.64f)
            };
        }
    }

    private static float Range(System.Random random, float low, float high)
        => Mathf.Lerp(low, high, (float)random.NextDouble());
}
