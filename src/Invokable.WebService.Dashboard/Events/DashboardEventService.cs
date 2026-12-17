using Invokable;
using Invokable.Observability;
using Invokable.WebService.Abstractions;
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Channels;

namespace Invokable.WebService.Dashboard.Events;

/// <summary>Fans the job and journal events of Invokable out to the connected dashboard event streams.</summary>
public sealed class DashboardEventService
{
    private readonly object syncRoot = new object();
    private readonly List<Channel<string>> subscribers = new List<Channel<string>>();

    /// <summary>Subscribes a stream to the events; disposing the subscription removes it and completes its channel.</summary>
    /// <param name="subscriber">The channel receiving the pre-formatted server-sent event frames.</param>
    /// <returns>The subscription; dispose it when the client disconnects.</returns>
    public IDisposable Subscribe(Channel<string> subscriber)
    {
        ArgumentNullException.ThrowIfNull(subscriber);

        lock (syncRoot)
        {
            subscribers.Add(subscriber);
        }

        return new Subscription(this, subscriber);
    }

    /// <summary>Publishes a job lifecycle event to every connected stream.</summary>
    /// <param name="type">The lifecycle event type.</param>
    /// <param name="jobId">The identifier of the affected job.</param>
    /// <param name="jobTaskId">The identifier of the affected job task.</param>
    public void PublishJobEvent(JobExecutionEventType type, string jobId, Guid jobTaskId)
    {
        Publish("job", new { type = type.ToString(), jobId, jobTaskId });
    }

    /// <summary>Publishes a journal entry to every connected stream.</summary>
    /// <param name="jobTask">The job task whose journal received the entry.</param>
    /// <param name="entry">The recorded entry.</param>
    public void PublishJournalEvent(IJobTask jobTask, JobTaskJournalEntry entry)
    {
        Publish("journal", new { jobId = jobTask.Job.Id, jobTaskId = jobTask.JobTaskId, timestamp = entry.Timestamp, level = entry.Level.ToString(), message = entry.Message, stackTrace = entry.StackTrace });
    }

    private void Publish(string eventName, object payload)
    {
        var frame = $"event: {eventName}\ndata: {JsonSerializer.Serialize(payload, WebServiceJsonOptions.SerializerOptions)}\n\n";

        lock (syncRoot)
        {
            foreach (var subscriber in subscribers)
            {
                subscriber.Writer.TryWrite(frame);
            }
        }
    }

    private sealed class Subscription : IDisposable
    {
        private readonly DashboardEventService service;
        private readonly Channel<string> subscriber;

        public Subscription(DashboardEventService service, Channel<string> subscriber)
        {
            this.service = service;
            this.subscriber = subscriber;
        }

        public void Dispose()
        {
            lock (service.syncRoot)
            {
                service.subscribers.Remove(subscriber);
            }

            subscriber.Writer.TryComplete();
        }
    }
}
