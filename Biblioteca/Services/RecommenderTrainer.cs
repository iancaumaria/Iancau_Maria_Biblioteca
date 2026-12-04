using Microsoft.EntityFrameworkCore;
using Microsoft.ML;
using Microsoft.ML.Trainers;
using Biblioteca.Data;
using Biblioteca.Models;

namespace Biblioteca.Services;

public class RecommenderTrainer(LibraryContext db, IWebHostEnvironment env)
{
    public async Task<(double Rmse, int Count)> TrainAsync()
    {
        // 1. Citim evaluările din baza de date și le transformăm în BookRating
        var ratings = await db.Rating
            .AsNoTracking()
            .Select(r => new BookRating
            {
                UserId = r.ReaderId,
                BookId = r.BookID,
                Rating = r.Stars
            })
            .ToListAsync();

        // 2. Încărcăm datele în ML.NET și antrenăm modelul
        var ml = new MLContext(seed: 1);
        IDataView data = ml.Data.LoadFromEnumerable(ratings);
        var split = ml.Data.TrainTestSplit(data, testFraction: 0.2);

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

        ITransformer model = pipeline.Fit(split.TrainSet);

        // 3. Evaluăm pe setul de test și salvăm modelul în MLModels/BookRecommender.zip
        var metrics = ml.Regression.Evaluate(model.Transform(split.TestSet));

        var path = Path.Combine(env.ContentRootPath, "MLModels", "BookRecommender.zip");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        ml.Model.Save(model, data.Schema, path);

        return (metrics.RootMeanSquaredError, ratings.Count);
    }
}