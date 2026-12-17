using Invokable.Observability;
using Invokable.Service;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Invokable.WebService.Dashboard.Events;

/// <summary>Forwards the job and journal events of Invokable to the dashboard event streams.</summary>
public sealed class DashboardEventFanOutHandler : IInvokableEventHandler<JobExecutionEvent>, IInvokableEventHandler<JobTaskJournalEvent>
{
    private readonly DashboardEventService eventService;

    /// <summary>Creates the fan-out handler.</summary>
    /// <param name="eventService">The service distributing the events to the connected streams.</param>
    public DashboardEventFanOutHandler(DashboardEventService eventService)
    {
        this.eventService = eventService ?? throw new ArgumentNullException(nameof(eventService));
    }

    /// <inheritdoc />
    public Task HandleAsync(JobExecutionEvent @event, CancellationToken cancellationToken)
    {
        eventService.PublishJobEvent(@event.Type, @event.Job.Id, @event.JobTask.JobTaskId);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task HandleAsync(JobTaskJournalEvent @event, CancellationToken cancellationToken)
    {
        eventService.PublishJournalEvent(@event.JobTask, @event.Entry);
        return Task.CompletedTask;
    }
}
