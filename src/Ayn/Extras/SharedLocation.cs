using WindowsBuddy.Tools.Weather;

namespace WindowsBuddy.Extras;

/// <summary>
/// One place for "where am I": Weather's location when Weather has one, otherwise the Salat settings.
/// Setting a location from Salat also sets it for Weather, so both show the same city.
/// </summary>
public static class SharedLocation
{
    public static bool HasWeatherLocation
    {
        get
        {
            var w = WeatherService.Instance.Current;
            return WeatherService.Instance.IsConfigured && w != null && (w.Latitude != 0 || w.Longitude != 0);
        }
    }

    public static double Latitude => HasWeatherLocation ? WeatherService.Instance.Current.Latitude : AynExtrasService.Instance.Config.Latitude;

    public static double Longitude => HasWeatherLocation ? WeatherService.Instance.Current.Longitude : AynExtrasService.Instance.Config.Longitude;

    public static string City => HasWeatherLocation && !string.IsNullOrWhiteSpace(WeatherService.Instance.Current.City)
        ? WeatherService.Instance.Current.City
        : AynExtrasService.Instance.Config.City;

    /// <summary>Called after Salat picks a location: Weather follows it too.</summary>
    public static void Push(string city, double latitude, double longitude)
    {
        WeatherService.Instance.SetLocation(city, latitude, longitude);
    }
}
