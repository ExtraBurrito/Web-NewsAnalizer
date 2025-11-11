using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using NewsAnalyzer.Models; 
using NewsAnalyzer.Services; 
using Microsoft.Extensions.Caching.Memory;
using System.IO;

namespace NewsAnalyzer.Controllers
{
    public class HomeController : Controller {
        private readonly ILogger<HomeController> _logger;
        private readonly INewsService _newsService;
        private readonly IAnalysisService _analysisService;
        private readonly IMemoryCache _cache;

        // Cache key
        private const string CacheKey = "AnalyzedNewsCacheKey";
        // Language cookie key
        private const string LanguageCookieName = "UserLanguage";

        public HomeController(ILogger<HomeController> logger,
                              INewsService newsService,
                              IAnalysisService analysisService,
                              IMemoryCache memoryCache) {
            _logger = logger;
            _newsService = newsService;
            _analysisService = analysisService;
            _cache = memoryCache;
        }
        
        public IActionResult Index() {
            _logger.LogInformation("Homepage request");
            var analyzedArticles = new List<AnalyzedArticle>();
            
            if (_cache.TryGetValue(CacheKey, out List<AnalyzedArticle> cachedArticles)) {
                _logger.LogInformation("Cache hit. Using data from the cache.");
                analyzedArticles = cachedArticles;
            }
            else {
                _logger.LogInformation("Cache miss. Waiting for the user to request analysis.");
            }

            // Read the language from the Cookie and pass it to the View
            string lang = Request.Cookies[LanguageCookieName] ?? "en";
            ViewBag.Language = lang;
            
            if (analyzedArticles.Any()) {
                var categoryStats = analyzedArticles
                    .GroupBy(a => a.Category)
                    .ToDictionary(g => g.Key, g => g.Count());
                ViewBag.CategoryStats = categoryStats;
            }

            // Sending a list (empty or from cache) to the View
            return View(analyzedArticles);
        }

        // --- (POST)  ---
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Analyze(int articleCount = 5) {
            // --- Read from Cookie ---
            string language = Request.Cookies[LanguageCookieName] ?? "ru";
            _logger.LogInformation("POST request for analysis received {Count} articles in {Language} (from cookie).", articleCount, language);

            // Clear cache
            _cache.Remove(CacheKey);
            var rawArticles = await _newsService.GetRecentNewsAsync("technology", articleCount, language);

            if (rawArticles == null || !rawArticles.Any()) {
                _logger.LogWarning("The news service did not return any articles.");
                TempData["ErrorMessage"] = "Failed to retrieve news from NewsAPI. Please check your logs or API key.";
                return RedirectToAction("Index");
            }
            
            var analysisTasks = new List<Task<AnalyzedArticle>>();
            foreach (var article in rawArticles) {
                analysisTasks.Add(_analysisService.AnalyzeArticleAsync(article, language));
            }
            
            _logger.LogInformation("Launch {Count} analysis tasks in Ollama...", analysisTasks.Count);
            var results = await Task.WhenAll(analysisTasks);
            var analyzedArticles = results.ToList();
            _logger.LogInformation("Analysis completed.");

            // Save to cache
            var cacheEntryOptions = new MemoryCacheEntryOptions()
                .SetAbsoluteExpiration(TimeSpan.FromMinutes(30));

            _cache.Set(CacheKey, analyzedArticles, cacheEntryOptions);

            _logger.LogInformation("The results are saved in cache for 30 minutes.");

            // Return to Homepage
            return RedirectToAction("Index");
        }
        // --- (GET) Setting language ---
        [HttpGet]
        public IActionResult SetLanguage(string lang, string returnUrl) {
            if (lang == "ru" || lang == "en") {
                _logger.LogInformation("Language: {Language}", lang);

                // 1. We're setting a cookie. It will live for 1 year.
                Response.Cookies.Append(
                    LanguageCookieName, // Cookie name
                    lang,
                    new CookieOptions { Expires = DateTimeOffset.UtcNow.AddYears(1), IsEssential = true }
                );

                // Clear cache
                _cache.Remove(CacheKey);
            }
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) {
                return LocalRedirect(returnUrl);
            }
            else {
                return RedirectToAction("Index");
            }
        }


        // --- Log page ---
        public IActionResult Logs() {
            string logDirectoryPath = "logs";
            string logContent = "Log folder not found or empty.";

            try {
                if (Directory.Exists(logDirectoryPath)) {
                    var directory = new DirectoryInfo(logDirectoryPath);
                    var latestLogFile = directory.GetFiles("project_log*.txt")
                                                 .OrderByDescending(f => f.LastWriteTime)
                                                 .FirstOrDefault();

                    if (latestLogFile != null) {
                        var lines = System.IO.File.ReadAllLines(latestLogFile.FullName).Reverse().Take(100).Reverse();
                        logContent = $"--- Show last 100 rows from: {latestLogFile.Name} ---\n\n";
                        logContent += string.Join("\n", lines);
                    }
                    else {
                        logContent = " not found 'logs' in folder 'project_log*.txt'.";
                    }
                }
            }
            catch (Exception ex) {
                _logger.LogError(ex, "Error reading log file");
                logContent = $"Error reading log file: {ex.Message}";
            }
            
            return View("Logs", logContent);
        }


        // --- Error page ---
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error() {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}