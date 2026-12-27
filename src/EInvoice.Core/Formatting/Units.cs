using EInvoice.Core.Resources;

namespace EInvoice.Core;

/// <summary>Units of measure, identified by the German label printed on the invoice.</summary>
public static class Units
{
    /// <summary>"One" in UN/ECE Recommendation 20, the fallback for units without a code of their own.</summary>
    private const string GenericCode = "C62";

    public static readonly string Hour = GermanTexts.UnitHour;
    /// <summary>A lesson of 45 minutes.</summary>
    public static readonly string Lesson = GermanTexts.UnitLesson;
    public static readonly string Piece = GermanTexts.UnitPiece;
    public static readonly string FlatRate = GermanTexts.UnitFlatRate;

    /// <summary>Maps each label to its code from UN/ECE Recommendation 20.</summary>
    private static readonly Dictionary<string, string> Codes = new()
    {
        [Hour] = "HUR",
        [Piece] = "H87",
        [FlatRate] = "LS",
        [GermanTexts.UnitDay] = "DAY",
        [GermanTexts.UnitMonth] = "MON",
        [GermanTexts.UnitMinute] = "MIN",
        ["m"] = "MTR",
        ["m²"] = "MTK",
        ["m³"] = "MTQ",
        ["km"] = "KMT",
        ["kg"] = "KGM",
        ["t"] = "TNE",
        ["l"] = "LTR",
        [Lesson] = GenericCode,
    };

    public static IReadOnlyList<string> All { get; } = [.. Codes.Keys];

    public static string Code(string unit) => Codes.GetValueOrDefault(unit.Trim(), GenericCode);

    public static decimal MinutesPer(string unit) => unit == Lesson ? 45 : 60;
}
