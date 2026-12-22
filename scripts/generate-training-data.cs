// Generates the synthetic training set of the calorie recommender. No real people are behind any row.
// Run from the repository root: dotnet run scripts/generate-training-data.cs
// The seed is fixed, so every run writes the same file. The formula is documented in recommender-dokumentacija.md.
using System.Globalization;
using System.Text;

const int Seed = 220324;
const int RowCount = 5000;
const double KcalPerKg = 7700;
const double EnergyBalanceShare = 0.6;

var random = new Random(Seed);
var output = args.Length > 0 ? args[0] : "src/FitTrack.Api/SeedData/Recommender/training-data.csv";
var csv = new StringBuilder("gender,age,height,weight,avg_calories_30d,weight_change_per_week,workouts_per_week,maintenance_kcal\n");

for (var row = 0; row < RowCount; row++)
{
    var male = random.Next(2) == 1;
    var age = random.Next(16, 76);
    var height = male ? random.Next(160, 201) : random.Next(150, 186);
    var bodyMassIndex = Uniform(17, 35);
    var weight = Math.Round(bodyMassIndex * Math.Pow(height / 100.0, 2), 1);
    var workouts = Math.Round(Uniform(0, 7), 1);

    var basal = male
        ? 88.362 + 13.397 * weight + 4.799 * height - 5.677 * age
        : 447.593 + 9.247 * weight + 3.098 * height - 4.330 * age;
    var activity = Math.Round(workouts) switch { 0 => 1.2, <= 2 => 1.375, <= 4 => 1.55, _ => 1.725 };
    var formula = basal * activity;

    var change = Math.Round(Uniform(-0.8, 0.6), 2);
    var intake = Math.Round(Math.Clamp(formula * Normal(1, 0.1) + change * KcalPerKg / 7 + Normal(0, 100), 900, 6000));
    var energyBalance = intake - change * KcalPerKg / 7;
    var maintenance = Math.Round(EnergyBalanceShare * energyBalance + (1 - EnergyBalanceShare) * formula + Normal(0, 60));

    csv.Append(string.Join(',', new[] { male ? 1 : 0, age, height, weight, intake, change, workouts, maintenance }
        .Select(value => value.ToString(CultureInfo.InvariantCulture)))).Append('\n');
}

File.WriteAllText(output, csv.ToString());
Console.WriteLine($"Wrote {RowCount} rows to {output}");

double Uniform(double from, double to) => from + random.NextDouble() * (to - from);

// Box-Muller transform of two uniform values.
double Normal(double mean, double deviation) =>
    mean + deviation * Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
