using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

public class WeatherResponse
{
    public DailyData? daily { get; set; }
}

public class DailyData
{
    public string[]? time { get; set; }
    public double[]? temperature_2m_max { get; set; }
    public double[]? temperature_2m_min { get; set; }
    public int[]? precipitation_probability_max { get; set; }
    public double[]? wind_speed_10m_max { get; set; }
}

public class DailyForecast
{
    public const double TempBuffer = 10;
    public const int RainBuffer = 20;
    public const double WindBuffer = 10;

    public string Date { get; set; }
    public double MaxTemp { get; set; }
    public double MinTemp { get; set; }
    public int RainChance { get; set; }
    public double WindSpeed { get; set; }
    public string Result { get; set; }
    public string Reason { get; set; }

    public DailyForecast(string date, double maxTemp, double minTemp, int rainChance, double windSpeed)
    {
        Date = date;
        MaxTemp = maxTemp;
        MinTemp = minTemp;
        RainChance = rainChance;
        WindSpeed = windSpeed;
        Result = "Not Evaluated";
        Reason = "";
    }

    public string DisplayDate()
    {
        return DateTime.Parse(Date).ToString("MMM d");
    }

    public void Evaluate(double prefMinTemp, double prefMaxTemp, int maxRain, double maxWind)
    {
        bool tempOk = MaxTemp >= prefMinTemp && MaxTemp <= prefMaxTemp;
        bool rainOk = RainChance <= maxRain;
        bool windOk = WindSpeed <= maxWind;

        bool tempFarOff = MaxTemp < prefMinTemp - TempBuffer || MaxTemp > prefMaxTemp + TempBuffer;
        bool rainFarOff = RainChance > maxRain + RainBuffer;
        bool windFarOff = WindSpeed > maxWind + WindBuffer;

        if (tempOk && rainOk && windOk)
        {
            Result = "Recommended";
            Reason = "all conditions are within your preferences.";
            return;
        }

        if (tempFarOff || rainFarOff || windFarOff)
        {
            Result = "Not Recommended";
        }
        else
        {
            Result = "Acceptable";
        }

        Reason = "";

        if (!tempOk)
        {
            string amount = tempFarOff ? "significantly" : "slightly";
            if (MaxTemp < prefMinTemp)
            {
                Reason = AddReason(Reason, $"temperature is {amount} below your preference");
            }
            else
            {
                Reason = AddReason(Reason, $"temperature {amount} exceeds your preference");
            }
        }

        if (!rainOk)
        {
            string amount = rainFarOff ? "significantly" : "slightly";
            Reason = AddReason(Reason, $"precipitation probability {amount} exceeds your preference");
        }

        if (!windOk)
        {
            string amount = windFarOff ? "significantly" : "slightly";
            Reason = AddReason(Reason, $"wind speed {amount} exceeds your preference");
        }

        Reason = Reason + ".";
    }

    private string AddReason(string current, string addition)
    {
        if (current == "")
        {
            return addition;
        }
        return current + "; " + addition;
    }
}

public class Program
{
    private static readonly HttpClient client = new HttpClient();

    private static readonly string[] locationNames = { "Norman, Oklahoma", "Dallas, Texas", "Denver, Colorado" };
    private static readonly double[] latitudes = { 35.22, 32.78, 39.74 };
    private static readonly double[] longitudes = { -97.44, -96.80, -104.99 };

    private const string ReportFileName = "WeatherReport.txt";

    public static async Task Main()
    {
        Console.WriteLine("SMART OUTDOOR ACTIVITY PLANNER");

        bool keepGoing = true;

        while (keepGoing)
        {
            int choice = 0;
            while (choice < 1 || choice > locationNames.Length)
            {
                Console.WriteLine();
                Console.WriteLine("Select a location:");
                for (int i = 0; i < locationNames.Length; i++)
                {
                    Console.WriteLine($"{i + 1}. {locationNames[i]}");
                }
                Console.Write("Enter your choice: ");
                string choiceInput = (Console.ReadLine() ?? "").Trim();

                if (choiceInput == "1" || choiceInput == "2" || choiceInput == "3")
                {
                    choice = Convert.ToInt32(choiceInput);
                }
                else
                {
                    Console.WriteLine("Invalid choice. Please enter only the number 1, 2, or 3.");
                }
            }
            int index = choice - 1;
            string location = locationNames[index];

            Console.WriteLine();
            Console.Write("Enter your outdoor activity: ");
            string activity = (Console.ReadLine() ?? "").Trim();
            while (activity == "")
            {
                Console.Write("Activity cannot be blank. Enter your outdoor activity: ");
                activity = (Console.ReadLine() ?? "").Trim();
            }

            double prefMinTemp = 0;
            double prefMaxTemp = 0;
            bool validTemps = false;
            while (!validTemps)
            {
                Console.WriteLine();
                Console.Write("Preferred minimum temperature (F): ");
                prefMinTemp = Convert.ToDouble(Console.ReadLine());
                Console.Write("Preferred maximum temperature (F): ");
                prefMaxTemp = Convert.ToDouble(Console.ReadLine());

                if (prefMinTemp >= prefMaxTemp || prefMinTemp < -40 || prefMaxTemp > 120)
                {
                    Console.WriteLine("Invalid range. The minimum must be lower than the maximum, and both must be between -40 and 120 F. Please try again.");
                }
                else
                {
                    validTemps = true;
                }
            }

            int maxRain = -1;
            while (maxRain < 0 || maxRain > 100)
            {
                Console.Write("Maximum precipitation probability (%): ");
                maxRain = Convert.ToInt32(Console.ReadLine());
                if (maxRain < 0 || maxRain > 100)
                {
                    Console.WriteLine("Invalid percentage. Please enter a whole number from 0 to 100.");
                }
            }

            double maxWind = -1;
            while (maxWind < 0 || maxWind > 100)
            {
                Console.Write("Maximum wind speed (mph): ");
                maxWind = Convert.ToDouble(Console.ReadLine());
                if (maxWind < 0 || maxWind > 100)
                {
                    Console.WriteLine("Invalid wind speed. Please enter a number from 0 to 100.");
                }
            }

            Console.WriteLine();
            Console.WriteLine("Retrieving weather forecast...");
            WeatherResponse? report = await GetForecast(latitudes[index], longitudes[index]);

            DailyData? daily = report?.daily;
            if (daily == null || daily.time == null || daily.temperature_2m_max == null ||
                daily.temperature_2m_min == null || daily.precipitation_probability_max == null ||
                daily.wind_speed_10m_max == null)
            {
                Console.WriteLine("Weather data was missing or incomplete, so this request could not be evaluated.");
            }
            else if (daily.temperature_2m_max.Length != daily.time.Length ||
                     daily.temperature_2m_min.Length != daily.time.Length ||
                     daily.precipitation_probability_max.Length != daily.time.Length ||
                     daily.wind_speed_10m_max.Length != daily.time.Length)
            {
                Console.WriteLine("Weather data arrays had different lengths, so this request could not be evaluated.");
            }
            else
            {
                Console.WriteLine("Evaluating your preferences...");

                string[] dates = daily.time;
                double[] highs = daily.temperature_2m_max;
                double[] lows = daily.temperature_2m_min;
                int[] rainChances = daily.precipitation_probability_max;
                double[] windSpeeds = daily.wind_speed_10m_max;

                DailyForecast[] forecasts = new DailyForecast[dates.Length];
                int recommendedCount = 0;
                int acceptableCount = 0;
                int notRecommendedCount = 0;

                for (int i = 0; i < dates.Length; i++)
                {
                    forecasts[i] = new DailyForecast(dates[i], highs[i], lows[i], rainChances[i], windSpeeds[i]);
                    forecasts[i].Evaluate(prefMinTemp, prefMaxTemp, maxRain, maxWind);

                    if (forecasts[i].Result == "Recommended")
                    {
                        recommendedCount++;
                    }
                    else if (forecasts[i].Result == "Acceptable")
                    {
                        acceptableCount++;
                    }
                    else
                    {
                        notRecommendedCount++;
                    }
                }

                string results = BuildResults(forecasts, recommendedCount, acceptableCount, notRecommendedCount);
                Console.WriteLine();
                Console.Write(results);

                Console.WriteLine();
                Console.Write("Would you like to save this report? (Y/N): ");
                string saveAnswer = (Console.ReadLine() ?? "").Trim().ToUpper();
                if (saveAnswer == "Y" || saveAnswer == "YES")
                {
                    string fileText = BuildFileReport(location, activity, prefMinTemp, prefMaxTemp, maxRain, maxWind, results);
                    File.WriteAllText(ReportFileName, fileText);
                    Console.WriteLine($"Report saved to {ReportFileName}.");
                }
                else
                {
                    Console.WriteLine("Report not saved.");
                }
            }

            Console.WriteLine();
            Console.Write("Would you like to evaluate another activity? (Y/N): ");
            string againAnswer = (Console.ReadLine() ?? "").Trim().ToUpper();
            if (againAnswer == "Y" || againAnswer == "YES")
            {
                keepGoing = true;
            }
            else
            {
                keepGoing = false;
            }
        }

        Console.WriteLine();
        Console.WriteLine("Thank you for using the Outdoor Activity Planner.");
        Console.WriteLine("Weather data provider: Open-Meteo");
    }

    private static async Task<WeatherResponse?> GetForecast(double lat, double lon)
    {
        string url = $"https://api.open-meteo.com/v1/forecast?latitude={lat}&longitude={lon}" +
                     "&daily=temperature_2m_max,temperature_2m_min,precipitation_probability_max,wind_speed_10m_max" +
                     "&temperature_unit=fahrenheit&wind_speed_unit=mph&timezone=auto&forecast_days=7";

        try
        {
            HttpResponseMessage response = await client.GetAsync(url);

            if (!response.IsSuccessStatusCode)
            {
                Console.WriteLine($"The weather service returned an error (status code {(int)response.StatusCode}).");
                return null;
            }

            string json = await response.Content.ReadAsStringAsync();
            WeatherResponse? report = JsonSerializer.Deserialize<WeatherResponse>(json);
            return report;
        }
        catch (HttpRequestException)
        {
            Console.WriteLine("Could not connect to the weather service. Check your internet connection.");
            return null;
        }
        catch (JsonException)
        {
            Console.WriteLine("The weather data was not in the expected format.");
            return null;
        }
    }

    private static string BuildResults(DailyForecast[] forecasts, int recommendedCount, int acceptableCount, int notRecommendedCount)
    {
        StringBuilder sb = new StringBuilder();

        sb.AppendLine("Recommendation Report:");
        sb.AppendLine($"{"Date",-10}{"High / Low (F)",-18}{"Rain (%)",-12}{"Wind (mph)",-14}{"Result"}");

        foreach (DailyForecast day in forecasts)
        {
            string highLow = $"{day.MaxTemp:F0} / {day.MinTemp:F0}";
            sb.AppendLine($"{day.DisplayDate(),-10}{highLow,-18}{day.RainChance,-12}{day.WindSpeed,-14:F0}{day.Result}");
        }

        sb.AppendLine();
        sb.AppendLine("Recommendation Summary");
        sb.AppendLine();
        sb.AppendLine($"Recommended: {recommendedCount} days");
        sb.AppendLine($"Acceptable: {acceptableCount} days");
        sb.AppendLine($"Not Recommended: {notRecommendedCount} days");
        sb.AppendLine();
        sb.AppendLine("Details for Not Recommended and Acceptable:");

        int detailCount = 0;
        foreach (DailyForecast day in forecasts)
        {
            if (day.Result == "Not Recommended" || day.Result == "Acceptable")
            {
                sb.AppendLine($"{day.DisplayDate()}: {day.Result} - {day.Reason}");
                detailCount++;
            }
        }

        if (detailCount == 0)
        {
            sb.AppendLine("None. Every day is Recommended.");
        }

        return sb.ToString();
    }

    private static string BuildFileReport(string location, string activity, double prefMinTemp, double prefMaxTemp,
                                          int maxRain, double maxWind, string results)
    {
        StringBuilder sb = new StringBuilder();

        sb.AppendLine("SMART OUTDOOR ACTIVITY PLANNER");
        sb.AppendLine($"Generated: {DateTime.Now:g}");
        sb.AppendLine();
        sb.AppendLine($"Location: {location}");
        sb.AppendLine($"Activity: {activity}");
        sb.AppendLine();
        sb.AppendLine("Your Preferences:");
        sb.AppendLine($"Preferred minimum temperature (F): {prefMinTemp}");
        sb.AppendLine($"Preferred maximum temperature (F): {prefMaxTemp}");
        sb.AppendLine($"Maximum precipitation probability (%): {maxRain}");
        sb.AppendLine($"Maximum wind speed (mph): {maxWind}");
        sb.AppendLine();
        sb.Append(results);
        sb.AppendLine();
        sb.AppendLine("Weather data provider: Open-Meteo (https://open-meteo.com)");

        return sb.ToString();
    }
}