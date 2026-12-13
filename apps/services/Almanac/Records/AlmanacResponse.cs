namespace Almanac.Records;

public record AlmanacResponse(
    SeasonInfo Season,
    DaylightInfo? Daylight,
    FrostInfo? Frost,
    string? Note,
    MoonInfo Moon
);

public record SeasonInfo(
    string Name,
    string Label,
    int DayOfSeason,
    int TotalDays,
    double Progress,
    string NextMarker,
    string NextMarkerDate,
    int DaysUntilMarker
);

public record DaylightInfo(
    double TrendMinutesPerDay,
    int DriftMinutes,
    string DriftReference,
    List<MilestoneInfo> Milestones
);

public record MilestoneInfo(
    string Label,
    string Date
);

public record FrostInfo(
    string Label,
    string Date,
    int DaysUntil
);


/// <param name="Yesterday">The moon 24 hours earlier — the frame's Night mode draws it beside tonight's.</param>
/// <param name="Tomorrow">The moon 24 hours on.</param>
/// <param name="Upcoming">The next four major phases, soonest first, each on its household-local date.</param>
public record MoonInfo(
    double Phase,
    string Name,
    int Illumination,
    string NextPhase,
    int DaysUntilNextPhase,
    MoonPhaseInfo Yesterday,
    MoonPhaseInfo Tomorrow,
    List<UpcomingMoonPhase> Upcoming
);

/// <param name="Phase">How far through the synodic month: 0 new, 0.5 full, up to 1.</param>
public record MoonPhaseInfo(
    double Phase,
    string Name,
    int Illumination
);

public record UpcomingMoonPhase(
    string Name,
    double Phase,
    string Date
);
