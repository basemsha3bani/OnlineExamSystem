using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;

namespace ServicesClasseslibrary.WorkerServices.ExamEvaluation
{
    public sealed class EvaluationDelayStatus
    {
        private const string Group = "evaluation_status";
        private const string Event = "EvaluationDelayChanged";
        private const string DelayMessage = "Evaluation updates are temporarily delayed.";
        private readonly SemaphoreSlim gate = new(1, 1);
        private bool delayed;

        internal async Task SubscribeAsync(EvaluationHub hub)
        {
            var ct = hub.Context.ConnectionAborted;
            await gate.WaitAsync(ct);
            try
            {
                await hub.Groups.AddToGroupAsync(hub.Context.ConnectionId, Group, ct);
                await hub.Clients.Caller.SendAsync(Event, delayed ? DelayMessage : string.Empty, ct);
            }
            finally
            {
                gate.Release();
            }
        }

        internal async Task SetAsync(IHubContext<EvaluationHub> hub, bool isDelayed, CancellationToken ct)
        {
            await gate.WaitAsync(ct);
            try
            {
                if (delayed == isDelayed) return;

                await hub.Clients.Group(Group).SendAsync(Event, isDelayed ? DelayMessage : string.Empty, ct);
                delayed = isDelayed;
            }
            finally
            {
                gate.Release();
            }
        }
    }
}
