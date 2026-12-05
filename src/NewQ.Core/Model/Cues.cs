using System.Text.Json.Serialization;

namespace NewQ.Core.Model;

// ======================= Media =======================

public abstract class MediaCue : Cue
{
    private string _filePath = "";
    private double _fadeIn;
    private double _fadeOut;

    /// <summary>Absolute path, or path relative to the workspace file.</summary>
    public string FilePath { get => _filePath; set => SetField(ref _filePath, value ?? ""); }

    /// <summary>Fade-in time in seconds when the cue starts.</summary>
    public double FadeIn { get => _fadeIn; set => SetField(ref _fadeIn, Math.Max(0, value)); }

    /// <summary>Fade-out time in seconds applied before the natural end of the media.</summary>
    public double FadeOut { get => _fadeOut; set => SetField(ref _fadeOut, Math.Max(0, value)); }

    public override string Summary => string.IsNullOrWhiteSpace(FilePath) ? "(nessun file)" : Path.GetFileName(FilePath);
}

/// <summary>Audio and video cues: they play a region of their file, from <see cref="StartTime"/> to <see cref="EndTime"/>.</summary>
public interface ITrimmedMedia
{
    /// <summary>Playback starts from this position (seconds).</summary>
    double StartTime { get; set; }

    /// <summary>Playback stops at this position (seconds); 0 = end of file.</summary>
    double EndTime { get; set; }

    bool Loop { get; }

    /// <summary>Length of the file, probed by the application (not persisted).</summary>
    double? MediaDuration { get; }
}

/// <summary>The played region of a trimmed file.</summary>
public static class MediaTrim
{
    /// <summary>Seconds played from start to end (or the end of a file <paramref name="total"/> long).</summary>
    public static double PlayLength(double start, double end, double total)
        => Math.Max(0, (end > 0 ? Math.Min(end, total) : total) - start);
}

public sealed class AudioCue : MediaCue, ITrimmedMedia
{
    private Guid? _audioRouteId;
    private double _volumeDb;
    private double _startTime;
    private double _endTime;
    private bool _loop;
    private double? _mediaDuration;

    public override string TypeName => "Audio";

    /// <summary>Audio route the cue plays on; null = the first route of the workspace.</summary>
    public Guid? AudioRouteId { get => _audioRouteId; set => SetField(ref _audioRouteId, value); }

    public double VolumeDb { get => _volumeDb; set => SetField(ref _volumeDb, Math.Clamp(value, Decibels.Floor, 12)); }
    public override double? ListVolumeDb => VolumeDb;

    /// <summary>Playback starts from this position (seconds).</summary>
    public double StartTime { get => _startTime; set => SetField(ref _startTime, Math.Max(0, value)); }

    /// <summary>Playback stops at this position (seconds); 0 = end of file.</summary>
    public double EndTime { get => _endTime; set => SetField(ref _endTime, Math.Max(0, value)); }

    public bool Loop { get => _loop; set => SetField(ref _loop, value); }

    /// <summary>Length of the file, probed by the application (not persisted).</summary>
    [JsonIgnore] public double? MediaDuration { get => _mediaDuration; set => SetField(ref _mediaDuration, value); }

    public override double? Duration
        => Loop || MediaDuration is not double total ? null : MediaTrim.PlayLength(StartTime, EndTime, total);

    public override double? LoopPassLength
        => Loop && MediaDuration is double total ? MediaTrim.PlayLength(StartTime, EndTime, total) : null;
}

public enum FitMode { Fit, Fill, Stretch, Original }

public abstract class VisualCue : MediaCue
{
    public const int PreviewWindow = -1;

    private Guid? _videoRouteId;
    private int _layer = 1;
    private FitMode _fitMode = FitMode.Fit;
    private double _opacity = 1.0;
    private double _scaleX = 100, _scaleY = 100, _positionX, _positionY;
    private double _hue, _saturation = 100, _contrast = 100, _brightness;
    private bool _invertColors;

    /// <summary>Video route the cue is drawn on; null = the first route of the workspace.</summary>
    public Guid? VideoRouteId { get => _videoRouteId; set => SetField(ref _videoRouteId, value); }

    /// <summary>
    /// Monitor index from workspaces saved before video routes existed (FormatVersion 1).
    /// Converted to a route by <see cref="Workspace.EnsureRoutes"/> and then no longer written.
    /// </summary>
    [JsonPropertyName("ScreenIndex")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? LegacyScreenIndex { get; set; }

    /// <summary>Higher layers are drawn on top.</summary>
    public int Layer { get => _layer; set => SetField(ref _layer, value); }

    public FitMode FitMode { get => _fitMode; set => SetField(ref _fitMode, value); }

    public double Opacity { get => _opacity; set => SetField(ref _opacity, Math.Clamp(value, 0, 1)); }
    public override double? ListOpacity => Opacity;

    // ---- scale and position, after the fit: % of the fitted size, offset of the centre in canvas pixels (y down) ----
    public double ScaleX { get => _scaleX; set => SetField(ref _scaleX, Math.Clamp(value, 0, 1000)); }
    public double ScaleY { get => _scaleY; set => SetField(ref _scaleY, Math.Clamp(value, 0, 1000)); }
    public double PositionX { get => _positionX; set => SetField(ref _positionX, Math.Clamp(value, -16384, 16384)); }
    public double PositionY { get => _positionY; set => SetField(ref _positionY, Math.Clamp(value, -16384, 16384)); }

    // ---- effects, applied on the GPU while the cue plays (edits show live) ----
    /// <summary>Hue rotation in degrees.</summary>
    public double Hue { get => _hue; set => SetField(ref _hue, Math.Clamp(value, -180, 180)); }
    /// <summary>% (100 = unchanged, 0 = greys).</summary>
    public double Saturation { get => _saturation; set => SetField(ref _saturation, Math.Clamp(value, 0, 200)); }
    /// <summary>% (100 = unchanged).</summary>
    public double Contrast { get => _contrast; set => SetField(ref _contrast, Math.Clamp(value, 0, 200)); }
    /// <summary>% added to every channel (0 = unchanged).</summary>
    public double Brightness { get => _brightness; set => SetField(ref _brightness, Math.Clamp(value, -100, 100)); }
    public bool InvertColors { get => _invertColors; set => SetField(ref _invertColors, value); }

    /// <summary>Names of the properties that change the look of a playing cue (scale, position, effects).</summary>
    public static readonly IReadOnlySet<string> LookProperties = new HashSet<string>
    {
        nameof(ScaleX), nameof(ScaleY), nameof(PositionX), nameof(PositionY),
        nameof(Hue), nameof(Saturation), nameof(Contrast), nameof(Brightness), nameof(InvertColors),
    };
}

public sealed class VideoCue : VisualCue, ITrimmedMedia
{
    private Guid? _audioRouteId;
    private double _volumeDb;
    private bool _loop;
    private double _startTime;
    private double _endTime;
    private double? _mediaDuration;

    public override string TypeName => "Video";

    /// <summary>Audio route for the sound of the video; null = the first route of the workspace.</summary>
    public Guid? AudioRouteId { get => _audioRouteId; set => SetField(ref _audioRouteId, value); }

    public double VolumeDb { get => _volumeDb; set => SetField(ref _volumeDb, Math.Clamp(value, Decibels.Floor, 12)); }
    public override double? ListVolumeDb => VolumeDb;
    public bool Loop { get => _loop; set => SetField(ref _loop, value); }

    /// <summary>Playback starts from this position (seconds).</summary>
    public double StartTime { get => _startTime; set => SetField(ref _startTime, Math.Max(0, value)); }

    /// <summary>Playback stops at this position (seconds); 0 = end of file.</summary>
    public double EndTime { get => _endTime; set => SetField(ref _endTime, Math.Max(0, value)); }

    /// <summary>Length of the file, probed by the application (not persisted).</summary>
    [JsonIgnore] public double? MediaDuration { get => _mediaDuration; set => SetField(ref _mediaDuration, value); }

    public override double? Duration
        => Loop || MediaDuration is not double total ? null : MediaTrim.PlayLength(StartTime, EndTime, total);

    public override double? LoopPassLength
        => Loop && MediaDuration is double total ? MediaTrim.PlayLength(StartTime, EndTime, total) : null;

    /// <summary>
    /// "Hold on finish" (QLab's Hold at end): at the end of the file the last frame stays on screen and the cue stays
    /// running until stopped or faded. Its follow still fires at the end of the file. No effect with Loop; the final
    /// fade-out is not applied.
    /// </summary>
    public bool HoldAtEnd { get => _holdAtEnd; set => SetField(ref _holdAtEnd, value); }
    private bool _holdAtEnd;
}

public sealed class ImageCue : VisualCue
{
    private double _holdDuration;

    public override string TypeName => "Immagine";

    /// <summary>Seconds the image stays on screen; 0 = until stopped or faded.</summary>
    public double HoldDuration { get => _holdDuration; set => SetField(ref _holdDuration, Math.Max(0, value)); }

    public override double? Duration => HoldDuration > 0 ? HoldDuration : null;
}

/// <summary>
/// A live source (camera, HDMI capture card...) shown on a video route like a video, until stopped or faded.
/// Uses the capture device instead of a file: <see cref="MediaCue.FilePath"/> is not used.
/// </summary>
public sealed class LiveCue : VisualCue
{
    private string _deviceName = "";
    private string _audioDeviceName = "";
    private string _resolution = "";
    private double _frameRate;
    private Guid? _audioRouteId;
    private double _volumeDb;

    public override string TypeName => "Cattura";

    /// <summary>Video capture device, by its Windows name (as listed by DirectShow).</summary>
    public string DeviceName { get => _deviceName; set => SetField(ref _deviceName, value?.Trim() ?? ""); }

    /// <summary>Audio capture device for the source's sound (e.g. the HDMI audio of a capture card); empty = no sound.</summary>
    public string AudioDeviceName { get => _audioDeviceName; set => SetField(ref _audioDeviceName, value?.Trim() ?? ""); }

    /// <summary>Requested capture size as "1920x1080"; empty = the device's default.</summary>
    public string Resolution { get => _resolution; set => SetField(ref _resolution, NormalizeResolution(value)); }

    /// <summary>Requested capture frame rate; 0 = the device's default.</summary>
    public double FrameRate { get => _frameRate; set => SetField(ref _frameRate, Math.Clamp(value, 0, 240)); }

    /// <summary>Audio route for the source's sound; null = the first route of the workspace.</summary>
    public Guid? AudioRouteId { get => _audioRouteId; set => SetField(ref _audioRouteId, value); }

    public double VolumeDb { get => _volumeDb; set => SetField(ref _volumeDb, Math.Clamp(value, Decibels.Floor, 12)); }
    public override double? ListVolumeDb => VolumeDb;

    /// <summary>A live source never ends by itself.</summary>
    public override double? Duration => null;

    public override string Summary => string.IsNullOrWhiteSpace(DeviceName) ? "(nessuna sorgente)" : DeviceName;

    /// <summary>"1920 x 1080", "1920×1080" → "1920x1080"; anything unreadable → empty (device default).</summary>
    public static string NormalizeResolution(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var parts = value.Replace('×', 'x').Replace('X', 'x').Split('x', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 2 && int.TryParse(parts[0], out var w) && int.TryParse(parts[1], out var h) && w is > 0 and <= 8192 && h is > 0 and <= 8192
            ? $"{w}x{h}" : "";
    }
}

// ======================= MIDI =======================

public enum MidiMessageKind { NoteOn, NoteOff, ControlChange, ProgramChange, PitchBend, ShowControl, SysEx }

/// <summary>MIDI Show Control command bytes.</summary>
public enum MscCommand : byte
{
    Go = 0x01, Stop = 0x02, Resume = 0x03, TimedGo = 0x04, Load = 0x05, Set = 0x06,
    Fire = 0x07, AllOff = 0x08, Restore = 0x09, Reset = 0x0A, GoOff = 0x0B,
}

public sealed class MidiCue : Cue
{
    private string _deviceName = "";
    private MidiMessageKind _kind = MidiMessageKind.NoteOn;
    private int _channel = 1;
    private int _data1 = 60;
    private int _data2 = 100;
    private int _mscDeviceId = 0x7F;
    private int _mscCommandFormat = 0x01;
    private MscCommand _mscCommand = MscCommand.Go;
    private string _mscCueNumber = "";
    private string _mscCueList = "";
    private string _sysExHex = "F0 7D 00 F7";

    public override string TypeName => "MIDI";

    /// <summary>Output device name; empty = default device from the application settings.</summary>
    public string DeviceName { get => _deviceName; set => SetField(ref _deviceName, value ?? ""); }

    public MidiMessageKind Kind { get => _kind; set => SetField(ref _kind, value); }

    /// <summary>MIDI channel 1-16.</summary>
    public int Channel { get => _channel; set => SetField(ref _channel, Math.Clamp(value, 1, 16)); }

    /// <summary>Note / controller / program number, or the 14-bit value for pitch bend.</summary>
    public int Data1 { get => _data1; set => SetField(ref _data1, Math.Clamp(value, 0, 16383)); }

    /// <summary>Velocity / controller value.</summary>
    public int Data2 { get => _data2; set => SetField(ref _data2, Math.Clamp(value, 0, 127)); }

    public int MscDeviceId { get => _mscDeviceId; set => SetField(ref _mscDeviceId, Math.Clamp(value, 0, 127)); }

    /// <summary>MSC command format (0x01 = lighting, 0x10 = sound, 0x7F = all types...).</summary>
    public int MscCommandFormat { get => _mscCommandFormat; set => SetField(ref _mscCommandFormat, Math.Clamp(value, 0, 127)); }

    public MscCommand MscCommand { get => _mscCommand; set => SetField(ref _mscCommand, value); }
    public string MscCueNumber { get => _mscCueNumber; set => SetField(ref _mscCueNumber, value ?? ""); }
    public string MscCueList { get => _mscCueList; set => SetField(ref _mscCueList, value ?? ""); }

    /// <summary>Raw SysEx bytes in hex, e.g. "F0 7E 7F 06 01 F7".</summary>
    public string SysExHex { get => _sysExHex; set => SetField(ref _sysExHex, value ?? ""); }

    public override string Summary => Kind switch
    {
        MidiMessageKind.NoteOn => $"Note On ch{Channel} {Data1} vel {Data2}",
        MidiMessageKind.NoteOff => $"Note Off ch{Channel} {Data1}",
        MidiMessageKind.ControlChange => $"CC ch{Channel} #{Data1} = {Data2}",
        MidiMessageKind.ProgramChange => $"Program ch{Channel} {Data1}",
        MidiMessageKind.PitchBend => $"Pitch Bend ch{Channel} {Data1}",
        MidiMessageKind.ShowControl => $"MSC {MscCommand} {MscCueNumber}".TrimEnd(),
        MidiMessageKind.SysEx => $"SysEx {SysExHex}",
        _ => "",
    };
}

// ======================= Network =======================

public enum NetworkProtocol { OscUdp, OscTcp, Udp, Tcp }

public sealed class NetworkCue : Cue
{
    private NetworkProtocol _protocol = NetworkProtocol.OscUdp;
    private string _host = "127.0.0.1";
    private int _port = 53000;
    private string _oscAddress = "/";
    private string _oscArguments = "";
    private string _payload = "";

    public override string TypeName => "Rete";

    public NetworkProtocol Protocol { get => _protocol; set => SetField(ref _protocol, value); }
    public string Host { get => _host; set => SetField(ref _host, (value ?? "").Trim()); }
    public int Port { get => _port; set => SetField(ref _port, Math.Clamp(value, 1, 65535)); }

    public string OscAddress { get => _oscAddress; set => SetField(ref _oscAddress, (value ?? "").Trim()); }

    /// <summary>Space-separated OSC arguments: 1 → int, 1.5 → float, true/false → bool, "text" or text → string.</summary>
    public string OscArguments { get => _oscArguments; set => SetField(ref _oscArguments, value ?? ""); }

    /// <summary>Raw UDP/TCP text; supports \r \n \t \\ \0 and \xHH escapes.</summary>
    public string Payload { get => _payload; set => SetField(ref _payload, value ?? ""); }

    [JsonIgnore] public bool IsOsc => Protocol is NetworkProtocol.OscUdp or NetworkProtocol.OscTcp;

    public override string Summary => IsOsc
        ? $"{Host}:{Port} {OscAddress} {OscArguments}".TrimEnd()
        : $"{Protocol.ToString().ToUpperInvariant()} {Host}:{Port} \"{Payload}\"";

    protected override void OnPropertyChanged(string? propertyName = null)
    {
        base.OnPropertyChanged(propertyName);
        if (propertyName == nameof(Protocol)) base.OnPropertyChanged(nameof(IsOsc));
    }
}

// ======================= Control =======================

public sealed class WaitCue : Cue
{
    private double _waitDuration = 1;

    public override string TypeName => "Attesa";

    public double WaitDuration { get => _waitDuration; set => SetField(ref _waitDuration, Math.Max(0, value)); }

    public override double? Duration => WaitDuration;
}

public sealed class FadeCue : Cue
{
    private string _targetNumber = "";
    private double _fadeDuration = 3;
    private bool _fadeVolume = true;
    private double _targetVolumeDb = Decibels.Floor;
    private bool _fadeOpacity = true;
    private double _targetOpacity;
    private bool _stopWhenDone = true;

    public override string TypeName => "Fade";

    /// <summary>Number of the cue to fade (all running instances are affected).</summary>
    public string TargetNumber { get => _targetNumber; set => SetField(ref _targetNumber, (value ?? "").Trim()); }

    public double FadeDuration { get => _fadeDuration; set => SetField(ref _fadeDuration, Math.Max(0, value)); }
    public bool FadeVolume { get => _fadeVolume; set => SetField(ref _fadeVolume, value); }
    public double TargetVolumeDb { get => _targetVolumeDb; set => SetField(ref _targetVolumeDb, Math.Clamp(value, Decibels.Floor, 12)); }
    public bool FadeOpacity { get => _fadeOpacity; set => SetField(ref _fadeOpacity, value); }
    public double TargetOpacity { get => _targetOpacity; set => SetField(ref _targetOpacity, Math.Clamp(value, 0, 1)); }

    /// <summary>The list shows the level the fade gives its target.</summary>
    public override double? ListVolumeDb => FadeVolume ? TargetVolumeDb : null;
    public override double? ListOpacity => FadeOpacity ? TargetOpacity : null;
    public bool StopWhenDone { get => _stopWhenDone; set => SetField(ref _stopWhenDone, value); }

    public override double? Duration => FadeDuration;

    public override string Summary => string.IsNullOrEmpty(TargetNumber) ? "(nessun target)" : $"→ Cue {TargetNumber}";
}

public sealed class StopCue : Cue
{
    private string _targetNumber = "";
    private double _fadeTime;

    public override string TypeName => "Stop";

    /// <summary>Cue to stop; empty = stop everything.</summary>
    public string TargetNumber { get => _targetNumber; set => SetField(ref _targetNumber, (value ?? "").Trim()); }

    public double FadeTime { get => _fadeTime; set => SetField(ref _fadeTime, Math.Max(0, value)); }

    public override string Summary => string.IsNullOrEmpty(TargetNumber) ? "Tutte le cue" : $"→ Cue {TargetNumber}";
}

/// <summary>
/// An empty cue: a separator row in the cue list. Firing it does nothing and ends at once, so its follow and link
/// still fire (after its pre-wait and post-wait).
/// </summary>
public sealed class NoteCue : Cue
{
    public override string TypeName => "Nota";
}

// ======================= Groups =======================

/// <summary>What a GO on a group does (QLab's group modes).</summary>
/// <summary>
/// A group of cues: the cues right below it whose <see cref="Cue.GroupId"/> is its id. A GO on it starts its first
/// cue; the next ones start through their own follows, which never leave the group (where they stop, the playhead
/// goes on to the next cue of the group). The group runs while that chain runs, then its own follow fires.
/// <see cref="AllFollow"/> sets the follow of all its cues in one go.
/// </summary>
public sealed class GroupCue : Cue
{
    private ContinueMode _allFollow;
    private double? _childrenDuration;
    private bool _isCollapsed;

    public override string TypeName => "Gruppo";

    /// <summary>
    /// "All follow": changing it gives that follow to every cue of the group. Each cue can still be changed by hand
    /// afterwards.
    /// </summary>
    public ContinueMode AllFollow { get => _allFollow; set => SetField(ref _allFollow, value); }

    /// <summary>
    /// The "Mode" of files saved before "All follow" (Enter, Simultaneous, Sequence): read only, to convert them
    /// (<see cref="CueList.Normalize"/>); never written.
    /// </summary>
    [JsonPropertyName("Mode")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LegacyMode { get; set; }

    /// <summary>The list shows only the group's row (its cues are hidden). Saved with the workspace, as in QLab.</summary>
    public bool IsCollapsed { get => _isCollapsed; set => SetField(ref _isCollapsed, value); }

    /// <summary>Length of the group from its cues (set by the app, not persisted); null = unknown or endless.</summary>
    [JsonIgnore] public double? ChildrenDuration { get => _childrenDuration; set => SetField(ref _childrenDuration, value); }

    public override double? Duration => ChildrenDuration;

    public override string Summary => AllFollow switch
    {
        ContinueMode.AutoFollow => "All follow: auto",
        ContinueMode.WaitFollow => "All follow: wait",
        _ => "",
    };

    /// <summary>Gives <see cref="AllFollow"/> to these cues (the group's cues).</summary>
    public void ApplyAllFollow(IEnumerable<Cue> children)
    {
        foreach (var child in children) child.ContinueMode = AllFollow;
    }
}

// ======================= Show structure =======================

public enum ShowMarkerKind { Start, End }

/// <summary>
/// The fixed first and last rows of every workspace. They do nothing: START is where the playhead rests when the
/// workspace opens, END where it rests when the show is over, so the playhead always has a place to be.
/// They can't be deleted, moved or renamed (see <see cref="Workspace.EnsureShowMarkers"/>).
/// </summary>
public sealed class ShowMarkerCue : Cue
{
    public const string StartName = "--SHOW START--";
    public const string EndName = "--SHOW END--";

    public ShowMarkerKind Kind { get; set; }

    public override string TypeName => "Show";

    /// <summary>
    /// --SHOW START-- only: true = it has a GO of its own (the first GO does nothing, the next one starts the show);
    /// false = the first GO already starts the first cue (it auto-follows).
    /// </summary>
    [JsonIgnore]
    public bool HasOwnGo
    {
        get => ContinueMode == ContinueMode.DoNotContinue;
        set => ContinueMode = value ? ContinueMode.DoNotContinue : ContinueMode.AutoFollow;
    }

    protected override void OnPropertyChanged(string? propertyName = null)
    {
        base.OnPropertyChanged(propertyName);
        if (propertyName == nameof(ContinueMode)) base.OnPropertyChanged(nameof(HasOwnGo));
    }
    public override bool IsShowMarker => true;
    [JsonIgnore] public bool IsStart => Kind == ShowMarkerKind.Start;
    [JsonIgnore] public bool IsEnd => Kind == ShowMarkerKind.End;

    /// <summary>A new START has no GO of its own: the first GO starts the show.</summary>
    public static ShowMarkerCue Create(ShowMarkerKind kind)
        => new()
        {
            Kind = kind,
            Name = kind == ShowMarkerKind.Start ? StartName : EndName,
            ContinueMode = kind == ShowMarkerKind.Start ? ContinueMode.AutoFollow : ContinueMode.DoNotContinue,
        };
}
