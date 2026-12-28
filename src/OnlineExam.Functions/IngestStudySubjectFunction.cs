using System.Net;
using System.Text.Json;
using DataRepository.GateWay;
using Domain.Aggregates;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace OnlineExam.Functions;

public class IngestStudySubjectFunction(DbConext db)
{
    public record Request(string? SubjectName, int NumberOfChapters);

    [Function(nameof(IngestStudySubjectFunction))]
    public async Task<HttpResponseData> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "ingest/subject")] HttpRequestData request,
        CancellationToken cancellationToken)
    {
        Request? input;
        try
        {
            input = await request.ReadFromJsonAsync<Request>(cancellationToken);
        }
        catch (JsonException)
        {
            return request.CreateResponse(HttpStatusCode.BadRequest);
        }

        if (input is null || string.IsNullOrWhiteSpace(input.SubjectName)
            || input.NumberOfChapters is < 1 or > 50)
        {
            var error = request.CreateResponse(HttpStatusCode.BadRequest);
            await error.WriteStringAsync("Provide a subject name and 1 to 50 chapters.");
            return error;
        }

        var subject = StudySubjects.Define(SubjectName: input.SubjectName.Trim(),
            NumberOfChapters: input.NumberOfChapters);
        db.StudySubjects.Add(subject);
        await db.SaveChangesAsync(cancellationToken);

        var response = request.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(new
        {
            id = subject.Id,
            subjectName = subject.SubjectName,
            numberOfChapters = subject.NumberOfChapters,
            status = "saved"
        }, cancellationToken);
        return response;
    }
}
