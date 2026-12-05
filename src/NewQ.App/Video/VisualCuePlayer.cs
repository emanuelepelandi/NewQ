using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NewQ.App.Video.Gpu;
using NewQ.Core;
using NewQ.Core.Engine;
using NewQ.Core.Model;

namespace NewQ.App.Video;

/// <summary>
/// Plays video, image and live-source cues on their video route through the GPU compositor. UI thread only.
/// Videos are preloaded paused on their first frame when they become the next GO; images are decoded in background;
/// live sources are opened in advance and shared by every cue that uses the same device with the same settings.
/// </summary>
public sealed class VisualCuePlayer : IPreloadingCuePlayer
{
    private readonly CompositionHub _hub;
    private readonly OutputWindowManager _outputs;
    private readonly Func<Guid?, VideoAudioTarget> _audioTarget;
    private readonly Dispatcher _dispatcher;
    private readonly Dictionary<Guid, PreparedVideo> _videos = new();
    private readonly Dictionary<string, Task<ImageFrameSource>> _images = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<LiveSession> _liveSessions = new();
    private readonly Dictionary<Guid, LiveSession> _livePreloads = new();

    /// <param name="audioTarget">Resolves a cue's audio route to a sound card and gain (route gain × master).</param>
    public VisualCuePlayer(CompositionHub hub, OutputWindowManager outputs, Func<Guid?, VideoAudioTarget> audioTarget, Dispatcher dispatcher)
    {
        _hub = hub;
        _outputs = outputs;
        _audioTarget = audioTarget;
        _dispatcher = dispatcher;
    }

    public bool CanPlay(Cue cue) => cue is VideoCue or ImageCue or LiveCue;

    /// <summary>The file of a video cue, played from its start point to its end point.</summary>
    private static VideoSource FileSource(VideoCue video, string path)
        => VideoSource.File(path, video.Loop, video.StartTime, video.EndTime);

    // ------------------------------------------------------------------ preload

    public void Preload(Cue cue, Workspace workspace)
    {
        if (cue is LiveCue live)
        {
            if (_livePreloads.TryGetValue(live.Id, out var session))
            {
                if (session.IsUsableFor(LiveSource(live), _audioTarget(live.AudioRouteId).DeviceId)) return;
                _livePreloads.Remove(live.Id);
                ReleaseLive(session);
            }
            _livePreloads[live.Id] = AcquireLive(live);
            return;
        }

        var visual = (VisualCue)cue;
        var path = ResolveExisting(visual, workspace.ResolvePath);

        switch (visual)
        {
            case VideoCue video:
                var device = _audioTarget(video.AudioRouteId).DeviceId;
                var file = FileSource(video, path);
                if (_videos.TryGetValue(video.Id, out var prepared))
                {
                    if (prepared.IsUsableFor(file, device)) return;
                    prepared.Dispose();
                }
                _videos[video.Id] = new PreparedVideo(file, device, _dispatcher);
                break;

            case ImageCue:
                if (!_images.ContainsKey(path)) _images[path] = Task.Run(() => LoadImage(path));
                break;
        }
    }

    public void ReleasePreloads(IReadOnlyCollection<Cue> keep)
    {
        var keepIds = keep.Select(c => c.Id).ToHashSet();
        foreach (var id in _videos.Keys.Where(id => !keepIds.Contains(id)).ToList())
        {
            _videos[id].Dispose();
            _videos.Remove(id);
        }
        if (_images.Count > 16) _images.Clear(); // paths can't be resolved here: keep the cache small
        foreach (var id in _livePreloads.Keys.Where(id => !keepIds.Contains(id)).ToList())
        {
            ReleaseLive(_livePreloads[id]);
            _livePreloads.Remove(id);
        }
    }

    // ------------------------------------------------------------------ live sources

    /// <summary>One open capture device, shared by the preload and every live cue showing it.</summary>
    internal sealed class LiveSession
    {
        public LiveSession(PreparedVideo video) => Video = video;
        public PreparedVideo Video { get; }
        public int References { get; set; }
        public bool IsUsableFor(VideoSource source, string audioDevice) => Video.IsUsableFor(source, audioDevice);
    }

    private static VideoSource LiveSource(LiveCue live)
    {
        if (string.IsNullOrWhiteSpace(live.DeviceName)) throw new InvalidOperationException("Nessuna sorgente di cattura selezionata.");
        return VideoSource.Capture(live.DeviceName, live.AudioDeviceName, live.Resolution, live.FrameRate);
    }

    private LiveSession AcquireLive(LiveCue live)
    {
        var source = LiveSource(live);
        var audioDevice = _audioTarget(live.AudioRouteId).DeviceId;
        var session = _liveSessions.FirstOrDefault(s => s.IsUsableFor(source, audioDevice));
        if (session is null)
        {
            session = new LiveSession(new PreparedVideo(source, audioDevice, _dispatcher));
            _liveSessions.Add(session);
        }
        session.References++;
        return session;
    }

    private void ReleaseLive(LiveSession session)
    {
        if (--session.References > 0) return;
        _liveSessions.Remove(session);
        session.Video.Dispose(); // closes the device
    }

    /// <summary>Open capture devices (diagnostics).</summary>
    public int LiveSessionCount => _liveSessions.Count;

    // ------------------------------------------------------------------ start

    public IActiveCue Start(Cue cue, CueContext context)
    {
        if (cue is LiveCue live)
        {
            var liveRoute = context.Workspace.ResolveVideoRoute(live.VideoRouteId).Id;
            var target = _audioTarget(live.AudioRouteId);
            var source = LiveSource(live);
            var session = _livePreloads.Remove(live.Id, out var preloaded) ? preloaded : AcquireLive(live);
            if (!session.IsUsableFor(source, target.DeviceId))
            {
                // Edited (or failed) since the preload: open it again.
                ReleaseLive(session);
                session = AcquireLive(live);
            }
            _outputs.EnsureVisible(liveRoute);
            var acquired = session;
            return new LiveLayer(live, acquired, _hub, liveRoute, target.Gain, context, () => ReleaseLive(acquired));
        }

        var visual = (VisualCue)cue;
        var path = ResolveExisting(visual, context.ResolvePath);
        var routeId = context.Workspace.ResolveVideoRoute(visual.VideoRouteId).Id;
        _outputs.EnsureVisible(routeId);

        switch (visual)
        {
            case VideoCue video:
                var audio = _audioTarget(video.AudioRouteId);
                var file = FileSource(video, path);
                if (_videos.Remove(video.Id, out var prepared) && !prepared.IsUsableFor(file, audio.DeviceId))
                {
                    prepared.Dispose();
                    prepared = null;
                }
                prepared ??= new PreparedVideo(file, audio.DeviceId, _dispatcher);
                return new VideoLayer(video, prepared, _hub, routeId, audio.Gain, context);

            case ImageCue image:
                var source = _images.TryGetValue(path, out var task) && task.IsCompletedSuccessfully ? task.Result : LoadImage(path);
                return new ImageLayer(image, source, _hub, routeId, context);

            default:
                throw new NotSupportedException();
        }
    }

    private static string ResolveExisting(VisualCue cue, Func<string, string> resolvePath)
    {
        if (string.IsNullOrWhiteSpace(cue.FilePath)) throw new InvalidOperationException("Nessun file selezionato.");
        var path = resolvePath(cue.FilePath);
        if (!File.Exists(path)) throw new FileNotFoundException($"File non trovato: {path}");
        return path;
    }

    /// <summary>Decodes an image to BGRA; safe on any thread.</summary>
    private static ImageFrameSource LoadImage(string path)
    {
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad; // don't keep the file locked
        bitmap.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
        bitmap.UriSource = new Uri(path);
        bitmap.EndInit();
        bitmap.Freeze();
        return new ImageFrameSource(bitmap);
    }
}

/// <summary>Common lifecycle of a visual cue: a layer on its route, fades, timed finish.</summary>
internal abstract class VisualLayer : IActiveCue
{
    private readonly DispatcherTimer _tick;
    private DispatcherTimer? _finishTimer;
    private DispatcherTimer? _completionTimer;
    private bool _finished;

    protected VisualLayer(VisualCue cue, CompositionHub hub, Guid routeId, IFrameSource source, CueContext context)
    {
        VisualCue = cue;
        Hub = hub;
        RouteId = routeId;
        Context = context;
        Layer = hub.AddLayer(routeId, source, null, cue.Layer, cue.FitMode);
        Layer.Look = LayerLook.Of(cue);
        cue.PropertyChanged += OnCuePropertyChanged;
        _tick = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(15) };
        _tick.Tick += (_, _) => { if (!_finished) OnTick(); };
        _tick.Start();
    }

    protected VisualCue VisualCue { get; }
    protected CompositionHub Hub { get; }
    protected Guid RouteId { get; }
    protected CueContext Context { get; }
    protected CompositionLayer Layer { get; }
    protected bool FadingOut { get; set; }

    public abstract TimeSpan Elapsed { get; }
    public abstract TimeSpan? Duration { get; }
    public abstract void Pause();
    public abstract void Resume();

    public virtual TimeSpan? LoopLength => null;
    public virtual bool CanSeek => false;
    public virtual void Seek(TimeSpan position) { }

    /// <summary>Scale, position and effects edited while the cue plays show at once.</summary>
    private void OnCuePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is string name && VisualCue.LookProperties.Contains(name)) Layer.Look = LayerLook.Of(VisualCue);
    }

    protected virtual void AnimateVolume(double gain, double seconds) { }
    protected virtual void OnTick() { }
    protected virtual void OnFinish() { }

    /// <summary>Animates the opacity on the GPU (evaluated at each screen refresh); optional callback at the end.</summary>
    protected void AnimateOpacity(double to, double seconds, Action? completed = null)
    {
        Layer.AnimateOpacity(to, seconds, Hub.Now);
        _completionTimer?.Stop();
        if (completed is null) return;
        if (seconds <= 0) { completed(); return; }
        _completionTimer = new DispatcherTimer(DispatcherPriority.Send) { Interval = TimeSpan.FromSeconds(seconds) };
        _completionTimer.Tick += (_, _) => { _completionTimer?.Stop(); completed(); };
        _completionTimer.Start();
    }

    public void Stop(TimeSpan fade)
    {
        if (_finished) return;
        if (fade <= TimeSpan.Zero)
        {
            Finish();
            return;
        }
        FadingOut = true;
        AnimateVolume(0, fade.TotalSeconds);
        AnimateOpacity(0, fade.TotalSeconds, Finish);
    }

    public void Fade(FadeRequest request)
    {
        if (_finished) return;
        var seconds = request.Duration.TotalSeconds;
        if (request.Opacity is double opacity) AnimateOpacity(opacity, seconds);
        if (request.VolumeDb is double db) AnimateVolume(Decibels.ToGain(db), seconds);
        if (request.StopWhenDone)
        {
            FadingOut = true;
            FinishAfter(request.Duration);
        }
    }

    protected void FinishAfter(TimeSpan delay)
    {
        _finishTimer?.Stop();
        _finishTimer = new DispatcherTimer(DispatcherPriority.Send) { Interval = delay > TimeSpan.Zero ? delay : TimeSpan.FromMilliseconds(1) };
        _finishTimer.Tick += (_, _) => Finish();
        _finishTimer.Start();
    }

    protected void Finish()
    {
        if (_finished) return;
        _finished = true;
        _tick.Stop();
        _finishTimer?.Stop();
        _completionTimer?.Stop();
        VisualCue.PropertyChanged -= OnCuePropertyChanged;
        Hub.RemoveLayer(RouteId, Layer);
        try { OnFinish(); } catch { /* already released */ }
        Context.Completed();
    }
}

internal sealed class ImageLayer : VisualLayer
{
    private readonly ImageCue _cue;
    private readonly Stopwatch _clock = new();

    public ImageLayer(ImageCue cue, ImageFrameSource source, CompositionHub hub, Guid routeId, CueContext context)
        : base(cue, hub, routeId, source, context)
    {
        _cue = cue;
        AnimateOpacity(cue.Opacity, cue.FadeIn);
        _clock.Start();
    }

    public override TimeSpan Elapsed => _clock.Elapsed;
    public override TimeSpan? Duration => _cue.HoldDuration > 0 ? TimeSpan.FromSeconds(_cue.HoldDuration) : null;
    public override void Pause() => _clock.Stop();
    public override void Resume() => _clock.Start();

    protected override void OnTick()
    {
        if (_cue.HoldDuration <= 0 || FadingOut || !_clock.IsRunning) return;
        var remaining = _cue.HoldDuration - _clock.Elapsed.TotalSeconds;
        if (remaining > _cue.FadeOut) return;
        FadingOut = true;
        AnimateOpacity(0, Math.Max(0, remaining), Finish);
    }
}

internal sealed class VideoLayer : VisualLayer
{
    private readonly VideoCue _cue;
    private readonly PreparedVideo _prepared;
    private readonly VolumeRamp _volume;
    private readonly double _routeGain;
    private bool _paused;
    private bool _autoFading; // the automatic fade-out before the end (as opposed to a stop/fade cue)
    private readonly bool _hold; // Hold on finish (QLab's Hold at end); no effect with Loop
    private TimeSpan? _heldAt;   // holding the last frame since the end of the region, which lasted this long
    private readonly long _startMs; // the region of the file played (start and end points, fixed at GO)
    private readonly long _endMs;   // 0 = end of file

    public VideoLayer(VideoCue cue, PreparedVideo prepared, CompositionHub hub, Guid routeId, double routeGain, CueContext context)
        : base(cue, hub, routeId, prepared.Frames, context)
    {
        _cue = cue;
        _prepared = prepared;
        _routeGain = routeGain;
        _volume = new VolumeRamp(prepared.Player, Dispatcher.CurrentDispatcher);
        _hold = cue.HoldAtEnd && !cue.Loop;
        prepared.Frames.KeepLastFrame = _hold;
        _startMs = (long)(cue.StartTime * 1000);
        _endMs = cue.EndTime > cue.StartTime ? (long)(cue.EndTime * 1000) : 0;

        prepared.Ended += OnEnded;
        prepared.Failed += OnFailed;
        prepared.Claim();

        AnimateOpacity(cue.Opacity, cue.FadeIn);
        _volume.RampTo(Decibels.ToGain(cue.VolumeDb) * routeGain, cue.FadeIn);
    }

    /// <summary>Where the played region ends in the file (ms), 0 if the length isn't known yet.</summary>
    private long RegionEnd
    {
        get
        {
            var length = _prepared.Player.Length;
            if (length <= 0) return _endMs;
            return _endMs > 0 ? Math.Min(_endMs, length) : length;
        }
    }

    public override TimeSpan Elapsed => _heldAt ?? TimeSpan.FromMilliseconds(Math.Max(0, _prepared.Player.Time - _startMs));

    public override TimeSpan? Duration
    {
        get
        {
            if (_heldAt is TimeSpan held) return held; // full bar, nothing left
            if (_cue.Loop) return null;
            var end = RegionEnd;
            return end > _startMs ? TimeSpan.FromMilliseconds(end - _startMs) : null;
        }
    }

    public override void Pause()
    {
        _paused = true;
        if (_heldAt is null) _prepared.Player.SetPause(true);
    }

    public override void Resume()
    {
        _paused = false;
        if (_heldAt is null) _prepared.Player.SetPause(false);
    }

    /// <summary>One pass of a looping video: its bar goes round and can be scrubbed.</summary>
    public override TimeSpan? LoopLength => _cue.Loop && RegionEnd > _startMs ? TimeSpan.FromMilliseconds(RegionEnd - _startMs) : null;

    public override bool CanSeek => _heldAt is null && RegionEnd > _startMs;

    /// <summary>Moves to a time relative to the start point.</summary>
    public override void Seek(TimeSpan position)
    {
        var end = RegionEnd;
        if (end <= _startMs) return;
        // Stay a little before the end so scrubbing to the far right doesn't end the cue.
        var ms = _startMs + (long)Math.Clamp(position.TotalMilliseconds, 0, Math.Max(0, end - _startMs - 200));
        _prepared.Player.Time = ms;

        if (_autoFading && (end - ms) / 1000.0 > _cue.FadeOut)
        {
            // Moved back before the automatic end fade: bring picture and sound back.
            _autoFading = false;
            FadingOut = false;
            AnimateOpacity(_cue.Opacity, 0);
            _volume.RampTo(Decibels.ToGain(_cue.VolumeDb) * _routeGain, 0);
        }
    }

    protected override void AnimateVolume(double gain, double seconds) => _volume.RampTo(gain * _routeGain, seconds);

    protected override void OnTick()
    {
        if (_paused || _cue.Loop || _hold || _cue.FadeOut <= 0 || FadingOut) return; // holding: no final fade-out
        var end = RegionEnd;
        var time = _prepared.Player.Time;
        if (end <= 0 || time < 0) return;
        var remaining = (end - time) / 1000.0;
        if (remaining > _cue.FadeOut) return;
        FadingOut = true;
        _autoFading = true;
        AnimateOpacity(0, Math.Max(0, remaining));
        _volume.RampTo(0, Math.Max(0, remaining));
    }

    /// <summary>
    /// End of the region (its end point or the end of the file). Hold on finish: the last frame stays and the cue
    /// keeps running until stopped or faded (as in QLab); its follow fires now.
    /// </summary>
    private void OnEnded()
    {
        if (!_hold || FadingOut)
        {
            Finish();
            return;
        }
        var end = RegionEnd;
        _heldAt = TimeSpan.FromMilliseconds(Math.Max(0, (end > 0 ? end : _prepared.Player.Time) - _startMs));
        _volume.Stop();
        Context.ActionDone();
    }

    private void OnFailed(string message)
    {
        Context.Error($"riproduzione video fallita: {message}");
        Finish();
    }

    protected override void OnFinish()
    {
        _prepared.Ended -= OnEnded;
        _prepared.Failed -= OnFailed;
        _volume.Stop();
        _prepared.Dispose();
    }
}

/// <summary>
/// A live source on screen. It has no length and never ends by itself; pausing freezes the picture (and mutes),
/// because a live device can't pause.
/// </summary>
internal sealed class LiveLayer : VisualLayer
{
    private readonly LiveCue _cue;
    private readonly PreparedVideo _video;
    private readonly VolumeRamp _volume;
    private readonly double _routeGain;
    private readonly Action _release;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private bool _paused;

    public LiveLayer(LiveCue cue, VisualCuePlayer.LiveSession session, CompositionHub hub, Guid routeId, double routeGain,
        CueContext context, Action release)
        : base(cue, hub, routeId, session.Video.Frames, context)
    {
        _cue = cue;
        _video = session.Video;
        _routeGain = routeGain;
        _release = release;
        _volume = new VolumeRamp(_video.Player, Dispatcher.CurrentDispatcher);

        _video.Ended += OnEnded;
        _video.Failed += OnFailed;
        _video.Claim();
        if (_video.Error is string error)
        {
            // The device failed while preloading: report it after Start has returned.
            Dispatcher.CurrentDispatcher.BeginInvoke(() => OnFailed(error));
        }

        AnimateOpacity(cue.Opacity, cue.FadeIn);
        _volume.RampTo(Decibels.ToGain(cue.VolumeDb) * routeGain, cue.FadeIn);
    }

    public override TimeSpan Elapsed => _clock.Elapsed;
    public override TimeSpan? Duration => null;

    public override void Pause()
    {
        if (_paused) return;
        _paused = true;
        _clock.Stop();
        _video.Frames.Frozen = true;
        _volume.RampTo(0, 0);
    }

    public override void Resume()
    {
        if (!_paused) return;
        _paused = false;
        _clock.Start();
        _video.Frames.Frozen = false;
        if (!FadingOut) _volume.RampTo(Decibels.ToGain(_cue.VolumeDb) * _routeGain, 0);
    }

    protected override void AnimateVolume(double gain, double seconds) => _volume.RampTo(gain * _routeGain, seconds);

    private void OnEnded()
    {
        Context.Error("cattura interrotta");
        Finish();
    }

    private void OnFailed(string message)
    {
        Context.Error($"cattura \"{_cue.DeviceName}\": {message}");
        Finish();
    }

    protected override void OnFinish()
    {
        _video.Ended -= OnEnded;
        _video.Failed -= OnFailed;
        _volume.Stop();
        _video.Frames.Frozen = false;
        _release();
    }
}
