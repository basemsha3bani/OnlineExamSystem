using System.Net.Http.Json;

var endpoint = args.Contains("--prod")
    ? "https://func-onlineexam-balshabani26.azurewebsites.net/api/ingest/subject"
    : "http://localhost:7071/api/ingest/subject";

Console.Write("SubjectName? ");
var subjectName = Console.ReadLine()?.Trim();
Console.Write("NumberOfChapters? ");
if (!int.TryParse(Console.ReadLine(), out var numberOfChapters)
    || numberOfChapters is < 1 or > 50 || string.IsNullOrEmpty(subjectName))
{
    Console.Error.WriteLine("[Agent] Enter a subject name and 1 to 50 chapters.");
    return 1;
}

using var client = new HttpClient();
try
{
    using var response = await client.PostAsJsonAsync(endpoint, new { subjectName, numberOfChapters });
    response.EnsureSuccessStatusCode();
    Console.WriteLine($"[Agent] Sent {subjectName} - {numberOfChapters} chapters");
    return 0;
}
catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
{
    Console.Error.WriteLine($"[Agent] Send failed: {ex.Message}");
    return 1;
}
