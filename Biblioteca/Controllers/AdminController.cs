using Biblioteca.Data;
using Biblioteca.Models;
using Biblioteca.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Biblioteca.Controllers;

public class AdminController(LibraryContext db, RecommenderTrainer trainer) : Controller
{
    //numara totalul de evaluari din baza de date si le afiseaza in pagina de administrare
    public async Task<IActionResult> Index()
    {
        ViewBag.Ratings = await db.Rating.CountAsync();
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    //importa evaluările dintr-un fișier CSV și le salvează în baza de date
    public async Task<IActionResult> ImportRatings(IFormFile? file)
    {
        if (file is null || file.Length == 0)
        {
            TempData["Msg"] = "Alegeți un fișier CSV.";
            return RedirectToAction(nameof(Index));
        }

        var ratings = new List<Rating>();
        using var reader = new StreamReader(file.OpenReadStream());
        await reader.ReadLineAsync();
        string? line;
        while ((line = await reader.ReadLineAsync()) != null)
        {
            var p = line.Split(',');
            if (p.Length < 3 || !int.TryParse(p[0], out var u) ||
                !int.TryParse(p[1], out var b) || !int.TryParse(p[2], out var s)) continue;
            ratings.Add(new Rating { ReaderId = u, BookID = b, Stars = s, CreatedAt = DateTime.UtcNow });
        }

        db.Rating.AddRange(ratings);
        await db.SaveChangesAsync();
        TempData["Msg"] = $"Au fost importate {ratings.Count} evaluări.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Retrain(double fraction = 1.0)
    {
        string label = fraction switch
        {
            <= 0.25 => $"C2 ({fraction:P0})",
            <= 0.65 => $"C3 ({fraction:P0})",
            _ => "C1 (100% - Referință)"
        };

        var res = await trainer.TrainAsync(fraction, label);
        TempData["Msg"] = $"[{res.ConfigName}] Model reantrenat folosind {res.TrainRatingsUsed} evaluări (testat pe {res.TestRatingsCount}). RMSE = {res.Rmse:0.0000} | R² = {res.RSquared:0.0000} ({res.ElapsedMs} ms).";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RunExperiment()
    {
        var results = await trainer.RunExperimentAsync();
        var summary = string.Join(" || ", results.Select(r =>
            $"{r.ConfigName}: {r.TrainRatingsUsed} eval -> RMSE={r.Rmse:0.0000}"));
        TempData["Msg"] = "Experiment finalizat! " + summary;
        return RedirectToAction(nameof(Index));
    }
}