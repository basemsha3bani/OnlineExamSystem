using Domain.DTOs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.SignalR;
using RabbitMQ.Client.Exceptions;
using System.IO;
using OnlineExamSystem.Application.Interface.Events;
using ServicesClasseslibrary.WorkerServices.Interface.Analytics;
using ServicesClasseslibrary.WorkerServices.Interface.Examiner;
using ServicesClasseslibrary.WorkerServices.Messaging;
using System;
using System.Threading;
using System.Threading.Tasks;
namespace ServicesClasseslibrary.WorkerServices.ExamEvaluation
{
    public class AttemptEvaluationCompletionChecker : BackgroundWorkerLoop
    {
        private readonly IServiceScopeFactory scopes;
        private readonly ILogger<AttemptEvaluationCompletionChecker> logger;
        private readonly BrokerWorkerOptions options;
        private readonly IEvaluationResultQueue results;
        IAnalyticsQueue analyticsQueue;
        public AttemptEvaluationCompletionChecker(IServiceScopeFactory scopes, ILogger<AttemptEvaluationCompletionChecker> logger, BrokerWorkerOptions options, IEvaluationResultQueue results, IAnalyticsQueue analytics) : base(logger, options.EvaluationInterval, options.RetryDelay)
        {
            this.scopes = scopes; this.logger = logger; this.options = options; this.results = results; this.analyticsQueue = analytics;
        }

        private bool subscribed;



        protected override async Task RunAsync(CancellationToken ct)
        {
            using var scope = scopes.CreateScope();
            if (!subscribed)
            {
                var eventBus = scope.ServiceProvider.GetRequiredService<IEventBus>();
                await eventBus.SubscribeAsync<ExamGradedEvent>(evt =>
                {
                    results.Enqueue(new System.Tuple<int, int, decimal>(evt.AttemptId, evt.ExaminerId, evt.score));
                    analyticsQueue.Enqueue(AnalyticsJobDTO.Define( evt.ExaminerId, evt.AttemptId));

                    subscribed = true;
                    return Task.CompletedTask;
                });
            }
            await scope.ServiceProvider.GetRequiredService<IEvaluationPublisher>().PublishEvaluatedExams();
            //await this.RunNotificationsAsync(ct);
        }
    }
    public class AttemptEvaluationsCompletionNotifier : BackgroundWorkerLoop
    {
        private readonly IServiceScopeFactory scopes;
        private readonly IHubContext<EvaluationHub> hub;
        private readonly EvaluationDelayStatus delayStatus;

        public AttemptEvaluationsCompletionNotifier(
            ILogger<AttemptEvaluationsCompletionNotifier> logger,
            BrokerWorkerOptions options,
            IServiceScopeFactory scopes,
            IHubContext<EvaluationHub> hub,
            EvaluationDelayStatus delayStatus)
            : base(logger, options.EvaluationInterval, options.RetryDelay)
        {
            this.scopes = scopes;
            this.hub = hub;
            this.delayStatus = delayStatus;
        }

        protected override async Task RunAsync(CancellationToken ct)
        {
            using var scope = scopes.CreateScope();
            await scope.ServiceProvider.GetRequiredService<IEvaluationNotifier>()
                .SendOneBatchAsync(ct, () => delayStatus.SetAsync(hub, false, ct));
        }

        protected override async Task HandleExceptionAsync(Exception exception, CancellationToken ct)
        {
            if (!ct.IsCancellationRequested &&
                exception is BrokerUnreachableException or AlreadyClosedException or IOException)
            {
                try
                {
                    await delayStatus.SetAsync(hub, true, ct);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
                catch (Exception notificationException)
                {
                    exception = new AggregateException(exception, notificationException);
                }
            }

            await base.HandleExceptionAsync(exception, ct);
        }

    }
}
