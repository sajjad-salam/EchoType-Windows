using System.Diagnostics;
using EchoType.Native;

namespace EchoType.Ui;

/// <summary>
/// A damped spring, tuned the way iOS describes them: <c>response</c> is roughly how long it
/// takes in seconds, <c>damping</c> below 1 lets it overshoot and settle. Changing
/// <see cref="Target"/> mid-flight keeps the current speed, so nothing ever jumps or restarts.
/// </summary>
internal sealed class Spring(float value = 0, float response = 0.35f, float damping = 0.75f, float rest = 0.002f) {

    public float Value = value;
    public float Velocity;
    public float Target = value;
    public float Response = response;
    public float Damping = damping;

    public bool Settled => Value == Target && Velocity == 0;

    public void Snap(float to) {
        Value = Target = to;
        Velocity = 0;
    }

    /// <summary>Advances by <paramref name="dt"/> seconds; false once at rest.</summary>
    public bool Step(float dt) {
        if (Settled) {
            return false;
        }
        if (Animator.Reduced) {
            Snap(Target);
            return false;
        }
        float w = MathF.Tau / Response;
        // Short sub-steps keep stiff springs stable when a frame arrives late.
        int steps = Math.Max(1, (int)MathF.Ceiling(dt / 0.004f));
        float h = dt / steps;
        for (int i = 0; i < steps; i++) {
            Velocity += (-w * w * (Value - Target) - 2 * Damping * w * Velocity) * h;
            Value += Velocity * h;
        }
        if (MathF.Abs(Value - Target) < rest && MathF.Abs(Velocity) < rest * 20) {
            Snap(Target);
            return false;
        }
        return true;
    }
}

/// <summary>
/// One clock for every animation in the app. It only runs while something moves, and hands
/// out the real elapsed time so motion looks the same whatever the frame rate.
/// </summary>
internal static class Animator {

    /// <summary>
    /// Windows rounds timers up to its 15.6 ms tick: asking for 16 ms gives about 32 frames a
    /// second, asking for 10 gives 64.
    /// </summary>
    public const int FrameMs = 10;

    private static readonly Dictionary<object, Func<float, bool>> Running = [];
    private static System.Windows.Forms.Timer? _timer;
    private static long _last;

    /// <summary>"Animation effects" is off in Windows: jump straight to the end state.</summary>
    public static bool Reduced { get; private set; } = ReadReduced();

    private static bool ReadReduced() {
        uint on = 1;
        return NativeMethods.SystemParametersInfoW(NativeMethods.SPI_GETCLIENTAREAANIMATION, 0, ref on, 0) && on == 0;
    }

    /// <summary>
    /// Calls <paramref name="step"/> every frame until it returns false. A second call with the
    /// same <paramref name="key"/> replaces the first.
    /// </summary>
    public static void Start(object key, Func<float, bool> step) {
        if (_timer == null) {
            _timer = new System.Windows.Forms.Timer { Interval = FrameMs };
            _timer.Tick += (_, _) => Tick();
        }
        if (Running.Count == 0) {
            _last = Stopwatch.GetTimestamp();
            Reduced = ReadReduced();
        }
        Running[key] = step;
        _timer.Start();
    }

    public static void Stop(object key) => Running.Remove(key);

    private static void Tick() {
        long now = Stopwatch.GetTimestamp();
        float dt = Math.Clamp((float)Stopwatch.GetElapsedTime(_last, now).TotalSeconds, 0.001f, 0.05f);
        _last = now;
        foreach (var (key, step) in Running.ToArray()) {
            bool more = false;
            if (key is not Control { IsDisposed: true }) {
                try {
                    more = step(dt);
                } catch (Exception ex) {
                    Log.Write("animation failed: " + ex.Message);
                }
            }
            // The step may have replaced itself; only remove what actually finished.
            if (!more && Running.TryGetValue(key, out var current) && ReferenceEquals(current, step)) {
                Running.Remove(key);
            }
        }
        if (Running.Count == 0) {
            _timer?.Stop();
        }
    }

    /// <summary>Popups and dialogs fade in while rising a few pixels into place.</summary>
    public static void Entrance(Form form) {
        if (Reduced) {
            return;
        }
        form.Load += (_, _) => form.Opacity = 0;
        form.Shown += (_, _) => {
            var rise = new Spring(0, 0.34f, 0.78f) { Target = 1 };
            int offset = HudTheme.Dip(form, 16);
            int applied = 0;
            Start(form, dt => {
                bool more = rise.Step(dt);
                int now = (int)MathF.Round((1 - rise.Value) * offset);
                // Relative moves, so dragging the window meanwhile still works.
                form.Top += now - applied;
                applied = now;
                form.Opacity = more ? Math.Clamp(rise.Value * 1.4f, 0, 1) : 1;
                return more;
            });
        };
    }
}
