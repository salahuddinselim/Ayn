using System;
using WindowsBuddy.Tools.Weather;
using Xunit;

namespace Ayn.Tests;

/// <summary>The second weather source: parses wttr.in j1 replies and maps their codes.</summary>
public class WttrFallbackTests
{
    private const string Sample = @"{
  ""current_condition"": [{
    ""temp_C"": ""22"", ""FeelsLikeC"": ""21"", ""humidity"": ""70"", ""windspeedKmph"": ""11"",
    ""uvIndex"": ""4"", ""weatherCode"": ""116"", ""weatherDesc"": [{ ""value"": ""Partly cloudy"" }]
  }],
  ""weather"": [{
    ""date"": ""2026-11-30"", ""maxtempC"": ""25"", ""mintempC"": ""15"",
    ""astronomy"": [{ ""sunrise"": ""06:20 AM"", ""sunset"": ""05:10 PM"" }],
    ""hourly"": [
      { ""time"": ""0"", ""tempC"": ""16"", ""weatherCode"": ""113"" },
      { ""time"": ""1200"", ""tempC"": ""24"", ""weatherCode"": ""302"" }
    ]
  }]
}";

    [Fact]
    public void Current_IsReadFromTheReply()
    {
        var target = new WeatherData();
        Assert.True(WttrFallback.TryApply(Sample, target));
        Assert.Equal(22, target.Temperature);
        Assert.Equal(21, target.FeelsLike);
        Assert.Equal(70, target.Humidity);
        Assert.Equal(2, target.WeatherCode);   // partly cloudy
    }

    [Fact]
    public void Forecast_HasHighAndLow()
    {
        var target = new WeatherData();
        WttrFallback.TryApply(Sample, target);
        var day = Assert.Single(target.Forecast);
        Assert.Equal(25, day.MaxTemp);
        Assert.Equal(15, day.MinTemp);
        Assert.Equal("06:20 AM", target.Sunrise);
    }

    [Fact]
    public void Hourly_UsesFullTimestamps()
    {
        var target = new WeatherData();
        WttrFallback.TryApply(Sample, target);
        Assert.Equal(2, target.Hourly.Count);
        Assert.Equal("2026-11-30T00:00", target.Hourly[0].Time);
        Assert.Equal("2026-11-30T12:00", target.Hourly[1].Time);
        Assert.True(target.Hourly[1].IsDay);
    }

    [Fact]
    public void ReplyWithoutCurrent_IsRejected()
    {
        Assert.False(WttrFallback.TryApply("{\"weather\":[]}", new WeatherData()));
    }

    [Theory]
    [InlineData(113, 0)]
    [InlineData(302, 63)]
    [InlineData(338, 73)]
    [InlineData(386, 95)]
    [InlineData(9999, 3)]
    public void Codes_MapToTheAppsWeatherCodes(int wwo, int wmo)
    {
        Assert.Equal(wmo, WttrFallback.FromWwo(wwo));
    }
}