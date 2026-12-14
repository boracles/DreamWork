using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

// Plays each cue once and saves frames of it for documentation: the observer camera on the left,
// the reclined listener's own view on the right. Frames go to <project>/Recordings/Backchannel.
public sealed class SpatialBackchannelRecorder : MonoBehaviour
{
    private const int Width = 640;
    private const int Height = 400;
    private const float FrameInterval = 1f / 20f;
    // Pitch of the reclined gaze above the horizon; the Notice cue assumes the same angle.
    private const float GazePitch = 50f;

    public static string OutputFolder => Path.Combine(Application.dataPath, "..", "Recordings", "Backchannel");
    public bool Running { get; private set; }

    public void Record(Transform room)
    {
        if (!Running)
            StartCoroutine(RecordAll(room));
    }

    private IEnumerator RecordAll(Transform room)
    {
        Running = true;
        var backchannel = GetComponent<SpatialBackchannel>();
        Camera observer = Camera.main;
        var listenerView = new GameObject("Listener View").AddComponent<Camera>();
        listenerView.CopyFrom(observer);
        listenerView.enabled = false;
        listenerView.fieldOfView = 90f;
        listenerView.transform.SetPositionAndRotation(
            room.TransformPoint(SpatialBackchannelParticles.Listener),
            room.rotation * Quaternion.Euler(-GazePitch, 0f, 0f));

        var target = new RenderTexture(Width, Height, 24);
        var frame = new Texture2D(Width * 2, Height, TextureFormat.RGB24, false);
        Directory.CreateDirectory(OutputFolder);
        foreach (string old in Directory.GetFiles(OutputFolder))
            File.Delete(old);

        // Looping cues run long enough to show the loop; one-shots run just past their end.
        var takes = new (ListeningCue cue, float seconds)[]
        {
            (ListeningCue.Continue, 6.0f),
            (ListeningCue.Notice, 2.0f),
            (ListeningCue.Acknowledge, SpatialBackchannel.MaximumOneShotDuration + 0.4f),
            (ListeningCue.Hold, 6.0f)
        };
        var times = new StringBuilder();
        foreach (var take in takes)
        {
            backchannel.Clear();
            yield return new WaitForSecondsRealtime(0.4f);
            double start = Time.realtimeSinceStartupAsDouble;
            backchannel.Play(take.cue, start);
            int index = 0;
            double next = start;
            while (Time.realtimeSinceStartupAsDouble - start < take.seconds)
            {
                yield return new WaitForEndOfFrame();
                double now = Time.realtimeSinceStartupAsDouble;
                if (now < next)
                    continue;
                next = now + FrameInterval;

                Capture(observer, target, frame, 0);
                Capture(listenerView, target, frame, Width);
                string name = $"{take.cue}_{index++:D4}.jpg";
                File.WriteAllBytes(Path.Combine(OutputFolder, name), frame.EncodeToJPG(88));
                times.AppendLine(name + " " + (now - start).ToString("F3", CultureInfo.InvariantCulture));
            }
        }

        backchannel.Clear();
        observer.targetTexture = null;
        Destroy(listenerView.gameObject);
        Destroy(target);
        Destroy(frame);
        // Written last, so its presence means the frames are complete.
        File.WriteAllText(Path.Combine(OutputFolder, "times.txt"), times.ToString());
        Debug.Log($"[BackchannelRecorder] Saved frames to {Path.GetFullPath(OutputFolder)}", this);
        Running = false;
    }

    private static void Capture(Camera camera, RenderTexture target, Texture2D frame, int offset)
    {
        RenderTexture screen = camera.targetTexture;
        camera.targetTexture = target;
        camera.Render();
        camera.targetTexture = screen;

        RenderTexture active = RenderTexture.active;
        RenderTexture.active = target;
        frame.ReadPixels(new Rect(0, 0, Width, Height), offset, 0);
        RenderTexture.active = active;
    }
}
