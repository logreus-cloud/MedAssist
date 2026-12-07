using System.Globalization;
using MedAssist.Core.Clinics;
using Xunit;

namespace MedAssist.Tests.Clinics;

public sealed class OverpassQueryTests
{
    [Fact]
    public void Build_UsesInvariantCultureUnderRussianLocale()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
            string query = OverpassQuery.Build(55.7558, 37.6173, 1500);

            Assert.Equal(
                "[out:json][timeout:25];nwr[\"amenity\"~\"^(clinic|hospital|doctors)$\"](around:1500,55.7558,37.6173);out center tags 200;",
                query);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Theory]
    [InlineData(100, 500)]
    [InlineData(500, 500)]
    [InlineData(3000, 3000)]
    [InlineData(50000, 20000)]
    public void Build_ClampsRadius(int inputRadius, int expectedRadius)
    {
        string query = OverpassQuery.Build(55.0, 37.0, inputRadius);
        Assert.Contains($"(around:{expectedRadius},", query);
    }
}
