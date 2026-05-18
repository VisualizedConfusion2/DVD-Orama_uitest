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
        private const string ApiSearchUrl = "https://dvd-oramaservices-e5bfgqbse9g5edg7.swedencentral-01.azurewebsites.net/api/movie/search";
        private const string ApiGenreUrl = "https://dvd-oramaservices-e5bfgqbse9g5edg7.swedencentral-01.azurewebsites.net/api/genre";
        private const string ApiStreamingUrl = "https://dvd-oramaservices-e5bfgqbse9g5edg7.swedencentral-01.azurewebsites.net/api/streamingservice";

        private sealed record Genre(
            [property: JsonPropertyName("id")] int Id,
            [property: JsonPropertyName("name")] string Name
        );

        private List<Movie> FetchMoviesByTitle(string title)
        {
            var json = _http.GetStringAsync($"{ApiSearchUrl}?title={title}").Result;
            return JsonSerializer.Deserialize<List<Movie>>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new List<Movie>();
        }

        private List<Movie> FetchMoviesByGenre(string genre)
        {
            var json = _http.GetStringAsync($"{ApiSearchUrl}?genres={genre}").Result;
            return JsonSerializer.Deserialize<List<Movie>>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new List<Movie>();
        }

        private List<string> FetchGenresFromApi()
        {
            var json = _http.GetStringAsync(ApiGenreUrl).Result;
            var genres = JsonSerializer.Deserialize<List<Genre>>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            return genres?.Select(g => g.Name).ToList() ?? new List<string>();
        }

        private List<string> FetchStreamingServicesFromApi()
        {
            var json = _http.GetStringAsync(ApiStreamingUrl).Result;
            return JsonSerializer.Deserialize<List<string>>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new List<string>();
        }

        [Fact]
        public void GenreDropdown_PopulatesFromApi()
        {
            var expectedGenres = FetchGenresFromApi();
            _output.WriteLine($"Fetched {expectedGenres.Count} genres from API");

            _driver.Navigate().GoToUrl(FrontendUrl);

            var wait = new WebDriverWait(_driver, TimeSpan.FromSeconds(10));

            // Wait until the genre dropdown specifically has more than 1 option
            var genreDropdown = _driver.FindElement(By.CssSelector(".filter-select"));
            wait.Until(d => genreDropdown.FindElements(By.TagName("option")).Count > 1);

            var actualOptions = genreDropdown.FindElements(By.TagName("option"))
                .Select(o => o.Text.Trim().ToLower())
                .Where(o => o != "all genres")
                .ToList();

            foreach (var genre in expectedGenres)
            {
                Assert.Contains(genre.ToLower(), actualOptions);
                _output.WriteLine($"✓ Genre found in dropdown: {genre}");
            }
        }

        [Fact]
        public void StreamingServiceDropdown_PopulatesFromApi()
        {
            var expectedServices = FetchStreamingServicesFromApi();
            _output.WriteLine($"Fetched {expectedServices.Count} streaming services from API");

            _driver.Navigate().GoToUrl(FrontendUrl);

            var wait = new WebDriverWait(_driver, TimeSpan.FromSeconds(10));

            // Wait until the streaming service dropdown specifically has more than 1 option
            var serviceDropdown = _driver.FindElements(By.CssSelector(".filter-select"))[1];
            wait.Until(d => serviceDropdown.FindElements(By.TagName("option")).Count > 1);

            var actualOptions = serviceDropdown.FindElements(By.TagName("option"))
                .Select(o => o.Text.Trim().ToLower())
                .Where(o => o != "all services")
                .ToList();

            foreach (var service in expectedServices)
            {
                Assert.Contains(service.ToLower(), actualOptions);
                _output.WriteLine($"✓ Streaming service found in dropdown: {service}");
            }
        }
        [Fact]
        public void TitleSearch_ReturnsCorrectMovies()
        {
            var searchTerm = "a"; // broad enough to get results
            var expectedMovies = FetchMoviesByTitle(searchTerm);
            _output.WriteLine($"API returned {expectedMovies.Count} movies for title '{searchTerm}'");

            _driver.Navigate().GoToUrl(FrontendUrl);

            var wait = new WebDriverWait(_driver, TimeSpan.FromSeconds(10));
            wait.Until(d => d.FindElements(By.CssSelector("tbody tr")).Count > 0);

            // Type in search box and click search
            var searchInput = _driver.FindElement(By.CssSelector(".search-input"));
            searchInput.Clear();
            searchInput.SendKeys(searchTerm);
            _driver.FindElement(By.CssSelector(".search-btn")).Click();

            // Wait for table to update
            wait.Until(d => d.FindElements(By.CssSelector("tbody tr")).Count == expectedMovies.Count);

            var rows = _driver.FindElements(By.CssSelector("tbody tr"));
            Assert.Equal(expectedMovies.Count, rows.Count);
            _output.WriteLine($"✓ Table shows {rows.Count} rows, API returned {expectedMovies.Count}");

            foreach (var movie in expectedMovies)
            {
                var found = _driver.FindElements(By.XPath(
                    $"//td[contains(normalize-space(.), '{EscapeQuotes(movie.Title)}')]"));
                Assert.True(found.Count > 0, $"Movie '{movie.Title}' not found in table after search");
                _output.WriteLine($"✓ Found in table: {movie.Title}");
            }
        }

        [Fact]
        public void TitleSearch_NoResults_ShowsEmptyTable()
        {
            _driver.Navigate().GoToUrl(FrontendUrl);

            var wait = new WebDriverWait(_driver, TimeSpan.FromSeconds(10));
            wait.Until(d => d.FindElements(By.CssSelector("tbody tr")).Count > 0);

            var searchInput = _driver.FindElement(By.CssSelector(".search-input"));
            searchInput.Clear();
            searchInput.SendKeys("xqzjklmnop");
            _driver.FindElement(By.CssSelector(".search-btn")).Click();

            wait.Until(d => d.FindElements(By.CssSelector("tbody tr")).Count == 0);

            var rows = _driver.FindElements(By.CssSelector("tbody tr"));
            Assert.Empty(rows);
            _output.WriteLine("✓ Empty table shown for no-results search");
        }

        [Fact]
        public void ClearSearch_RestoresAllMovies()
        {
            var allMovies = FetchMoviesFromApi();

            _driver.Navigate().GoToUrl(FrontendUrl);

            var wait = new WebDriverWait(_driver, TimeSpan.FromSeconds(10));
            wait.Until(d => d.FindElements(By.CssSelector("tbody tr")).Count > 0);

            // Search for something specific
            var searchInput = _driver.FindElement(By.CssSelector(".search-input"));
            searchInput.Clear();
            searchInput.SendKeys("harry");
            _driver.FindElement(By.CssSelector(".search-btn")).Click();

            // Wait for filtered results
            wait.Until(d => d.FindElements(By.CssSelector("tbody tr")).Count < allMovies.Count);

            // Click clear
            _driver.FindElement(By.CssSelector(".clear-btn")).Click();

            // Wait for all movies to return
            wait.Until(d => d.FindElements(By.CssSelector("tbody tr")).Count == allMovies.Count);

            var rows = _driver.FindElements(By.CssSelector("tbody tr"));
            Assert.Equal(allMovies.Count, rows.Count);
            _output.WriteLine($"✓ Clear restored all {rows.Count} movies");
        }

        [Fact]
        public void GenreFilter_ReturnsCorrectMovies()
        {
            var genres = FetchGenresFromApi();
            Assert.NotEmpty(genres);
            var testGenre = genres.First();
            var expectedMovies = FetchMoviesByGenre(testGenre);
            _output.WriteLine($"Testing genre '{testGenre}', API returned {expectedMovies.Count} movies");

            _driver.Navigate().GoToUrl(FrontendUrl);

            var wait = new WebDriverWait(_driver, TimeSpan.FromSeconds(10));

            // Wait specifically for the genre dropdown to have more than 1 option
            wait.Until(d => d.FindElements(By.CssSelector(".filter-select"))[0]
                .FindElements(By.TagName("option")).Count > 1);

            // Debug
            var dropdown = _driver.FindElements(By.CssSelector(".filter-select"))[0];
            var options = dropdown.FindElements(By.TagName("option"))
                .Select(o => o.Text.Trim())
                .ToList();
            _output.WriteLine($"Available options: {string.Join(", ", options)}");

            SelectDropdownByText(_driver, 0, testGenre);
            _driver.FindElement(By.CssSelector(".search-btn")).Click();

            wait.Until(d => d.FindElements(By.CssSelector("tbody tr")).Count == expectedMovies.Count);

            var rows = _driver.FindElements(By.CssSelector("tbody tr"));
            Assert.Equal(expectedMovies.Count, rows.Count);
            _output.WriteLine($"✓ Table shows {rows.Count} rows for genre '{testGenre}'");
        }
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

        private void SelectDropdownByText(IWebDriver driver, int dropdownIndex, string text)
        {
            var selects = driver.FindElements(By.CssSelector(".filter-select"));
            var select = selects[dropdownIndex];
            var dropdown = _driver.FindElements(By.CssSelector(".filter-select"))[0];
            var options = dropdown.FindElements(By.TagName("option"))
                .Select(o => o.Text.Trim())
                .ToList();
            _output.WriteLine($"Available options: {string.Join(", ", options)}");
            // Find and click the specific option element directly
            var option = select.FindElements(By.TagName("option"))
                .FirstOrDefault(o => o.Text.Trim().ToLower() == text.ToLower());


            if (option == null)
                throw new Exception($"Option '{text}' not found in dropdown {dropdownIndex}");

            option.Click();
        }

        public void Dispose()
        {
            _http.Dispose();
            try { _driver?.Quit(); }
            catch { }
            finally { _driver?.Dispose(); }
        }
    }
}