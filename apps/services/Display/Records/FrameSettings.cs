using System.Globalization;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Display.Records;

/// <summary>
/// The e-paper frame's look, Daily layout, Ambient photos and per-mode choices — one shared record for
/// every client, since the frame is a single physical display (the browser /ambient
/// slideshow reads the photo choices too). Theme, font, widget and category ids are
/// the frontend's (constants/frameThemes.ts, fontThemes.ts, frameWidgets.ts,
/// ambient.ts); the frontend drops unknown ids when it reads them.
/// </summary>
public sealed record FrameSettings(
    string Theme,
    string Font,
    string Orientation,
    IReadOnlyList<string> Left,
    IReadOnlyList<string> Right,
    int Split,
    // Where Ambient mode's info card sits. Defaulted so older payloads and rows still read.
    string AmbientPosition = FrameSettings.DefaultAmbientPosition,
    // Ambient photos as a single choice — "unsplash", "local" (uploads) or "both" — read only
    // when PhotoSources is empty (settings saved before it), plus the Unsplash categories to
    // draw from. Defaulted like AmbientPosition.
    string PhotoSource = FrameSettings.DefaultPhotoSource,
    IReadOnlyList<string>? PhotoCategories = null,
    // The panel's native (landscape) size in pixels; portrait swaps it. Defaulted to
    // the Inky Impression 13.3" so older payloads and rows still read.
    int Width = FrameSettings.DefaultWidth,
    int Height = FrameSettings.DefaultHeight,
    // Photo mode: the uploads to show (one pins it, several make an album) and how much
    // of Ambient's info card to keep — "full", "caption" or "none".
    IReadOnlyList<string>? PhotoIds = null,
    string PhotoCard = FrameSettings.DefaultPhotoCard,
    // Countdown mode: the countdown task to show; null shows the next one coming up.
    int? CountdownId = null,
    // Note mode: your own text — a heading and a body, one line per rule or item.
    string? NoteTitle = null,
    string? NoteBody = null,
    // GET /display/frame: how long Ambient and Photo keep a photo before the next render
    // picks another (each change is a full ~30 s panel refresh), and which way a portrait
    // frame is turned onto the panel's native landscape (clockwise degrees, 90 or 270).
    int PhotoIntervalMinutes = FrameSettings.DefaultPhotoIntervalMinutes,
    int PortraitRotation = FrameSettings.DefaultPortraitRotation,
    // The frame's reading type (titles down to captions) and icons, as a percent of the
    // panel's tuned sizes — larger fills a big panel at the cost of list items per widget.
    int TextSize = FrameSettings.DefaultTextSize,
    // GET /display/frame: who dithers it — "hearth" (the renderer, per mode) or "frame"
    // (sent undithered, so a client like inkypull lets inky Floyd–Steinberg it on the Pi).
    string Dithering = FrameSettings.DefaultDithering,
    // GET /display/frame: a nightly "HH:mm" window (household time) in which the panel keeps
    // its picture instead of redrawing on the interval; both or neither. See QuietHours.
    string? QuietStart = null,
    string? QuietEnd = null,
    // Daily's layout template (the frontend's constants/frameTemplates.ts) and its widget
    // per slot, "" for an empty slot. "columns" lays out Left/Right/Split instead.
    string Template = FrameSettings.DefaultTemplate,
    IReadOnlyList<string>? Slots = null,
    // Guest mode: a heading (null shows "Welcome"), the guest Wi-Fi as a QR code to join
    // it — its name, password and security ("WPA", "WEP" or "nopass") — and a few notes.
    // Read only through GET /display/settings, never put in the /frame URL.
    string? GuestTitle = null,
    string? GuestNetwork = null,
    string? GuestPassword = null,
    string GuestSecurity = FrameSettings.DefaultGuestSecurity,
    string? GuestNotes = null,
    // The Custom theme's colours (Theme "custom"), built in Settings → Frame. Which colours
    // print well is the frontend's call (lib/frame/customTheme.ts); this only holds them to
    // hex colours, since /frame sets them as inline CSS.
    CustomFrameTheme? CustomTheme = null,
    // Photo adjustments for frames Hearth dithers, in percent (100 leaves the photo as it is):
    // a CSS filter on the frame's photos and album art before the capture, so a photo can be
    // lifted toward how inky's dithering shows it. Never sent when the frame client dithers.
    int PhotoBrightness = FrameSettings.DefaultPhotoAdjust,
    int PhotoContrast = FrameSettings.DefaultPhotoAdjust,
    int PhotoSaturation = FrameSettings.DefaultPhotoAdjust,
    // Ambient photos: the sources ticked — "unsplash", "art" (museum paintings), "local" (uploads) —
    // drawn from evenly, and the art categories to draw on. Empty sources reads PhotoSource, the
    // single choice saved before this; see Sources.
    IReadOnlyList<string>? PhotoSources = null,
    IReadOnlyList<string>? ArtCategories = null
)
{
    public const string DefaultPhotoSource = "unsplash";
    public const int MaxPhotoCategories = 20;
    public const int MaxPhotoSources = 5;

    /// <summary>
    /// The Ambient photo sources to draw from: <see cref="PhotoSources"/>, or — when it's empty, as
    /// in settings saved before it — the single <see cref="PhotoSource"/>, "both" being the uploads
    /// and Unsplash.
    /// </summary>
    [JsonIgnore]
    public IReadOnlyList<string> Sources =>
        PhotoSources is { Count: > 0 } sources ? sources
        : PhotoSource == "both" ? ["local", "unsplash"]
        : [string.IsNullOrWhiteSpace(PhotoSource) ? DefaultPhotoSource : PhotoSource];

    public const string DefaultAmbientPosition = "bottom-left";
    public static readonly string[] AmbientPositions =
        ["top-left", "top-middle", "top-right", "bottom-left", "bottom-middle", "bottom-right"];

    public const string DefaultPhotoCard = "full";
    public static readonly string[] PhotoCards = ["full", "caption", "none"];
    public const int MaxPhotoIds = 500;

    public const int MaxNoteTitle = 80;
    public const int MaxNoteBody = 600;
    public const int MaxNoteLines = 12;

    public const int MaxGuestTitle = 80;
    // An SSID is at most 32 bytes and a WPA passphrase 63 characters
    public const int MaxGuestNetwork = 32;
    public const int MaxGuestPassword = 63;
    public const int MaxGuestNotes = 300;
    public const int MaxGuestNoteLines = 6;
    public const string DefaultGuestSecurity = "WPA";
    public static readonly string[] GuestSecurities = ["WPA", "WEP", "nopass"];

    public const int DefaultPhotoIntervalMinutes = 60;
    public const int MinPhotoIntervalMinutes = 15;
    public const int MaxPhotoIntervalMinutes = 1440;

    public const int DefaultPortraitRotation = 90;

    public const int DefaultTextSize = 100;
    public const int MinTextSize = 100;
    public const int MaxTextSize = 150;

    public const int DefaultPhotoAdjust = 100;
    public const int MinPhotoAdjust = 50;
    public const int MaxPhotoAdjust = 150;

    public const string DefaultDithering = "hearth";
    public static readonly string[] Ditherings = ["hearth", "frame"];

    [JsonIgnore] public TimeOnly? QuietStartTime => ParseTime(QuietStart);
    [JsonIgnore] public TimeOnly? QuietEndTime => ParseTime(QuietEnd);

    private static TimeOnly? ParseTime(string? value) =>
        TimeOnly.TryParseExact(value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            ? time
            : null;

    public const int DefaultWidth = 1600;
    public const int DefaultHeight = 1200;
    public const int MinSize = 200;
    public const int MaxSize = 4000;

    public const int MaxColumnWidgets = 3;

    public const string DefaultTemplate = "columns";
    public const int MaxTemplateLength = 40;
    public const int MaxSlots = 6;
    public const int MinSplit = 30;
    public const int MaxSplit = 70;

    /// <summary>Why the settings can't be saved, or null when they're valid.</summary>
    public string? Validate()
    {
        if (string.IsNullOrWhiteSpace(Theme)) return "theme required";
        if (string.IsNullOrWhiteSpace(Font)) return "font required";
        if (Orientation is not ("landscape" or "portrait")) return "orientation must be landscape or portrait";
        if (Left is null || Right is null) return "left and right columns required";
        if (Left.Count > MaxColumnWidgets || Right.Count > MaxColumnWidgets)
            return $"at most {MaxColumnWidgets} widgets per column";
        var all = Left.Concat(Right).ToList();
        if (all.Any(string.IsNullOrWhiteSpace)) return "widget ids must not be blank";
        if (all.Distinct().Count() != all.Count) return "a widget can appear only once";
        if (Split is < MinSplit or > MaxSplit) return $"split must be {MinSplit}–{MaxSplit}";
        if (string.IsNullOrWhiteSpace(Template) || Template.Length > MaxTemplateLength) return "template required";
        if (Slots is { } slots)
        {
            if (slots.Count > MaxSlots) return $"at most {MaxSlots} slots";
            var placed = slots.Where(s => s != "").ToList();
            if (placed.Any(string.IsNullOrWhiteSpace)) return "slot ids must not be blank";
            if (placed.Distinct().Count() != placed.Count) return "a widget can fill only one slot";
        }
        if (!AmbientPositions.Contains(AmbientPosition))
            return $"ambient_position must be one of {string.Join(", ", AmbientPositions)}";
        if (string.IsNullOrWhiteSpace(PhotoSource) || PhotoSource.Length > 40) return "photo_source required";
        if (PhotoSources is { } sources &&
            (sources.Count > MaxPhotoSources || sources.Any(s => string.IsNullOrWhiteSpace(s) || s.Length > 40) ||
             sources.Distinct().Count() != sources.Count))
            return $"at most {MaxPhotoSources} photo sources, none blank or repeated";
        if (ArtCategories is { } art && (art.Count > MaxPhotoCategories || art.Any(string.IsNullOrWhiteSpace)))
            return $"at most {MaxPhotoCategories} art categories, none blank";
        if (PhotoCategories is { } categories &&
            (categories.Count > MaxPhotoCategories || categories.Any(string.IsNullOrWhiteSpace)))
            return $"at most {MaxPhotoCategories} photo categories, none blank";
        if (Width is < MinSize or > MaxSize || Height is < MinSize or > MaxSize)
            return $"width and height must be {MinSize}–{MaxSize}";
        if (PhotoIds is { } ids && (ids.Count > MaxPhotoIds || ids.Any(string.IsNullOrWhiteSpace)))
            return $"at most {MaxPhotoIds} photo ids, none blank";
        if (!PhotoCards.Contains(PhotoCard)) return $"photo_card must be one of {string.Join(", ", PhotoCards)}";
        if (NoteTitle is { Length: > MaxNoteTitle }) return $"note_title must be at most {MaxNoteTitle} characters";
        if (NoteBody is { Length: > MaxNoteBody }) return $"note_body must be at most {MaxNoteBody} characters";
        if (NoteBody is not null && NoteBody.Split('\n').Length > MaxNoteLines)
            return $"note_body must be at most {MaxNoteLines} lines";
        if (Width < Height) return "width must be ≥ height (the panel's native landscape size)";
        if (PhotoIntervalMinutes is < MinPhotoIntervalMinutes or > MaxPhotoIntervalMinutes)
            return $"photo_interval_minutes must be {MinPhotoIntervalMinutes}–{MaxPhotoIntervalMinutes}";
        if (PortraitRotation is not (90 or 270)) return "portrait_rotation must be 90 or 270";
        if (TextSize is < MinTextSize or > MaxTextSize) return $"text_size must be {MinTextSize}–{MaxTextSize}";
        if (!Ditherings.Contains(Dithering)) return $"dithering must be one of {string.Join(", ", Ditherings)}";
        if (new[] { PhotoBrightness, PhotoContrast, PhotoSaturation }.Any(p => p is < MinPhotoAdjust or > MaxPhotoAdjust))
            return $"photo_brightness, photo_contrast and photo_saturation must be {MinPhotoAdjust}–{MaxPhotoAdjust}";
        if ((QuietStart is null) != (QuietEnd is null)) return "quiet_start and quiet_end go together";
        if (QuietStart is not null && (QuietStartTime is null || QuietEndTime is null))
            return "quiet_start and quiet_end must be HH:mm";
        if (QuietStart is not null && QuietStartTime == QuietEndTime) return "quiet hours must not start and end at the same time";
        if (GuestTitle is { Length: > MaxGuestTitle }) return $"guest_title must be at most {MaxGuestTitle} characters";
        if (GuestNetwork is { Length: > MaxGuestNetwork }) return $"guest_network must be at most {MaxGuestNetwork} characters";
        if (GuestPassword is { Length: > MaxGuestPassword }) return $"guest_password must be at most {MaxGuestPassword} characters";
        if (!GuestSecurities.Contains(GuestSecurity)) return $"guest_security must be one of {string.Join(", ", GuestSecurities)}";
        if (GuestNotes is { Length: > MaxGuestNotes }) return $"guest_notes must be at most {MaxGuestNotes} characters";
        if (GuestNotes is not null && GuestNotes.Split('\n').Length > MaxGuestNoteLines)
            return $"guest_notes must be at most {MaxGuestNoteLines} lines";
        if (CustomTheme?.Validate() is { } custom) return custom;
        return null;
    }
}

/// <summary>
/// The frame's Custom theme as colour roles — paper, type, lines, marks and fills — that the
/// frontend expands into the full set of frame tokens.
/// </summary>
public sealed partial record CustomFrameTheme(
    string Paper,
    string Text,
    string Secondary,
    string Rule,
    string Accent,
    string Block,
    string Surface,
    string Band,
    string Golden
)
{
    public static readonly string[] Papers = ["#ffffff", "#000000"];

    [GeneratedRegex("^#[0-9a-f]{6}$")]
    private static partial Regex HexColour();

    /// <summary>Why the theme can't be saved, or null when it's valid.</summary>
    public string? Validate()
    {
        if (!Papers.Contains(Paper)) return "custom_theme.paper must be #ffffff or #000000";
        string?[] colours = [Text, Secondary, Rule, Accent, Block, Surface, Band, Golden];
        return colours.All(c => c is not null && HexColour().IsMatch(c))
            ? null
            : "custom_theme colours must be lowercase #rrggbb";
    }
}
