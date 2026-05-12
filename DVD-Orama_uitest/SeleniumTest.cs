using OpenQA.Selenium;
using OpenQA.Selenium.Firefox;
using OpenQA.Selenium.Support.UI;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using Xunit;
using Xunit.Abstractions;

namespace DVD_Orama_uitest
{
    public class SeleniumTestGet : IDisposable
    {
        private readonly IWebDriver _driver;
        private readonly ITestOutputHelper _output;
        private readonly HttpClient _http = new HttpClient();

        private const string ApiUrl = "https://dvd-oramaservices-e5bfgqbse9g5edg7.swedencentral-01.azurewebsites.net/api/movie";
        private const string FrontendUrl = "file:///C:/Users/bjark/source/repos/DVD-Orama_Frontend/index.html";

        public SeleniumTestGet(ITestOutputHelper output)
        {
            _output = output;

            var service = FirefoxDriverService.CreateDefaultService(@"C:\webDrivers", "geckodriver.exe");
            service.HideCommandPromptWindow = true;

            var options = new FirefoxOptions();
            options.AcceptInsecureCertificates = true;
            options.BinaryLocation = @"C:\Program Files\Mozilla Firefox\firefox.exe"; // add this line

            _driver = new FirefoxDriver(service, options, TimeSpan.FromSeconds(60));
            _driver.Manage().Timeouts().ImplicitWait = TimeSpan.FromSeconds(5);
        }

        // Matches your API's exact JSON field names
        private sealed record Movie(
            [property: JsonPropertyName("movieId")] int MovieId,
            [property: JsonPropertyName("title")] string Title,
            [property: JsonPropertyName("duration")] int Duration,
            [property: JsonPropertyName("publicationYear")] int PublicationYear
        );

        private List<Movie> FetchMoviesFromApi()
        {
            var json = _http.GetStringAsync(ApiUrl).Result;
            _output.WriteLine($"API response: {json}");

            var movies = JsonSerializer.Deserialize<List<Movie>>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            return movies ?? throw new InvalidOperationException("API returned null or empty movie list");
        }

        [Fact]
        public void MoviesAreDisplayedOnPage()
        {
            // 1. Fetch ground truth from the real backend
            var expectedMovies = FetchMoviesFromApi();
            _output.WriteLine($"Fetched {expectedMovies.Count} movies from API");

            // 2. Open the frontend
            _output.WriteLine($"Navigating to: {FrontendUrl}");
            _driver.Navigate().GoToUrl(FrontendUrl);

            // 3. Assert every API movie appears in the UI
            foreach (var movie in expectedMovies)
            {
                var xpath =
                    $"//*[contains(normalize-space(.), '{EscapeQuotes(movie.Title)}') " +
                    $"and contains(normalize-space(.), '{movie.Duration}') " +
                    $"and contains(normalize-space(.), '{movie.PublicationYear}')]";

                var found = _driver.FindElements(By.XPath(xpath));
                var message = $"Movie not found in UI: Title='{movie.Title}', " +
                              $"Duration='{movie.Duration}', Year='{movie.PublicationYear}'";

                Assert.True(found.Count > 0, message);
                _output.WriteLine($"✓ Found: {movie.Title} ({movie.PublicationYear})");
            }
        }
        [Fact]
        public void MovieModalShowsCorrectTitle()
        {
            var expectedMovies = FetchMoviesFromApi();
            _output.WriteLine($"Fetched {expectedMovies.Count} movies from API");

            _driver.Navigate().GoToUrl(FrontendUrl);

            // Wait for Vue to render the table (ajax load)
            var wait = new WebDriverWait(_driver, TimeSpan.FromSeconds(10));
            wait.Until(d => d.FindElements(By.CssSelector("button[data-toggle='modal']")).Count > 0);

            var buttons = _driver.FindElements(By.CssSelector("button[data-toggle='modal']"));

            // Test the 2nd and last button — avoids the "always grabs first" bug
            var indicesToTest = new[] { 1, buttons.Count - 1 };

            foreach (var i in indicesToTest)
            {
                var button = buttons[i];
                var expectedTitle = button.GetAttribute("data-title"); // ground truth from the DOM
                _output.WriteLine($"Clicking button {i}: expecting title '{expectedTitle}'");

                button.Click();

                // Wait for modal to become visible
                wait.Until(d => d.FindElement(By.Id("movieModal")).Displayed);

                var actualTitle = _driver.FindElement(By.Id("modal-title")).Text;
                _output.WriteLine($"Modal shows title: '{actualTitle}'");

                Assert.Equal(expectedTitle, actualTitle);

                // Close modal before next iteration
                _driver.FindElement(By.CssSelector("#movieModal .close")).Click();

                // Wait for modal to fully close before clicking next button
                wait.Until(d => !d.FindElement(By.Id("movieModal")).Displayed);
            }
        }

        private static string EscapeQuotes(string input) =>
            input?.Replace("'", "\"") ?? string.Empty;

        public void Dispose()
        {
            _http.Dispose();
            try { _driver?.Quit(); }
            catch { }
            finally { _driver?.Dispose(); }
        }
    }
}