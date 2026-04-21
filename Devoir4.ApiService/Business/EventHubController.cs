using System.Text.Json;
using Azure.Messaging.EventHubs;
using Azure.Messaging.EventHubs.Producer;
using MVC.Models;

namespace MVC.Business
{
    public class EventHubController : IAsyncDisposable
    {
        private readonly IConfiguration _configuration;
        private EventHubProducerClient? _producer;

        public EventHubController(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        private EventHubProducerClient GetProducer()
        {
            if (_producer == null)
            {
                var connectionString = _configuration.GetConnectionString("eventhubs") ?? "";
                var hubName = _configuration["ApplicationConfiguration:EventHubName"] ?? "cosmosynceventhub";
                _producer = new EventHubProducerClient(connectionString, hubName);
            }
            return _producer;
        }

        private async Task SendEventAsync(object payload, string eventType, CancellationToken cancellationToken = default)
        {
            var envelope = new DatabaseEventEnvelope
            {
                EventType = eventType,
                OccurredAtUtc = DateTime.UtcNow,
                Payload = payload
            };

            byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(envelope);
            var producer = GetProducer();

            using EventDataBatch batch = await producer.CreateBatchAsync(cancellationToken);
            if (!batch.TryAdd(new EventData(bytes)))
                throw new InvalidOperationException("Unable to add event to Event Hub batch.");

            await producer.SendAsync(batch, cancellationToken);
        }

        public Task PublishPostCreatedAsync(PostCreatedEvent payload, CancellationToken cancellationToken = default) =>
            SendEventAsync(payload, DatabaseEventTypes.PostCreated, cancellationToken);

        public Task PublishCommentCreatedAsync(CommentCreatedEvent payload, CancellationToken cancellationToken = default) =>
            SendEventAsync(payload, DatabaseEventTypes.CommentCreated, cancellationToken);

        public Task PublishPostLikeIncrementedAsync(PostCounterChangedEvent payload, CancellationToken cancellationToken = default) =>
            SendEventAsync(payload, DatabaseEventTypes.PostLikeIncremented, cancellationToken);

        public Task PublishPostDislikeIncrementedAsync(PostCounterChangedEvent payload, CancellationToken cancellationToken = default) =>
            SendEventAsync(payload, DatabaseEventTypes.PostDislikeIncremented, cancellationToken);

        public Task PublishCommentLikeIncrementedAsync(CommentCounterChangedEvent payload, CancellationToken cancellationToken = default) =>
            SendEventAsync(payload, DatabaseEventTypes.CommentLikeIncremented, cancellationToken);

        public Task PublishCommentDislikeIncrementedAsync(CommentCounterChangedEvent payload, CancellationToken cancellationToken = default) =>
            SendEventAsync(payload, DatabaseEventTypes.CommentDislikeIncremented, cancellationToken);

        public Task PublishPostContentModeratedAsync(PostContentModeratedEvent payload, CancellationToken cancellationToken = default) =>
            SendEventAsync(payload, DatabaseEventTypes.PostContentModerated, cancellationToken);

        public Task PublishCommentContentModeratedAsync(CommentContentModeratedEvent payload, CancellationToken cancellationToken = default) =>
            SendEventAsync(payload, DatabaseEventTypes.CommentContentModerated, cancellationToken);

        public async ValueTask DisposeAsync()
        {
            if (_producer != null)
                await _producer.DisposeAsync();
        }
    }
}