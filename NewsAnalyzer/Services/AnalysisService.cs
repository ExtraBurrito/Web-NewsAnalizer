using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using NewsAnalyzer.Models; // Убедись, что namespace твой

namespace NewsAnalyzer.Services {
    public class AnalysisService : IAnalysisService {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _configuration;
        private readonly ILogger<AnalysisService> _logger;
        private readonly string _ollamaBaseUrl;

        public AnalysisService(IHttpClientFactory httpClientFactory, IConfiguration configuration, ILogger<AnalysisService> logger) {
            _httpClientFactory = httpClientFactory;
            _configuration = configuration;
            _logger = logger;

            _ollamaBaseUrl = _configuration["ApiSettings:Ollama:BaseUrl"];
            if (string.IsNullOrEmpty(_ollamaBaseUrl)) {
                _logger.LogCritical("The Ollama API URL is not configured in appsettings.json!");
                throw new InvalidOperationException("The Ollama API URL is not configured.");
            }
        }
        public async Task<AnalyzedArticle> AnalyzeArticleAsync(NewsApiArticle article, string language) {
            var analyzedArticle = new AnalyzedArticle {
                Id = Guid.NewGuid(),
                Title = article.Title,
                OriginalDescription = article.Description,
                SourceName = article.Source.Name,
                Url = article.Url,
                PublishedAt = article.PublishedAt
            };
            string promptText;
            if (language == "ru") {
                promptText = $@"
Ты — новостной аналитик. Проанализируй текст и верни категорию и краткий обзор НА РУССКОМ ЯЗЫКЕ.
Верни ответ в строгом формате С ПЕРЕНОСОМ СТРОКИ, используя АНГЛИЙСКИЕ теги:
[CATEGORY]: <название категории>
[SUMMARY]: <обзор на 2-3 предложения>

Не пиши ничего, кроме этих двух строк.

Текст новости:
Заголовок: {article.Title}
Описание: {article.Description}
";
            }
            else if (language == "en") {
                promptText = $@"
You are a news analyst. Analyze the text and return a category and summary IN ENGLISH.
Return the response in the strict format WITH A NEWLINE, using ENGLISH tags:
[CATEGORY]: <category name>
[SUMMARY]: <a 2-3 sentence summary>

Do not write anything other than these two lines.

News Text:
Title: {article.Title}
Description: {article.Description}
";
            }
            else {
                _logger.LogError("Error detecting Prompt locale");
                analyzedArticle.Category = "Error";
                analyzedArticle.Summary = $"Unsupported language '{language}'.";
                return analyzedArticle;
            }
            var ollamaRequest = new OllamaRequest {
                Model = "phi3:mini",
                Prompt = promptText,
                Stream = false,
                Options = new OllamaOptions { Stop = new List<string> { "---", "Текст новости:", "News Text:" }
                }
            };
            string jsonPayload = JsonSerializer.Serialize(ollamaRequest);
            var httpContent = new StringContent(jsonPayload, Encoding.UTF8, "application/json");
            var httpClient = _httpClientFactory.CreateClient("OllamaClient");
            string endpoint = $"{_ollamaBaseUrl}/api/generate";
            try {
                _logger.LogInformation("Submitting a request to Ollama (phi3:mini) to analyze the article: {Title} (Language: {Language})", article.Title, language);
                var response = await httpClient.PostAsync(endpoint, httpContent);

                if (response.IsSuccessStatusCode) {
                    string jsonResponse = await response.Content.ReadAsStringAsync();
                    var ollamaResponse = JsonSerializer.Deserialize<OllamaResponse>(jsonResponse);

                    if (ollamaResponse != null && ollamaResponse.Done) {
                        _logger.LogDebug("Received a 'raw' response from Ollama: {Response}", ollamaResponse.Response);
                        ParseOllamaResponse(ollamaResponse.Response, analyzedArticle);
                    }
                }
                else {
                    string errorContent = await response.Content.ReadAsStringAsync();
                    _logger.LogError("Error from Ollama APi. Status: {StatusCode}. Response: {ErrorContent}", response.StatusCode, errorContent);
                    analyzedArticle.Category = "Analysis error";
                    analyzedArticle.Summary = "Unable to parse the article.";
                }
            }
            catch (Exception ex) {
                _logger.LogCritical(ex, "A critical error occurred while accessing the Ollama API. Please ensure Ollama is running.");
                analyzedArticle.Category = "Enternet error";
                analyzedArticle.Summary = "Unable to connect to Ollama service.";
            }
            return analyzedArticle;
        }
        private void ParseOllamaResponse(string rawResponse, AnalyzedArticle articleToUpdate) {
            try {
                var match = Regex.Match(rawResponse,
                    @"\[CATEGORY\]:\s*(.*?)\[SUMMARY\]:\s*(.*)",
                    RegexOptions.IgnoreCase | RegexOptions.Singleline);
                
                if (match.Success && match.Groups.Count > 2) {
                    articleToUpdate.Category = match.Groups[1].Value.Trim();
                    articleToUpdate.Summary = match.Groups[2].Value.Trim();
                }
                else {
                    _logger.LogWarning("Ollama returned a response in an unexpected format (Regex not found). 'Raw' response: {RawResponse}", rawResponse);
                    articleToUpdate.Category = "N/A";
                    articleToUpdate.Summary = rawResponse.Trim();
                }
            }
            catch (Exception ex) {
                _logger.LogError(ex, "Regex parsing error in Ollama's response. 'Raw' response: {RawResponse}", rawResponse);
                articleToUpdate.Category = "Parsing error";
                articleToUpdate.Summary = rawResponse;
            }
        }
    }
}