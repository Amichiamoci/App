using Amichiamoci.App.Models;

namespace Amichiamoci.Tests.Services;

public class TaxCodeTests
{
    private static readonly DateOnly Today = new(2026, 12, 19);

    [Theory]
    [InlineData("tsttst00b29h501k", "2000-02-29", "Roma")]
    [InlineData("TSTTSTLLBNVHRLMW", "2000-02-29", "Roma")]
    [InlineData("TSTTST85T71Z110M", "1985-12-31", "Francia")]
    [InlineData("TSTTST26T31H501O", "1926-12-31", "Roma")]
    [InlineData("TSTTST22A01A001B", "2022-01-01", "Abano Terme")]
    [InlineData("TSTTST90A01A012V", "1990-01-01", "Abetone")] // Merged into another town in 2017
    [InlineData("TSTTST85A01Z118K", "1985-01-01", "Jugoslavia")]
    public void DerivesBirthDetails(string input, string date, string place)
    {
        var result = DecodedTaxCode.Parse(input, Today);
        Assert.NotNull(result);
        Assert.Equal(input.ToUpperInvariant(), result.Value);
        Assert.Equal(date, result.BirthDate.ToString("yyyy-MM-dd"));
        Assert.Equal(place, result.BirthPlace);
    }

    [Theory]
    [InlineData("2026-02-27", 25)]
    [InlineData("2026-02-28", 26)]
    [InlineData("2028-02-28", 27)]
    [InlineData("2028-02-29", 28)]
    public void AgeChangesOnTheBirthday(string day, int age) =>
        Assert.Equal(age, DecodedTaxCode.Parse("TSTTST00B29H501K", Today)!.AgeOn(DateOnly.Parse(day)));

    [Theory]
    [InlineData(null)]
    [InlineData("TSTTST00B29H501X")]
    [InlineData("TSTTST01B29H501L")]
    [InlineData("TSTTST90D31H501R")]
    [InlineData("TSTTST00F29H501K")]
    [InlineData("TSTTST85A01X999N")]
    [InlineData("W32A:79CVVL:2PRA")]
    [InlineData("GFQPEPYLJTGZ5CMF")]
    [InlineData("YFYETBX7C84NP3MH")]
    [InlineData("SKICJFB3ZUOR2IIT")]
    public void RejectsInvalidCodes(string? input) => Assert.Null(DecodedTaxCode.Parse(input, Today));
}
