using Biblioteca.Api;
using Biblioteca.Data;
using Biblioteca.Models;
using Biblioteca.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.ML;
using OllamaSharp;
using Scalar.AspNetCore;


var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("LibraryContext")
    ?? throw new InvalidOperationException("Connection string 'LibraryContext' not found.");
// Ollama ascultă local, pe portul 11434; numele modelului este cel din ollama list
IChatClient chat = new OllamaApiClient(new Uri("http://localhost:11434"), "llama3.2");
builder.Services.AddChatClient(chat);
// 1. TOATE serviciile se înregistrează ÎNAINTE de builder.Build()
builder.Services.AddDbContext<LibraryContext>(options => options.UseSqlServer(connectionString));
builder.Services.AddControllersWithViews();
builder.Services.AddValidation();   // validare automată pentru Minimal API
builder.Services.AddOpenApi();
builder.Services
    .AddPredictionEnginePool<BookRating, BookRatingPrediction>()
    .FromFile(modelName: "BookRecommender",
              filePath: "MLModels/BookRecommender.zip",
              watchForChanges: true);
builder.Services.AddPredictionEnginePool<BookText, GenrePrediction>()
    .FromFile(modelName: "GenreClassifier",
              filePath: "MLModels/GenreClassifier.zip", watchForChanges: true);

builder.Services.AddGrpc();
builder.Services.AddScoped<RecommendationService>();

builder.Services.AddScoped<RecommenderTrainer>();

var app = builder.Build();
app.MapGrpcService<RecommenderGrpcService>();

// 2. Configurarea pipeline-ului și a rutelor se face DUPĂ builder.Build()
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();               // /openapi/v1.json 
    app.MapScalarApiReference();    // /scalar
}

app.MapLibraryApi();

app.MapPost("/api/v2/books/{id:int}/pitch", async (int id, LibraryContext db, IChatClient ai) =>
{
    var b = await db.Book.Include(x => x.Author).Include(x => x.Genre)
                         .FirstOrDefaultAsync(x => x.ID == id);
    if (b is null) return Results.NotFound();

    List<ChatMessage> messages =
    [
        new(ChatRole.System, "Ești bibliotecar. Răspunde în română, în cel mult 2 propoziții."),
        new(ChatRole.User, $"Recomandă „{b.Title}” de {b.Author?.FullName} " +
                           $"({b.Genre?.Name}). Descriere: {b.Description}")
    ];
    ChatResponse r = await ai.GetResponseAsync(messages);
    return Results.Ok(new { b.Title, Pitch = r.Text });
});
app.MapGet("/api/v2/readers/{id:int}/recommendations",
    async (int id, int? top, LibraryContext db,
           PredictionEnginePool<BookRating, BookRatingPrediction> pool) =>
    {
        var n = Math.Clamp(top ?? 5, 1, 20);

        var rated = await db.Rating.Where(r => r.ReaderId == id)
                                   .Select(r => r.BookID).ToListAsync();
        var candidates = await db.Book.AsNoTracking()
            .Where(b => !rated.Contains(b.ID))
            .Select(b => new { b.ID, b.Title }).ToListAsync();

        var recs = candidates
            .Select(b => new RecommendationDto(b.ID, b.Title,
                pool.Predict("BookRecommender",
                    new BookRating { UserId = id, BookId = b.ID }).Score, false))
            .Where(r => !float.IsNaN(r.Score))
            .OrderByDescending(r => r.Score)
            .Take(n).ToList();
        if (recs.Count == 0)        // cold start: regula echipei (vezi tabelul de mai jos)
        {
            recs = await db.Rating
    .GroupBy(r => new { r.BookID, r.Book.Title })
    .Where(g => g.Count() >= 5)
    .OrderByDescending(g => g.Average(x => x.Stars))
    .Take(n)
    .Select(g => new RecommendationDto(g.Key.BookID, g.Key.Title, (float)g.Average(x => x.Stars), true))
    .ToListAsync();
        }

        return TypedResults.Ok(recs);
    })
.WithTags("Recomandări");

app.MapGet("/api/v2/ask", async (string q, IChatClient ai) =>
    (await ai.GetResponseAsync(q)).Text);

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<LibraryContext>();
    db.Database.Migrate();
    LibrarySeed.Seed(db);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllers(); // Necesar pentru BooksApiController (Misiunea 2a)

app.MapControllerRoute(
    name: "start",
    pattern: "start",
    defaults: new { controller = "Home", action = "Index" });

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();