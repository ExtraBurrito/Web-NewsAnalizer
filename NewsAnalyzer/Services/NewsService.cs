using System.Net.Http.Headers;
using System.Text.Json;
using NewsAnalyzer.Models;

namespace NewsAnalyzer.Services {
    public class NewsService : INewsService {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _configuration;
        private readonly ILogger<NewsService> _logger;
        private readonly string _apiKey;
        
        public NewsService(IHttpClientFactory httpClientFactory, IConfiguration configuration, ILogger<NewsService> logger) {
            _httpClientFactory = httpClientFactory;
            _configuration = configuration;
            _logger = logger;

            // Receiving Api from .json
            _apiKey = _configuration["ApiSettings:NewsApi:ApiKey"];
            if (string.IsNullOrEmpty(_apiKey) || _apiKey == "YOUR_API_KEY_HERE") {
                _logger.LogCritical("NewsAPI key is not configured in appsettings.json!");
                throw new InvalidOperationException("NewsAPI key is not configured.");
            }
        }
        public async Task<List<NewsApiArticle>> GetRecentNewsAsync(string topic = "technology", int count = 30, string language = "ru") {
            _logger.LogInformation("Request for fresh news on the topic: {Topic}, quantity: {Count}", topic, count);

            string baseUrl = _configuration["ApiSettings:NewsApi:BaseUrl"];
            string endpoint = $"{baseUrl}everything?q={topic}&language={language}&pageSize={count}&sortBy=publishedAt";
            
            var httpClient = _httpClientFactory.CreateClient("NewsApiClient");
            var request = new HttpRequestMessage(HttpMethod.Get, endpoint);

            request.Headers.UserAgent.ParseAdd("NewsAnalyzer/1.0");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
            request.Headers.Remove("Authorization");
            request.Headers.Add("X-Api-Key", _apiKey);
            
            try {
                // We execute the request ASYNCHRONOUSLY
                var response = await httpClient.SendAsync(request);

                // Checking if the response was successful
                if (response.IsSuccessStatusCode) {
                    _logger.LogInformation("Succesfully get {StatusCode} from NewsAPI", response.StatusCode);
                    string jsonResponse = await response.Content.ReadAsStringAsync();
                    
                    var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                    var newsData = JsonSerializer.Deserialize<NewsApiResponse>(jsonResponse, options);
                    return newsData?.Articles ?? new List<NewsApiArticle>();
                }
                else {
                    // Log an error if the API responded unsuccessfully.
                    string errorContent = await response.Content.ReadAsStringAsync();
                    _logger.LogError("Error while requesting NewsAPI. Status: {StatusCode}. Response: {ErrorContent}", response.StatusCode, errorContent);
                    return new List<NewsApiArticle>();
                }
            }
            catch (Exception ex) {
                _logger.LogCritical(ex, "Critical error while accessing NewsAPI. URL: {Endpoint}", endpoint);
                return new List<NewsApiArticle>();
            }
        }
    }
}