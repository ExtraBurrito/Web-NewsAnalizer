using System.Text.Json.Serialization;

namespace NewsAnalyzer.Models {
    public class OllamaRequest {
        [JsonPropertyName("model")]
        public string Model { get; set; } = "phi3:mini"; 

        [JsonPropertyName("prompt")]
        public string Prompt { get; set; }

        [JsonPropertyName("stream")]
        public bool Stream { get; set; } = false;

        [JsonPropertyName("options")]
        public OllamaOptions Options { get; set; }
    }
    public class OllamaResponse {
        [JsonPropertyName("response")]
        public string Response { get; set; }

        [JsonPropertyName("done")]
        public bool Done { get; set; }
    }
    public class OllamaOptions {
        [JsonPropertyName("stop")]
        public List<string> Stop { get; set; }
    }
}