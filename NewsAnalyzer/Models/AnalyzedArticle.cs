namespace NewsAnalyzer.Models
{
   
    public class AnalyzedArticle
    {
        public Guid Id { get; set; } 
        public string Title { get; set; }
        public string OriginalDescription { get; set; }
        public string SourceName { get; set; }
        public string Url { get; set; }
        public DateTime PublishedAt { get; set; }

       
        public string Summary { get; set; } 
        public string Category { get; set; }
    }
}