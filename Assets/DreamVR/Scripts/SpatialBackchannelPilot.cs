using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Keyboard = UnityEngine.InputSystem.Keyboard;
using UnityEngine.SpatialTracking;
using UnityEngine.XR;
using XRDevices = UnityEngine.XR.InputDevices;

public sealed class SpatialBackchannelPilot : MonoBehaviour
{
    private enum Mode { Ready, Recording, Framework, Randomized }

    private const float MinimumInterval = 1.5f;

    [SerializeField] private Renderer roomSurface;
    [SerializeField] private Shader particleShader;
    [SerializeField] private int seed = 36;
    [SerializeField] private bool showListenerStandIn = true;

    private readonly List<double> times = new List<double>();
    private readonly List<ListeningCue> responses = new List<ListeningCue>();
    private SpatialBackchannel backchannel;
    private Mode mode;
    private ListeningCue[] plan;
    private double startedAt;
    private int nextSlot;
    private string status = "Load the sample or mark your own story beats.";
    private bool showControls;
    [SerializeField] private Transform trackingOrigin;
    [SerializeField] private TrackedPoseDriver headPose;
    private bool tracking;
    private bool listenerView;
    private GameObject standIn;
    private bool centered;
    private int previousButtons;

    private void Awake()
    {
        if (headPose == null && Camera.main != null)
            headPose = Camera.main.GetComponent<TrackedPoseDriver>();
        if (headPose == null || headPose.transform.parent == null)
        {
            Debug.LogError("[BackchannelPilot] XR Player needs a tracked Main Camera.", this);
            enabled = false;
            return;
        }
        if (trackingOrigin == null) trackingOrigin = headPose.transform.parent;
        if (roomSurface == null || roomSurface.sharedMaterial == null ||
            !roomSurface.sharedMaterial.HasProperty(SpatialBackchannel.CueProperty))
        {
            Debug.LogError("[BackchannelPilot] Assign the room renderer with its backchannel surface material.", this);
            enabled = false;
            return;
        }

        if (!roomSurface.TryGetComponent<MeshFilter>(out var roomMesh) ||
            roomMesh.sharedMesh == null || !roomMesh.sharedMesh.isReadable ||
            particleShader == null || !particleShader.isSupported)
        {
            Debug.LogError("[BackchannelPilot] Surface particles require a readable room mesh and the particle shader.", this);
            enabled = false;
            return;
        }

        backchannel = gameObject.AddComponent<SpatialBackchannel>();
        backchannel.Configure(roomSurface, roomMesh.sharedMesh, particleShader);
        showControls = !XRSettings.isDeviceActive;
        // Cues run on the real-time clock, so the pilot must keep updating when its window loses focus.
        Application.runInBackground = true;
        if (XRSettings.isDeviceActive)
            StartHeadTracking();
        else
        {
            headPose.enabled = false;
            SetDesktopView(true);
        }

        PreviewOrMark(ListeningCue.Hold);
    }

    private void SetDesktopView(bool listener)
    {
        listenerView = listener;
        var room = roomSurface.transform;
        var position = listener ? SpatialBackchannelParticles.Listener : new Vector3(-0.24f, 1.64f, -4.66f);
        var rotation = listener ? Quaternion.Euler(-50f, 0f, 0f) : Quaternion.Euler(1.389f, 4.071f, 0f);
        headPose.transform.SetPositionAndRotation(room.TransformPoint(position), room.rotation * rotation);
        headPose.GetComponent<Camera>().fieldOfView = listener ? 90f : 49f;
        if (!listener && showListenerStandIn && standIn == null) BuildListenerStandIn();
        if (standIn != null) standIn.SetActive(!listener);
    }

    private void StartHeadTracking()
    {
        if (standIn != null) standIn.SetActive(false);
        showControls = false;
        tracking = true;
        headPose.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        headPose.enabled = true;
        CenterListener();
    }

    private void CenterListener()
    {
        var headset = XRDevices.GetDeviceAtXRNode(XRNode.Head);
        if (!headset.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) || !tracked ||
            !headset.TryGetFeatureValue(CommonUsages.centerEyePosition, out var eye))
            return;

        // Cancel the initial tracking-space offset once, preserving real head movement and pitch.
        trackingOrigin.position = roomSurface.transform.TransformPoint(SpatialBackchannelParticles.Listener)
            - trackingOrigin.TransformVector(eye);
        centered = true;
    }

    private void UpdateTouch()
    {
        if (!centered) CenterListener();
        var right = XRDevices.GetDeviceAtXRNode(XRNode.RightHand);
        var left = XRDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        right.TryGetFeatureValue(CommonUsages.primaryButton, out bool a);
        right.TryGetFeatureValue(CommonUsages.secondaryButton, out bool b);
        left.TryGetFeatureValue(CommonUsages.primaryButton, out bool x);
        left.TryGetFeatureValue(CommonUsages.secondaryButton, out bool y);
        int buttons = (a ? 1 : 0) | (b ? 2 : 0) | (x ? 4 : 0) | (y ? 8 : 0);
        int pressed = buttons & ~previousButtons;
        previousButtons = buttons;
        if ((pressed & 1) != 0) PreviewOrMark(ListeningCue.Continue);
        if ((pressed & 2) != 0) PreviewOrMark(ListeningCue.Notice);
        if ((pressed & 4) != 0) PreviewOrMark(ListeningCue.Acknowledge);
        if ((pressed & 8) != 0) PreviewOrMark(ListeningCue.Hold);
    }

    // A figure lying back in the hollow of the seat mound, where the cues assume the listener is,
    // for judging them from outside. Heights are room heights; x and z are relative to the seat centre.
    private void BuildListenerStandIn()
    {
        standIn = new GameObject("Listener Stand-In");
        var figure = standIn.transform;
        figure.SetParent(roomSurface.transform, false);
        figure.localPosition = SpatialBackchannelParticles.Seat;

        // Joint heights follow the hollow carved into the room mesh: 0.38 under the hips, rising
        // to 0.67 under the shoulders and 0.84 under the head, and falling away past the knees.
        var body = new Color(0.78f, 0.72f, 0.66f);
        Vector3 head = SpatialBackchannelParticles.Listener - SpatialBackchannelParticles.Seat;
        var chest = new Vector3(0f, 0.78f, -0.27f);
        var hips = new Vector3(0f, 0.48f, 0.10f);
        Blob(head, new Vector3(0.19f, 0.22f, 0.22f), body);
        Limb(head + new Vector3(0f, -0.04f, 0.07f), chest, 0.05f, body);
        Limb(hips, chest + new Vector3(0f, -0.02f, 0.06f), 0.13f, body);
        Limb(chest + Vector3.left * 0.18f, chest + Vector3.right * 0.18f, 0.075f, body);
        Limb(hips + Vector3.left * 0.10f, hips + Vector3.right * 0.10f, 0.10f, body);
        for (int side = -1; side <= 1; side += 2)
        {
            var shoulder = chest + new Vector3(0.21f * side, -0.01f, 0f);
            var elbow = new Vector3(0.31f * side, 0.60f, -0.02f);
            var hand = new Vector3(0.22f * side, 0.56f, 0.24f);
            Limb(shoulder, elbow, 0.048f, body);
            Limb(elbow, hand, 0.040f, body);
            Blob(hand, new Vector3(0.085f, 0.06f, 0.10f), body);

            var hip = hips + new Vector3(0.10f * side, 0f, 0.02f);
            var knee = new Vector3(0.17f * side, 0.62f, 0.56f);
            var ankle = new Vector3(0.19f * side, 0.27f, 0.97f);
            Limb(hip, knee, 0.078f, body);
            Limb(knee, ankle, 0.056f, body);
            Blob(ankle + new Vector3(0f, 0.04f, 0.08f), new Vector3(0.10f, 0.22f, 0.10f), body);
        }

        void Blob(Vector3 position, Vector3 scale, Color color)
        {
            Transform part = Part(PrimitiveType.Sphere, color);
            part.localPosition = position;
            part.localScale = scale;
        }

        // A capsule of the given radius running from one joint to the next.
        void Limb(Vector3 from, Vector3 to, float radius, Color color)
        {
            Transform part = Part(PrimitiveType.Capsule, color);
            part.localPosition = (from + to) * 0.5f;
            part.localRotation = Quaternion.FromToRotation(Vector3.up, to - from);
            part.localScale = new Vector3(2f * radius, (to - from).magnitude * 0.5f + radius, 2f * radius);
        }

        Transform Part(PrimitiveType type, Color color)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(figure, false);
            part.GetComponent<Renderer>().material.color = color;
            return part.transform;
        }
    }

    private void Update()
    {
        if (!tracking && XRSettings.isDeviceActive) StartHeadTracking();
        if (tracking) UpdateTouch();
        var keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.tabKey.wasPressedThisFrame) showControls = !showControls;
            if (!tracking && keyboard.vKey.wasPressedThisFrame &&
                (!TryGetComponent<SpatialBackchannelRecorder>(out var capture) || !capture.Running))
                SetDesktopView(!listenerView);
            if (tracking && keyboard.cKey.wasPressedThisFrame) CenterListener();
            if (keyboard.rKey.wasPressedThisFrame) BeginRecording();
            if (keyboard.digit1Key.wasPressedThisFrame) PreviewOrMark(ListeningCue.Continue);
            if (keyboard.digit2Key.wasPressedThisFrame) PreviewOrMark(ListeningCue.Notice);
            if (keyboard.digit3Key.wasPressedThisFrame) PreviewOrMark(ListeningCue.Acknowledge);
            if (keyboard.digit4Key.wasPressedThisFrame) PreviewOrMark(ListeningCue.Hold);
            if (keyboard.f6Key.wasPressedThisFrame) Play(false);
            if (keyboard.f7Key.wasPressedThisFrame) Play(true);
            if (keyboard.escapeKey.wasPressedThisFrame) Stop();
            if (keyboard.f9Key.wasPressedThisFrame) RecordCues();
        }

        // Dropping this file into the recording folder asks for a recording without the keyboard.
        if (Time.frameCount % 30 == 0 && File.Exists(RecordRequest))
        {
            File.Delete(RecordRequest);
            RecordCues();
        }

        if (mode != Mode.Framework && mode != Mode.Randomized)
            return;

        double elapsed = Time.realtimeSinceStartupAsDouble - startedAt;
        while (nextSlot < plan.Length && elapsed >= times[nextSlot])
        {
            Show(plan[nextSlot], times[nextSlot], elapsed);
            nextSlot++;
        }

        if (nextSlot == plan.Length && elapsed >= times[nextSlot - 1] + SpatialBackchannel.MaximumOneShotDuration)
        {
            backchannel.Clear();
            status = $"{mode} complete. {nextSlot} opportunities played.";
            mode = Mode.Ready;
        }
    }

    private static string RecordRequest => Path.Combine(SpatialBackchannelRecorder.OutputFolder, "..", "record.request");

    // Saves frames of each cue for documentation. It takes about twenty seconds.
    private void RecordCues()
    {
        Stop();
        if (!TryGetComponent<SpatialBackchannelRecorder>(out var recorder))
            recorder = gameObject.AddComponent<SpatialBackchannelRecorder>();
        if (!tracking) SetDesktopView(false);
        recorder.Record(roomSurface.transform);
        status = "Recording each cue to Recordings/Backchannel.";
    }

    private void BeginRecording()
    {
        times.Clear();
        responses.Clear();
        backchannel.Clear();
        startedAt = Time.realtimeSinceStartupAsDouble;
        mode = Mode.Recording;
        status = "Mark each eligible moment, including holds.";
    }

    private void PreviewOrMark(ListeningCue cue)
    {
        if (mode == Mode.Recording)
        {
            Mark(cue);
        }
        else if (mode == Mode.Ready)
        {
            backchannel.Play(cue, Time.realtimeSinceStartupAsDouble);
            status = cue switch
            {
                ListeningCue.Continue => "Continue | A slow, faint ripple keeps climbing the walls away from you",
                ListeningCue.Notice => "Notice | Lights perk up overhead and open outward",
                ListeningCue.Acknowledge => "Acknowledge | Warmth creeps down the walls and pools at the seat",
                _ => "Hold | Particles drift at ease, in no hurry"
            };
        }
    }

    private void Mark(ListeningCue cue)
    {
        if (mode != Mode.Recording)
            return;

        double elapsed = Time.realtimeSinceStartupAsDouble - startedAt;
        if (times.Count > 0 && elapsed - times[times.Count - 1] < MinimumInterval)
        {
            status = "Opportunity too close to the previous one (minimum 1.5 s).";
            return;
        }

        times.Add(elapsed);
        responses.Add(cue);
        Show(cue, elapsed, elapsed);
    }

    private void LoadSample()
    {
        Stop();
        times.Clear();
        responses.Clear();
        responses.AddRange(new[]
        {
            ListeningCue.Continue, ListeningCue.Hold, ListeningCue.Notice,
            ListeningCue.Continue, ListeningCue.Hold, ListeningCue.Acknowledge
        });
        for (int index = 0; index < responses.Count; index++)
            times.Add(1d + index * 1.8d);
        status = "Sample loaded. Run either condition.";
    }

    private void Play(bool randomized)
    {
        if (times.Count == 0)
            LoadSample();

        plan = SpatialBackchannelPlan.Arrange(responses, randomized, seed);
        nextSlot = 0;
        backchannel.Clear();
        startedAt = Time.realtimeSinceStartupAsDouble;
        mode = randomized ? Mode.Randomized : Mode.Framework;
        status = $"{mode} running.";
        Debug.Log($"[BackchannelPilot] {mode} seed={seed} schedule={string.Join(",", plan)}", this);
    }

    private void Show(ListeningCue cue, double scheduled, double elapsed)
    {
        backchannel.Play(cue, startedAt + scheduled);
        status = $"{mode} | {cue} | {scheduled:F2}s";
        Debug.Log($"[BackchannelPilot] {mode} {cue} scheduled={scheduled:F3}s actual={elapsed:F3}s", this);
    }

    private void Stop()
    {
        mode = Mode.Ready;
        backchannel.Clear();
        status = "Stopped. The current opportunities are kept.";
    }

    private void OnDisable()
    {
        if (backchannel != null)
            Stop();
    }

    private void OnGUI()
    {
        if (!showControls || backchannel == null)
            return;

        GUILayout.BeginArea(new Rect(16, 16, Mathf.Min(400, Screen.width - 32), 270), GUI.skin.box);
        GUILayout.Label("DREAMWORK / SPATIAL BACKCHANNEL PILOT");
        GUILayout.Label(status);
        GUILayout.Label($"Opportunities: {times.Count}    Shuffle seed: {seed}");
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Load sample")) LoadSample();
        if (GUILayout.Button("Record [R]")) BeginRecording();
        if (GUILayout.Button("Stop [Esc]")) Stop();
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Framework [F6]")) Play(false);
        if (GUILayout.Button("Randomized [F7]")) Play(true);
        GUILayout.EndHorizontal();
        GUILayout.Label(mode == Mode.Recording ? "Mark a cue:" : "Preview a cue:");
        GUILayout.BeginHorizontal();
        bool previousGuiState = GUI.enabled;
        GUI.enabled = previousGuiState && (mode == Mode.Ready || mode == Mode.Recording);
        if (GUILayout.Button("1 Continue", GUILayout.Height(34))) PreviewOrMark(ListeningCue.Continue);
        if (GUILayout.Button("2 Notice", GUILayout.Height(34))) PreviewOrMark(ListeningCue.Notice);
        if (GUILayout.Button("3 Acknowledge", GUILayout.Height(34))) PreviewOrMark(ListeningCue.Acknowledge);
        if (GUILayout.Button("4 Hold", GUILayout.Height(34))) PreviewOrMark(ListeningCue.Hold);
        GUI.enabled = previousGuiState;
        GUILayout.EndHorizontal();
        if (GUILayout.Button("Hide controls [Tab]")) showControls = false;
        GUILayout.EndArea();
    }
}
