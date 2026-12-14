using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.Http;

namespace ServicesClasseslibrary.WorkerServices.ExamEvaluation
{
    public class EvaluationHub : Hub
    {
        private readonly EvaluationDelayStatus delayStatus;

        public EvaluationHub(EvaluationDelayStatus delayStatus)
        {
            this.delayStatus = delayStatus;
        }
        // Client will listen to this
        public async Task SendEvaluationCompleted(string candidateId, string examTitle)
        {
            await Clients.User(candidateId).SendAsync("EvaluationCompleted", examTitle);
        }
        public override async Task OnConnectedAsync()
        {
            if (Context.GetHttpContext().Session.GetString("Role") == "Examiner")
            {
                await delayStatus.SubscribeAsync(this);
            }

            var candidateId = Context.GetHttpContext().Request.Query["candidateId"];
            if (!string.IsNullOrEmpty(candidateId))
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, $"candidate_{candidateId}");
            }
            await base.OnConnectedAsync();
        }
    }
}
