using System.Globalization;
using System.Text;
using System.Text.Json;
using EchoType.Web;

namespace EchoType;

/// <summary>
/// One-shot mode for other programs: <c>EchoType.exe --voice-note note.wav --out result.json
/// [--prompt prompt.txt]</c>. Transcribes a recorded file through the same Gemini page and login
/// the tray app uses, optionally asks Gemini to tidy the transcript, writes the result and exits.
/// It has no tray icon, hotkeys, clipboard or paste, so it runs beside the tray app without
/// touching a dictation in progress.
///
/// The page still believes it is recording: <see cref="PlayerScript"/> replaces getUserMedia with a
/// stream that plays the file, so the real microphone is never opened. The prompt file holds
/// <see cref="TextMark"/> where the transcript goes; the reply is returned as the model wrote it.
/// </summary>
internal sealed class VoiceNote : ApplicationContext {

    public const string Arg = "--voice-note";
    private const string TextMark = "{{text}}";
    /// <summary>Base64 characters per script call; a multiple of 4 so the pieces join cleanly.</summary>
    private const int ChunkChars = 1 << 20;
    /// <summary>Replayed after a cut-off so a word on the edge isn't lost.</summary>
    private const double Overlap = 0.4;

    private readonly string _audio;
    private readonly string _out;
    private readonly string _prompt;
    private readonly Settings _settings = Settings.Load();
    private readonly System.Windows.Forms.Timer _start = new() { Interval = 1 };

    private sealed record Result(bool Ok, string Transcript, string Reply, string Model, string Error, string Detail);

    private sealed record Playback(string Status, bool Started, bool Finished, bool Live, double At, double Length, string Error);

    public VoiceNote(string[] args) {
        _audio = After(args, Arg);
        _out = After(args, "--out");
        _prompt = After(args, "--prompt");
        ChatGPTWebController.StayOutOfTheWay = true;
        // The work needs the message loop (WebView2), so it starts from the first tick.
        _start.Tick += (_, _) => {
            _start.Stop();
            _ = RunAsync();
        };
        _start.Start();
    }

    private static string After(string[] args, string name) {
        int at = Array.IndexOf(args, name);
        return at >= 0 && at + 1 < args.Length ? args[at + 1] : "";
    }

    private async Task RunAsync() {
        Result result;
        try {
            result = await WorkAsync();
        } catch (Exception ex) {
            result = new Result(false, "", "", "", "Failed", ex.Message);
        }
        Log.Write($"voice-note: ok={result.Ok} model={result.Model} transcript={result.Transcript.Length} reply={result.Reply.Length} {result.Error} {result.Detail}");
        try {
            // Written whole or not at all, so the caller never reads half a file.
            string temp = _out + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(result), new UTF8Encoding(false));
            File.Move(temp, _out, overwrite: true);
        } catch (Exception ex) {
            Log.Write("voice-note: couldn't write the result: " + ex.Message);
            Environment.ExitCode = 1;
        }
        ExitThread();
    }

    private async Task<Result> WorkAsync() {
        if (!File.Exists(_audio) || _out.Length == 0) {
            return new Result(false, "", "", "", "BadArguments", "--voice-note <wav> --out <json> [--prompt <txt>]");
        }
        string audio = Convert.ToBase64String(await File.ReadAllBytesAsync(_audio));
        string prompt = _prompt.Length > 0 ? await File.ReadAllTextAsync(_prompt) : "";

        return await UseGeminiAsync(audio, prompt);
    }

    /// <summary>
    /// Always Gemini, whatever the tray app dictates with: Claude's page never opens its mic for a
    /// played file, and ChatGPT's can't transcribe (<see cref="TranscriptionProviders.CanTranscribe"/>).
    /// </summary>
    private async Task<Result> UseGeminiAsync(string audio, string prompt) {
        using var web = new ChatGPTWebController(ChatSite.Gemini);
        string model = web.Site.DisplayName;
        try {
            var ready = await web.EnsureDictationReadyAsync();
            if (ready != ReadyOutcome.Ready || web.Driver is not { } driver) {
                return new Result(false, "", "", model, ready.ToString(), "");
            }
            string transcript = await TranscribeAsync(driver, audio);
            transcript = WordReplacement.Apply(transcript, _settings.WordReplacements).Trim();
            if (transcript.Length == 0) {
                return new Result(false, "", "", model, "Empty", "");
            }
            string reply = "";
            if (prompt.Length > 0) {
                try {
                    reply = await AskAsync(driver, prompt.Replace(TextMark, transcript));
                } catch (DriverException ex) {
                    // The transcript is what matters; the caller can keep it untidied.
                    Log.Write($"voice-note: tidy failed ({ex.Kind}: {ex.Message})");
                }
            }
            return new Result(true, transcript, reply, model, "", "");
        } catch (DriverException ex) {
            try {
                Log.Write("voice-note: page log " + await web.Driver!.RunAsync("JSON.stringify([window.__etNote && window.__etNote.log, window.__etLogs])"));
            } catch (Exception) { /* best effort */ }
            return new Result(false, "", "", model, ex.Kind.ToString(), ex.Message);
        }
    }

    // ------------------------------------------------------------------
    // Transcribe
    // ------------------------------------------------------------------

    private static async Task<string> TranscribeAsync(DictationDriver driver, string audio) {
        for (int i = 0; i < audio.Length; i += ChunkChars) {
            string chunk = audio.Substring(i, Math.Min(ChunkChars, audio.Length - i));
            await driver.RunAsync("(window.__etB64 = window.__etB64 || []).push('" + chunk + "')");
        }
        await driver.RunAsync(PlayerScript);
        DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(20);
        Playback now;
        while ((now = await ProbeAsync(driver)).Status == "decoding") {
            if (DateTime.UtcNow > deadline) {
                throw new DriverException(DriverFailure.Timeout, "audio decode timeout");
            }
            await Task.Delay(100);
        }
        if (now.Status != "ready") {
            throw new DriverException(DriverFailure.JavaScript, "audio: " + now.Error);
        }

        // Usually one piece. When the site ends the recording itself, the rest of the file is
        // played as another piece from where it stopped.
        double length = now.Length, from = 0;
        int stuck = 0;
        var pieces = new List<string>();
        while (from < length - 0.5) {
            await driver.RunAsync("window.__etNote.arm(" + from.ToString(CultureInfo.InvariantCulture) + ")");
            await driver.StartDictationAsync();
            if (!(await ProbeAsync(driver)).Started) {
                try { await driver.CancelDictationAsync(); } catch (DriverException) { /* best effort */ }
                throw new DriverException(DriverFailure.UiChanged, "the page didn't take the audio");
            }
            double until = await PlayPieceAsync(driver, length - from);
            bool whole = until >= length;
            if (whole) {
                await driver.SubmitDictationAsync();
            } else {
                Log.Write($"voice-note: recording cut off at {until:F1}s of {length:F1}s");
                await driver.SettleCutoffAsync();
            }
            // A piece the site dropped straight away holds no speech worth the full wait.
            string piece = (await driver.AwaitTranscriptAsync(TimeSpan.FromSeconds(until - from),
                until - from < 1 ? TimeSpan.FromSeconds(1.5) : null)).Trim();
            await driver.ClearComposerAsync();
            Log.Write($"voice-note: {from:F1}s-{until:F1}s = {piece.Length} chars");
            if (piece.Length > 0) {
                pieces.Add(piece);
            }
            if (whole) {
                break;
            }
            double next = Math.Max(from, until - Overlap);
            stuck = next - from < 1 ? stuck + 1 : 0;
            if (stuck >= 3) {
                throw new DriverException(DriverFailure.Timeout, "the page keeps ending the recording");
            }
            from = next;
        }
        return string.Join(" ", pieces);
    }

    /// <summary>Waits for the file to play out. Returns where it got to in seconds, or the file's length once it finished.</summary>
    private static async Task<double> PlayPieceAsync(DictationDriver driver, double seconds) {
        using var stop = new CancellationTokenSource();
        var cutoff = driver.AwaitUnexpectedStopAsync(stop.Token);
        DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(seconds + 30);
        double at = 0;
        try {
            while (DateTime.UtcNow < deadline) {
                var now = await ProbeAsync(driver);
                if (now.Finished) {
                    await Task.Delay(700); // the site is still taking in the last word
                    return now.Length;
                }
                at = now.Live ? now.At : at;
                if (cutoff.IsCompleted || !now.Live) {
                    return Math.Min(at, now.Length - 0.01);
                }
                await Task.Delay(120);
            }
        } finally {
            stop.Cancel();
        }
        throw new DriverException(DriverFailure.Timeout, "the audio didn't finish playing");
    }

    private static async Task<Playback> ProbeAsync(DictationDriver driver) {
        string json = await driver.RunAsync("window.__etNote ? window.__etNote.probe() : ''");
        if (json.Length == 0 || json[0] != '{') {
            throw new DriverException(DriverFailure.JavaScript, "the page reloaded while it was playing the audio");
        }
        return JsonSerializer.Deserialize<Playback>(json)!;
    }

    // ------------------------------------------------------------------
    // Tidy
    // ------------------------------------------------------------------

    private static async Task<string> AskAsync(DictationDriver driver, string message) {
        driver.InvalidateWaits();
        if (!await driver.StartNewChatAsync()) {
            throw new DriverException(DriverFailure.ButtonNotFound, "couldn't open a new chat");
        }
        CommandTurnSnapshot previous = await driver.SnapshotCommandTurnAsync();
        await driver.SetComposerAsync(message);
        await driver.SendPromptAsync();
        ModelReply reply;
        try {
            reply = await driver.AwaitAssistantReplyAsync(previous, TimeSpan.FromSeconds(60));
        } catch (DriverException ex) when (ex.Kind == DriverFailure.Timeout) {
            reply = ModelReply.Empty;
        }
        if (reply.IsEmpty) {
            reply = await driver.TryRecoverAssistantReplyAsync(previous);
        }
        return reply.Text.Trim();
    }

    /// <summary>
    /// Decodes the pushed audio and swaps getUserMedia for a stream that plays it. Sits on top of
    /// <see cref="MicCapture"/>'s wrapper and reports to it, so the driver sees a normal live mic.
    /// </summary>
    private const string PlayerScript = """
        (function () {
          var raw = atob(window.__etB64.join(''));
          delete window.__etB64;
          var bytes = new Uint8Array(raw.length);
          for (var i = 0; i < raw.length; i++) bytes[i] = raw.charCodeAt(i);
          var n = window.__etNote = { status: 'decoding', error: '', buf: null, from: 0, base: 0, ctx: null, track: null, started: false, finished: false, log: [] };
          function note(t) { if (n.log.length < 30) n.log.push(t); }
          n.arm = function (from) { n.from = from; n.started = false; n.finished = false; return 'ok'; };
          n.probe = function () {
            var at = n.ctx ? n.from + Math.max(0, n.ctx.currentTime - n.base) : n.from;
            var length = n.buf ? n.buf.duration : 0;
            return JSON.stringify({ Status: n.status, Error: n.error, Started: n.started, Finished: n.finished,
              Live: !!n.track && n.track.readyState === 'live', At: Math.min(at, length), Length: length });
          };
          new OfflineAudioContext(1, 1, 48000).decodeAudioData(bytes.buffer).then(
            function (b) { n.buf = b; n.status = 'ready'; },
            function (e) { n.status = 'error'; n.error = String(e); });
          navigator.mediaDevices.getUserMedia = function (c) {
            note('gum ' + JSON.stringify(c));
            window.__etGUM = 'requested';
            if (!c || !c.audio) return Promise.reject(new DOMException('no camera', 'NotAllowedError'));
            if (n.ctx) { try { n.ctx.close(); } catch (e) {} }
            var ctx = new AudioContext(), out = new MediaStreamAudioDestinationNode(ctx, { channelCount: 1 }), src = ctx.createBufferSource();
            src.buffer = n.buf;
            src.connect(out);
            var late = new Promise(function (_, no) { setTimeout(function () { no(new DOMException('audio is blocked', 'NotAllowedError')); }, 4000); });
            return Promise.race([ctx.resume(), late]).then(function () {
              n.ctx = ctx;
              n.track = out.stream.getAudioTracks()[0];
              n.base = ctx.currentTime + 0.7; // the site starts its recorder just after this resolves
              src.onended = function () { if (n.ctx === ctx && n.track.readyState === 'live') n.finished = true; };
              src.start(n.base, n.from);
              n.started = true;
              // A file has no hardware to configure; Gemini gives up when its constraints are refused.
              n.track.applyConstraints = function () { return Promise.resolve(); };
              var stop = n.track.stop;
              n.track.stop = function () { note('stop ' + (new Error().stack || '').split('\n').slice(2, 6).join(' | ')); return stop.call(this); };
              if (window.__etAttachStream) window.__etAttachStream(out.stream);
              return out.stream;
            }).catch(function (e) { note('gum failed ' + e); window.__etGUM = 'err:' + e.name + ':' + e.message; throw e; });
          };
          return 'ok';
        })()
        """;
}
