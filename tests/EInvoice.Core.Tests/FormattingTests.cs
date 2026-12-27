namespace EInvoice.Core.Tests;

public class FormattingTests
{
    private static readonly DateOnly Today = new(2026, 12, 27);

    [Theory]
    [InlineData("1.234,50", 1234.50)]
    [InlineData("12,5", 12.5)]
    [InlineData("12.50", 12.5)]
    [InlineData("1.500", 1500)]
    [InlineData("90 €", 90)]
    [InlineData("-3", -3)]
    public void Parses_German_numbers(string text, double expected)
    {
        Assert.True(German.TryParseNumber(text, out var value));
        Assert.Equal((decimal)expected, value);
    }

    [Fact]
    public void Completes_short_dates_with_the_current_year()
    {
        Assert.True(German.TryParseDate("3.1.", Today, out var date));
        Assert.Equal(new DateOnly(2026, 1, 3), date);
    }

    [Theory]
    [InlineData("31.2.2026")]
    [InlineData("1.13.2026")]
    [InlineData("0.1.2026")]
    [InlineData("tomorrow")]
    [InlineData(null)]
    public void Rejects_invalid_dates(string? text) => Assert.False(German.TryParseDate(text, Today, out _));

    [Theory]
    [InlineData("1,5", "Std.", 1.5, "")]
    [InlineData("1:30", "Std.", 1.5, "")]
    [InlineData("8:00-9:30", "Std.", 1.5, "8:00–9:30")]
    [InlineData("8 - 9.30 Uhr", "UE", 2, "8:00–9:30")]
    [InlineData("2", "UE", 2, "")]
    [InlineData("1:30", "UE", 2, "")]
    [InlineData("22-1", "Std.", 3, "22:00–1:00")]
    [InlineData("2 Std.", "Std.", 2, "")]
    public void Parses_worked_time(string text, string unit, double expectedQuantity, string expectedSpan)
    {
        Assert.True(TimeInput.TryParse(text, unit, out var quantity, out var span));
        Assert.Equal((decimal)expectedQuantity, quantity);
        Assert.Equal(expectedSpan, span);
    }

    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("-2")]
    [InlineData("25")]
    [InlineData("8:70-9")]
    [InlineData("8-8")]
    [InlineData("a lot")]
    public void Rejects_invalid_worked_time(string text) => Assert.False(TimeInput.TryParse(text, Units.Hour, out _, out _));

    [Theory]
    [InlineData("RE-{YYYY}-{NNNN}", "RE-2026-0042")]
    [InlineData("{YY}{MM}-{NN}", "2612-42")]
    [InlineData("{N}", "42")]
    public void Formats_document_numbers(string pattern, string expected)
    {
        Assert.True(NumberPattern.IsValid(pattern));
        Assert.Equal(expected, NumberPattern.Format(pattern, Today, 42));
    }

    [Theory]
    [InlineData("RE-{YYYY}")]
    [InlineData("{NN}-{NN}")]
    [InlineData("{X}-{NN}")]
    public void Rejects_invalid_number_patterns(string pattern) => Assert.False(NumberPattern.IsValid(pattern));
}
