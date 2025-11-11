using NewsAnalyzer.Models;

namespace NewsAnalyzer.Services
{
    public interface INewsService
    {
        
        Task<List<NewsApiArticle>> GetRecentNewsAsync(string topic = "technology", int count = 30, string language = "ru");
    }
}