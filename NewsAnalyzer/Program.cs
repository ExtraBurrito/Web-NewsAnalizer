using Serilog;
using Serilog.Events;
using NewsAnalyzer.Services;

var builder = WebApplication.CreateBuilder(args);

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Debug() 
    .MinimumLevel.Override("Microsoft", LogEventLevel.Information)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.File("logs/project_log.txt", 
        rollingInterval: RollingInterval.Day, 
        fileSizeLimitBytes: 10 * 1024 * 1024, // File size limit (10MB)
        rollOnFileSizeLimit: true,
        outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {Message:lj}{NewLine}{Exception}")
    .CreateLogger();

// Replace the built-in logger with Serilog
builder.Host.UseSerilog();

// Including MCV services
builder.Services.AddControllersWithViews();

// Adding an in-memory caching service (EF Core replacement)
builder.Services.AddMemoryCache();

// Adding IHttpClientFactory for stable work with external APIs (news and Ollama)
builder.Services.AddHttpClient("NewsApiClient", client =>
{
    // TimeOut for NewsAPI 15 secs
    client.Timeout = TimeSpan.FromSeconds(15);
});

builder.Services.AddHttpClient("OllamaClient", client =>
{
    // TimeOut for Ollama 5 min
    client.Timeout = TimeSpan.FromMinutes(5);
});

builder.Services.AddScoped<INewsService, NewsService>();
builder.Services.AddScoped<IAnalysisService, AnalysisService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment()) {
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthorization();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");
app.Run();

