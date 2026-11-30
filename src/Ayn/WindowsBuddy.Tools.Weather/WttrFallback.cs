using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Web.Script.Serialization;

namespace WindowsBuddy.Tools.Weather;

/// <summary>
/// Second weather source (wttr.in, format j1), used only when the main source cannot be reached.
/// Fills the same fields as the main parser. Its weather codes are converted to the WMO codes the app uses.
/// </summary>
public static class WttrFallback
{
    /// <summary>Fills <paramref name="target"/> from a wttr.in j1 reply. Returns false when the reply has no current data.</summary>
    public static bool TryApply(string json, WeatherData target)
    {
        var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        if (serializer.DeserializeObject(json) is not Dictionary<string, object> root) return false;
        if (!root.TryGetValue("current_condition", out var cc)) return false;
        var now = Items(cc).OfType<Dictionary<string, object>>().FirstOrDefault();
        if (now == null) return false;

        target.Temperature = D(now, "temp_C");
        target.FeelsLike = D(now, "FeelsLikeC");
        target.Humidity = (int)Math.Round(D(now, "humidity"));
        target.WindSpeed = D(now, "windspeedKmph");
        target.UvIndex = D(now, "uvIndex");
        target.WeatherCode = FromWwo((int)D(now, "weatherCode"));
        target.Condition = WeatherService.WeatherCodeToString(target.WeatherCode);
        target.IsDay = true;

        var forecast = new List<DailyForecast>();
        var hourly = new List<HourlyForecast>();
        if (root.TryGetValue("weather", out var w))
        {
            foreach (var item in Items(w).OfType<Dictionary<string, object>>())
            {
                var date = S(item, "date");
                if (!DateTime.TryParse(date, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)) continue;
                var hv = item.TryGetValue("hourly", out var hvv) ? hvv : null;
                var noon = Items(hv).OfType<Dictionary<string, object>>().FirstOrDefault(h => S(h, "time") == "1200");
                int code = noon != null ? FromWwo((int)D(noon, "weatherCode")) : 3;
                string sunrise = null, sunset = null;
                if (item.TryGetValue("astronomy", out var av) && Items(av).OfType<Dictionary<string, object>>().FirstOrDefault() is Dictionary<string, object> a)
                {
                    sunrise = S(a, "sunrise");
                    sunset = S(a, "sunset");
                }
                forecast.Add(new DailyForecast
                {
                    Date = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    DayName = day.ToString("ddd", CultureInfo.CurrentCulture),
                    MaxTemp = D(item, "maxtempC"),
                    MinTemp = D(item, "mintempC"),
                    WeatherCode = code,
                    Condition = WeatherService.WeatherCodeToString(code),
                    Sunrise = sunrise,
                    Sunset = sunset,
                });
                if (hv != null)
                {
                    foreach (var h in Items(hv).OfType<Dictionary<string, object>>())
                    {
                        var hhmm = S(h, "time").PadLeft(4, '0');
                        var stamp = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "T" + hhmm.Substring(0, 2) + ":" + hhmm.Substring(2, 2);
                        hourly.Add(new HourlyForecast
                        {
                            Time = stamp,
                            Temp = D(h, "tempC"),
                            WeatherCode = FromWwo((int)D(h, "weatherCode")),
                            IsDay = hhmm.CompareTo("0600") >= 0 && hhmm.CompareTo("1800") < 0,
                            UvIndex = 0,
                        });
                    }
                }
            }
        }
        target.Forecast = forecast;
        target.Hourly = hourly;
        if (forecast.Count > 0)
        {
            target.Sunrise = forecast[0].Sunrise;
            target.Sunset = forecast[0].Sunset;
        }
        return true;
    }

    /// <summary>Maps a World Weather Online code (used by wttr.in) to the WMO code the app uses.</summary>
    public static int FromWwo(int code)
    {
        switch (code)
        {
            case 113: return 0;                                   // clear
            case 116: return 2;                                   // partly cloudy
            case 119: case 122: return 3;                         // cloudy / overcast
            case 143: case 248: case 260: return 45;              // mist / fog
            case 176: case 263: case 266: case 293: case 296: return 61;   // light rain
            case 299: case 302: return 63;                        // rain
            case 305: case 308: case 359: return 65;              // heavy rain
            case 179: case 227: case 230: case 320: case 323: case 326: return 71; // snow
            case 329: case 332: case 335: case 338: case 368: case 371: return 73; // heavy snow
            case 311: case 314: case 317: case 350: case 353: case 356: case 377: return 80; // showers
            case 200: case 386: case 389: case 392: case 395: return 95;   // thunder
            default: return 3;
        }
    }

    /// <summary>The items of a JSON array, whatever list type the serializer used.</summary>
    private static IEnumerable<object> Items(object v)
    {
        if (v is string || v is null) return Array.Empty<object>();
        return v is System.Collections.IEnumerable en ? en.Cast<object>() : Array.Empty<object>();
    }

    private static double D(IDictionary<string, object> d, string key)
    {
        if (!d.TryGetValue(key, out var v) || v == null) return 0;
        return double.TryParse(v.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ? x : 0;
    }

    private static string S(IDictionary<string, object> d, string key)
    {
        if (!d.TryGetValue(key, out var v) || v == null) return "";
        if (Items(v).OfType<Dictionary<string, object>>().FirstOrDefault() is Dictionary<string, object> inner && inner.TryGetValue("value", out var iv)) return iv?.ToString() ?? "";
        return v.ToString();
    }
}
