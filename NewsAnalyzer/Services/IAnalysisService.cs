using NewsAnalyzer.Models;

namespace NewsAnalyzer.Services
{
    public interface IAnalysisService
    {
        Task<AnalyzedArticle> AnalyzeArticleAsync(NewsApiArticle article, string language);
    }
}