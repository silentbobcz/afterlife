using System.Text.Json;
using Afterlife.Review;

if (args is not [("check" or "apply"), var code, var path])
{
    Console.Error.WriteLine("From the repository root: dotnet run --project tools/Review -- check|apply LANGUAGE FILE.json");
    return 2;
}

try
{
    var apply = args[0] == "apply";
    var result = ReviewImport.Run("src/Afterlife.Core/Localization", code, path, apply);
    Console.WriteLine($"{code} · {result.Checked}/{result.Total} marked as checked · {result.Changes} changes.");
    Console.WriteLine(apply ? "Applied. Inspect the git diff and run the tests." : "Valid. No files written.");
    Console.WriteLine("Credits and human review status are maintained separately.");
    return 0;
}
catch (Exception error) when (error is JsonException or IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}
