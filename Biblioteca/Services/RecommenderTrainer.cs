using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.ML;
using Microsoft.ML.Trainers;
using Biblioteca.Data;
using Biblioteca.Models;

namespace Biblioteca.Services;

public record TrainingMetrics(
    string ConfigName,
    double Fraction,
    int TrainRatingsUsed,
    int TestRatingsCount,
    double Rmse,
    double RSquared,
    long ElapsedMs
);

public class RecommenderTrainer(LibraryContext db, IWebHostEnvironment env)
{
    public async Task<TrainingMetrics> TrainAsync(double trainFraction = 1.0, string configName = "C1 (100%)")
    {
// 1. Citim evaluările din baza de date (importate din book-ratings.csv)
            var ratings = await db.Rating
            .AsNoTracking()
            .OrderBy(r => r.ID)
            .Select(r => new BookRating
            {
                UserId = r.ReaderId,
                BookId = r.BookID,
                Rating = r.Stars
            })
            .ToListAsync();

        var ml = new MLContext(seed: 1);
        IDataView fullData = ml.Data.LoadFromEnumerable(ratings);

        // 2. Împărțim O SINGURĂ DATĂ în Train (80%) și Test (20%) cu seed fix,
        //    astfel încât C1, C2 și C3 să fie evaluate pe EXACT același set de test!
        var baseSplit = ml.Data.TrainTestSplit(fullData, testFraction: 0.2, seed: 1);
        var fullTrainList = ml.Data.CreateEnumerable<BookRating>(baseSplit.TrainSet, reuseRowObject: false).ToList();
        var testCount = ml.Data.CreateEnumerable<BookRating>(baseSplit.TestSet, reuseRowObject: false).Count();

        // 3. Selectăm proporția cerută din setul de antrenare (100%, 20%, 60%)
        int takeCount = Math.Max(1, (int)Math.Round(fullTrainList.Count * trainFraction));
        var subsetTrainList = fullTrainList.Take(takeCount).ToList();
        IDataView trainSubsetData = ml.Data.LoadFromEnumerable(subsetTrainList);

        var options = new MatrixFactorizationTrainer.Options
        {
            MatrixColumnIndexColumnName = "UserKey",
            MatrixRowIndexColumnName = "BookKey",
            LabelColumnName = "Label",
            NumberOfIterations = 20,
            ApproximationRank = 16
        };

        var pipeline = ml.Transforms.Conversion.MapValueToKey("UserKey", nameof(BookRating.UserId))
            .Append(ml.Transforms.Conversion.MapValueToKey("BookKey", nameof(BookRating.BookId)))
            .Append(ml.Recommendation().Trainers.MatrixFactorization(options));

        var sw = Stopwatch.StartNew();
        ITransformer model = pipeline.Fit(trainSubsetData);
        sw.Stop();

        // 4. Evaluăm pe setul de test fix
        var metrics = ml.Regression.Evaluate(model.Transform(baseSplit.TestSet));

        // 5. Salvăm modelul doar dacă antrenăm cu configurația completă (sau activă)
        var path = Path.Combine(env.ContentRootPath, "MLModels", "BookRecommender.zip");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        ml.Model.Save(model, fullData.Schema, path);

        return new TrainingMetrics(
            ConfigName: configName,
            Fraction: trainFraction,
            TrainRatingsUsed: subsetTrainList.Count,
            TestRatingsCount: testCount,
            Rmse: metrics.RootMeanSquaredError,
            RSquared: metrics.RSquared,
            ElapsedMs: sw.ElapsedMilliseconds
        );
    }

    public async Task<List<TrainingMetrics>> RunExperimentAsync()
    {
        var configs = new (string Name, double Fraction)[]
        {
            ("C1 - 100% (Referință)", 1.00),
            ("C2 - 20% (Date puține)", 0.20),
            ("C3 - 60% (Intermediar)", 0.60)
        };

        var results = new List<TrainingMetrics>();
        Console.WriteLine("\n=== EXPERIMENT CURBA DE ÎNVĂȚARE (Întrebarea 1) ===");
        foreach (var (name, fraction) in configs)
        {
            var res = await TrainAsync(fraction, name);
            results.Add(res);
            Console.WriteLine($"{res.ConfigName} | Evaluări antrenare: {res.TrainRatingsUsed} | RMSE: {res.Rmse:0.0000} | R2: {res.RSquared:0.0000} | Timp: {res.ElapsedMs} ms");
        }
        // Reantrenăm la final cu C1 (100%) ca modelul salvat pe disc să fie cel mai bun
        await TrainAsync(1.00, "C1 - 100% (Referință)");
        Console.WriteLine("====================================================\n");

        return results;
    }
}