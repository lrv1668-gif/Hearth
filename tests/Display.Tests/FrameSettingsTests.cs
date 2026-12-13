using Display.Records;

namespace Display.Tests;

public sealed class FrameSettingsTests
{
    private static readonly FrameSettings Valid =
        new("almanac", "inter", "portrait", ["arc", "today", "moon"], [], 30);

    [Fact]
    public void Validate_WellFormed_ReturnsNull()
    {
        Assert.Null(Valid.Validate());
    }

    [Theory]
    [InlineData(FrameSettings.MinPhotoIntervalMinutes - 1)]
    [InlineData(FrameSettings.MaxPhotoIntervalMinutes + 1)]
    public void Validate_PhotoIntervalOutOfRange_ReturnsError(int minutes)
    {
        Assert.NotNull((Valid with { PhotoIntervalMinutes = minutes }).Validate());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(180)]
    public void Validate_PortraitRotationNotAQuarterTurn_ReturnsError(int degrees)
    {
        Assert.NotNull((Valid with { PortraitRotation = degrees }).Validate());
    }

    [Theory]
    [InlineData(49)]
    [InlineData(151)]
    public void Validate_PhotoAdjustOutOfRange_ReturnsError(int percent)
    {
        Assert.NotNull((Valid with { PhotoBrightness = percent }).Validate());
        Assert.NotNull((Valid with { PhotoContrast = percent }).Validate());
        Assert.NotNull((Valid with { PhotoSaturation = percent }).Validate());
    }

    [Theory]
    [InlineData(50)]
    [InlineData(150)]
    public void Validate_PhotoAdjustAtBounds_IsValid(int percent)
    {
        Assert.Null((Valid with { PhotoBrightness = percent, PhotoContrast = percent, PhotoSaturation = percent }).Validate());
    }

    [Theory]
    [InlineData(90)]
    [InlineData(151)]
    public void Validate_TextSizeOutOfRange_ReturnsError(int percent)
    {
        Assert.NotNull((Valid with { TextSize = percent }).Validate());
    }

    [Theory]
    [InlineData("")]
    [InlineData("inky")]
    public void Validate_UnknownDithering_ReturnsError(string dithering)
    {
        Assert.NotNull((Valid with { Dithering = dithering }).Validate());
    }

    [Fact]
    public void Validate_CounterClockwisePortrait_ReturnsNull()
    {
        Assert.Null((Valid with { PortraitRotation = 270, PhotoIntervalMinutes = 360 }).Validate());
    }

    [Fact]
    public void Validate_UnknownPhotoCard_ReturnsError()
    {
        Assert.NotNull((Valid with { PhotoCard = "poster" }).Validate());
    }

    [Fact]
    public void Validate_BlankPhotoId_ReturnsError()
    {
        Assert.NotNull((Valid with { PhotoIds = ["abc", " "] }).Validate());
    }

    [Fact]
    public void Validate_TooManyPhotoIds_ReturnsError()
    {
        var ids = Enumerable.Range(0, FrameSettings.MaxPhotoIds + 1).Select(i => $"p{i}").ToList();
        Assert.NotNull((Valid with { PhotoIds = ids }).Validate());
    }

    [Fact]
    public void Validate_NoteWithinLimits_ReturnsNull()
    {
        var body = string.Join('\n', Enumerable.Repeat("No shoes inside", FrameSettings.MaxNoteLines));
        Assert.Null((Valid with { NoteTitle = "House rules", NoteBody = body }).Validate());
    }

    [Fact]
    public void Validate_GuestWithinLimits_ReturnsNull()
    {
        var notes = string.Join('\n', Enumerable.Repeat("Towels in the hall", FrameSettings.MaxGuestNoteLines));
        Assert.Null((Valid with
        {
            GuestNetwork = new string('n', FrameSettings.MaxGuestNetwork),
            GuestPassword = new string('p', FrameSettings.MaxGuestPassword),
            GuestSecurity = "nopass",
            GuestNotes = notes,
        }).Validate());
    }

    [Fact]
    public void Validate_GuestOutOfBounds_ReturnsError()
    {
        Assert.NotNull((Valid with { GuestNetwork = new string('n', FrameSettings.MaxGuestNetwork + 1) }).Validate());
        Assert.NotNull((Valid with { GuestPassword = new string('p', FrameSettings.MaxGuestPassword + 1) }).Validate());
        Assert.NotNull((Valid with { GuestSecurity = "WPA3" }).Validate());
        Assert.NotNull((Valid with { GuestTitle = new string('t', FrameSettings.MaxGuestTitle + 1) }).Validate());
        Assert.NotNull((Valid with { GuestNotes = string.Join('\n', Enumerable.Repeat("x", FrameSettings.MaxGuestNoteLines + 1)) }).Validate());
    }

    private static readonly CustomFrameTheme Custom = new(
        "#ffffff", "#000000", "#5e5b91", "#5e5b91", "#f16f74", "#5e5b91", "#ffffdb", "#ffffb7", "#f8b771");

    [Fact]
    public void Validate_CustomTheme_ReturnsNull()
    {
        Assert.Null((Valid with { Theme = "custom", CustomTheme = Custom }).Validate());
        Assert.Null((Valid with { CustomTheme = Custom with { Paper = "#000000" } }).Validate());
    }

    [Fact]
    public void Validate_CustomThemeOffPaperOrNotHex_ReturnsError()
    {
        // Its colours become inline CSS on /frame, so nothing but #rrggbb gets through
        Assert.NotNull((Valid with { CustomTheme = Custom with { Paper = "#ffff6e" } }).Validate());
        Assert.NotNull((Valid with { CustomTheme = Custom with { Text = "red" } }).Validate());
        Assert.NotNull((Valid with { CustomTheme = Custom with { Accent = "#fff; }" } }).Validate());
        Assert.NotNull((Valid with { CustomTheme = Custom with { Band = "#FFFFB7" } }).Validate());
        Assert.NotNull((Valid with { CustomTheme = Custom with { Golden = null! } }).Validate());
    }

    [Fact]
    public void Validate_NoteTooLong_ReturnsError()
    {
        Assert.NotNull((Valid with { NoteTitle = new string('a', FrameSettings.MaxNoteTitle + 1) }).Validate());
        Assert.NotNull((Valid with { NoteBody = new string('a', FrameSettings.MaxNoteBody + 1) }).Validate());
        Assert.NotNull((Valid with { NoteBody = string.Join('\n', Enumerable.Repeat("x", FrameSettings.MaxNoteLines + 1)) }).Validate());
    }

    [Fact]
    public void Validate_UnknownOrientation_ReturnsError()
    {
        Assert.NotNull((Valid with { Orientation = "sideways" }).Validate());
    }

    [Fact]
    public void Validate_TooManyWidgetsInAColumn_ReturnsError()
    {
        Assert.NotNull((Valid with { Right = ["a", "b", "c", "d"] }).Validate());
    }

    [Fact]
    public void Validate_WidgetInBothColumns_ReturnsError()
    {
        Assert.NotNull((Valid with { Right = ["today"] }).Validate());
    }

    [Fact]
    public void Validate_TemplateWithEmptySlots_ReturnsNull()
    {
        Assert.Null((Valid with { Template = "quad", Slots = ["", "moon", "", "quote"] }).Validate());
    }

    [Fact]
    public void Validate_WidgetInTwoSlots_ReturnsError()
    {
        Assert.NotNull((Valid with { Template = "halves", Slots = ["moon", "moon"] }).Validate());
    }

    [Fact]
    public void Validate_TooManySlots_ReturnsError()
    {
        Assert.NotNull((Valid with { Slots = ["a", "b", "c", "d", "e", "f", "g"] }).Validate());
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Validate_BlankTemplate_ReturnsError(string template)
    {
        Assert.NotNull((Valid with { Template = template }).Validate());
    }

    [Theory]
    [InlineData(29)]
    [InlineData(71)]
    public void Validate_SplitOutOfRange_ReturnsError(int split)
    {
        Assert.NotNull((Valid with { Split = split }).Validate());
    }

    [Fact]
    public void Validate_UnknownAmbientPosition_ReturnsError()
    {
        Assert.NotNull((Valid with { AmbientPosition = "middle" }).Validate());
    }

    [Fact]
    public void Deserialize_WithoutAmbientPosition_DefaultsToBottomLeft()
    {
        var options = new System.Text.Json.JsonSerializerOptions { PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.SnakeCaseLower };
        var json = """{"theme":"almanac","font":"inter","orientation":"landscape","left":[],"right":[],"split":50}""";

        var settings = System.Text.Json.JsonSerializer.Deserialize<FrameSettings>(json, options)!;

        Assert.Equal("bottom-left", settings.AmbientPosition);
        Assert.Equal("unsplash", settings.PhotoSource);
        Assert.Equal((1600, 1200), (settings.Width, settings.Height));
        Assert.Equal(FrameSettings.DefaultTextSize, settings.TextSize);
        Assert.Equal(FrameSettings.DefaultTemplate, settings.Template);
        Assert.Equal(FrameSettings.DefaultPhotoAdjust, settings.PhotoBrightness);
        Assert.Null(settings.Validate());
    }

    [Fact]
    public void Sources_NoneTicked_ReadsTheSingleChoice()
    {
        Assert.Equal(["unsplash"], Valid.Sources);
        Assert.Equal(["local", "unsplash"], (Valid with { PhotoSource = "both" }).Sources);
        Assert.Equal(["local"], (Valid with { PhotoSource = "local", PhotoSources = [] }).Sources);
    }

    [Fact]
    public void Sources_Ticked_BeatTheSingleChoice()
    {
        Assert.Equal(["art", "local"], (Valid with { PhotoSource = "both", PhotoSources = ["art", "local"] }).Sources);
    }

    [Fact]
    public void Validate_RepeatedPhotoSource_ReturnsError()
    {
        Assert.NotNull((Valid with { PhotoSources = ["art", "art"] }).Validate());
        Assert.NotNull((Valid with { PhotoSources = [""] }).Validate());
        Assert.Null((Valid with { PhotoSources = ["unsplash", "art", "local"] }).Validate());
    }

    [Fact]
    public void Validate_BlankArtCategory_ReturnsError()
    {
        Assert.NotNull((Valid with { ArtCategories = ["landscapes", " "] }).Validate());
    }

    [Fact]
    public void Validate_BlankPhotoSource_ReturnsError()
    {
        Assert.NotNull((Valid with { PhotoSource = "" }).Validate());
    }

    [Fact]
    public void Validate_BlankPhotoCategory_ReturnsError()
    {
        Assert.NotNull((Valid with { PhotoCategories = ["nature", " "] }).Validate());
    }

    [Fact]
    public void Validate_BlankTheme_ReturnsError()
    {
        Assert.NotNull((Valid with { Theme = " " }).Validate());
    }

    [Theory]
    [InlineData(199, 199)]
    [InlineData(4001, 1200)]
    public void Validate_SizeOutOfRange_ReturnsError(int width, int height)
    {
        Assert.NotNull((Valid with { Width = width, Height = height }).Validate());
    }

    [Fact]
    public void Validate_HeightAboveWidth_ReturnsError()
    {
        Assert.NotNull((Valid with { Width = 480, Height = 800 }).Validate());
    }

    [Fact]
    public void Validate_CustomLandscapeSize_ReturnsNull()
    {
        Assert.Null((Valid with { Width = 800, Height = 480 }).Validate());
    }

    [Theory]
    [InlineData("23:00", "06:00")]
    [InlineData("01:00", "05:30")]
    public void Validate_QuietHours_ReturnsNull(string start, string end)
    {
        Assert.Null((Valid with { QuietStart = start, QuietEnd = end }).Validate());
    }

    [Theory]
    [InlineData("23:00", null)]
    [InlineData(null, "06:00")]
    [InlineData("23:00", "23:00")]
    [InlineData("11pm", "06:00")]
    [InlineData("25:00", "06:00")]
    public void Validate_BadQuietHours_ReturnsError(string? start, string? end)
    {
        Assert.NotNull((Valid with { QuietStart = start, QuietEnd = end }).Validate());
    }
}
