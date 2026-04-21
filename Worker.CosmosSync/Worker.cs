using System.Text.Json;
using Azure.Messaging.EventHubs;
using Azure.Messaging.EventHubs.Consumer;
using Microsoft.Azure.Cosmos;
using MVC.Models;

namespace Worker_CosmosSync
{
    public class Worker : BackgroundService
    {
        private readonly ILogger<Worker> _logger;
        private readonly IConfiguration _configuration;
        private EventHubConsumerClient _consumer;
        private Container _postsContainer;
        private Container _commentsContainer;

        public Worker(ILogger<Worker> logger, IConfiguration configuration)
        {
            _logger = logger;
            _configuration = configuration;

            var eventHubKey = _configuration.GetConnectionString("eventhubs") ?? _configuration["EventHub:ConnectionString"] ?? "";
            var eventHubName = _configuration["ApplicationConfiguration:EventHubName"] ?? "cosmosynceventhub";
            var consumerGroup = _configuration["ApplicationConfiguration:EventHubConsumerGroup"] ?? "$Default";
            var cosmosKey = _configuration.GetConnectionString("cosmos") ?? _configuration["CosmosDb:ConnectionString"] ?? "";
            var cosmosDatabaseName = _configuration["ApplicationConfiguration:CosmosDatabaseName"] ?? "ApplicationDB";
            var cosmosPostsContainer = _configuration["ApplicationConfiguration:CosmosPostsContainerName"] ?? "Posts";
            var cosmosCommentsContainer = _configuration["ApplicationConfiguration:CosmosCommentsContainerName"] ?? "Comments";

            if (!string.IsNullOrEmpty(eventHubKey))
            {
                _consumer = new EventHubConsumerClient(
                    consumerGroup,
                    eventHubKey,
                    eventHubName);
            }

            if (!string.IsNullOrEmpty(cosmosKey))
            {
                var cosmosClient = new CosmosClient(cosmosKey, new CosmosClientOptions
                {
                    MaxRetryAttemptsOnRateLimitedRequests = 9,
                    MaxRetryWaitTimeOnRateLimitedRequests = TimeSpan.FromSeconds(30),
                    RequestTimeout = TimeSpan.FromSeconds(60),
                    ConnectionMode = ConnectionMode.Gateway,
                    EnableTcpConnectionEndpointRediscovery = true
                });

                _postsContainer = cosmosClient.GetContainer(cosmosDatabaseName, cosmosPostsContainer);
                _commentsContainer = cosmosClient.GetContainer(cosmosDatabaseName, cosmosCommentsContainer);
            }
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (_consumer == null)
            {
                _logger.LogWarning("Event Hub consumer not configured.");
                return;
            }

            await foreach (PartitionEvent partitionEvent in _consumer.ReadEventsAsync(stoppingToken))
            {
                try
                {
                    if (partitionEvent.Data == null)
                        continue;

                    var envelope = JsonSerializer.Deserialize<DatabaseEventEnvelope>(partitionEvent.Data.EventBody.ToArray());
                    if (envelope == null)
                        continue;

                    _logger.LogInformation("Processing database event: {EventType}", envelope.EventType);
                    await HandleEventAsync(envelope, stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error processing Event Hub message.");
                }
            }
        }

        private async Task HandleEventAsync(DatabaseEventEnvelope envelope, CancellationToken cancellationToken)
        {
            switch (envelope.EventType)
            {
                case DatabaseEventTypes.PostCreated:
                    await HandlePostCreatedAsync(envelope, cancellationToken);
                    break;
                case DatabaseEventTypes.CommentCreated:
                    await HandleCommentCreatedAsync(envelope, cancellationToken);
                    break;
                case DatabaseEventTypes.PostLikeIncremented:
                    await HandlePostCounterChangedAsync(envelope, cancellationToken, like: true);
                    break;
                case DatabaseEventTypes.PostDislikeIncremented:
                    await HandlePostCounterChangedAsync(envelope, cancellationToken, like: false);
                    break;
                case DatabaseEventTypes.CommentLikeIncremented:
                    await HandleCommentCounterChangedAsync(envelope, cancellationToken, like: true);
                    break;
                case DatabaseEventTypes.CommentDislikeIncremented:
                    await HandleCommentCounterChangedAsync(envelope, cancellationToken, like: false);
                    break;
                case DatabaseEventTypes.PostContentModerated:
                    await HandlePostContentModeratedAsync(envelope, cancellationToken);
                    break;
                case DatabaseEventTypes.CommentContentModerated:
                    await HandleCommentContentModeratedAsync(envelope, cancellationToken);
                    break;
            }
        }

        private static T? DeserializePayload<T>(DatabaseEventEnvelope envelope) where T : class
        {
            string? json = envelope.Payload is JsonElement je ? je.GetRawText() : envelope.Payload?.ToString();
            return string.IsNullOrEmpty(json) ? null : JsonSerializer.Deserialize<T>(json);
        }

        private static PartitionKey Pk(string value) => new(value);

        private async Task HandlePostCreatedAsync(DatabaseEventEnvelope envelope, CancellationToken cancellationToken)
        {
            if (DeserializePayload<PostCreatedEvent>(envelope) is not { } data)
                return;

            var item = new
            {
                id = data.PostId.ToString(),
                data.Title,
                data.Category,
                data.User,
                Like = 0,
                Dislike = 0,
                data.Created,
                data.Url,
                data.BlobImage,
                IsApproved = (bool?)null
            };

            await _postsContainer.UpsertItemAsync(item, Pk(data.PostId.ToString()), cancellationToken: cancellationToken);
        }

        private async Task HandleCommentCreatedAsync(DatabaseEventEnvelope envelope, CancellationToken cancellationToken)
        {
            if (DeserializePayload<CommentCreatedEvent>(envelope) is not { } data)
                return;

            var item = new
            {
                id = data.CommentId.ToString(),
                data.Commentaire,
                data.User,
                Like = 0,
                Dislike = 0,
                data.Created,
                data.PostId,
                IsApproved = (bool?)null
            };

            await _commentsContainer.UpsertItemAsync(item, Pk(data.PostId.ToString()), cancellationToken: cancellationToken);
        }

        private async Task HandlePostCounterChangedAsync(DatabaseEventEnvelope envelope, CancellationToken cancellationToken, bool like)
        {
            if (DeserializePayload<PostCounterChangedEvent>(envelope) is not { } data)
                return;

            var pk = Pk(data.PostId.ToString());
            var response = await _postsContainer.ReadItemAsync<dynamic>(data.PostId.ToString(), pk, cancellationToken: cancellationToken);
            var item = response.Resource;

            if (like) item.Like = item.Like + 1;
            else item.Dislike = item.Dislike + 1;

            await _postsContainer.ReplaceItemAsync(item, data.PostId.ToString(), pk, cancellationToken: cancellationToken);
        }

        private async Task HandleCommentCounterChangedAsync(DatabaseEventEnvelope envelope, CancellationToken cancellationToken, bool like)
        {
            if (DeserializePayload<CommentCounterChangedEvent>(envelope) is not { } data)
                return;

            var pk = Pk(data.PostId.ToString());
            var response = await _commentsContainer.ReadItemAsync<dynamic>(data.CommentId.ToString(), pk, cancellationToken: cancellationToken);
            var item = response.Resource;

            if (like) item.Like = item.Like + 1;
            else item.Dislike = item.Dislike + 1;

            await _commentsContainer.ReplaceItemAsync(item, data.CommentId.ToString(), pk, cancellationToken: cancellationToken);
        }

        private async Task HandlePostContentModeratedAsync(DatabaseEventEnvelope envelope, CancellationToken cancellationToken)
        {
            if (DeserializePayload<PostContentModeratedEvent>(envelope) is not { } data)
                return;

            var pk = Pk(data.PostId.ToString());
            var response = await _postsContainer.ReadItemAsync<dynamic>(data.PostId.ToString(), pk, cancellationToken: cancellationToken);
            var item = response.Resource;

            item.IsApproved = data.Approved;
            if (!string.IsNullOrEmpty(data.NewUrl))
                item.Url = data.NewUrl;

            await _postsContainer.ReplaceItemAsync(item, data.PostId.ToString(), pk, cancellationToken: cancellationToken);
        }

        private async Task HandleCommentContentModeratedAsync(DatabaseEventEnvelope envelope, CancellationToken cancellationToken)
        {
            if (DeserializePayload<CommentContentModeratedEvent>(envelope) is not { } data)
                return;

            var pk = Pk(data.PostId.ToString());
            var response = await _commentsContainer.ReadItemAsync<dynamic>(data.CommentId.ToString(), pk, cancellationToken: cancellationToken);
            var item = response.Resource;

            item.IsApproved = data.Approved;

            await _commentsContainer.ReplaceItemAsync(item, data.CommentId.ToString(), pk, cancellationToken: cancellationToken);
        }

        public override async Task StopAsync(CancellationToken cancellationToken)
        {
            if (_consumer != null)
                await _consumer.CloseAsync(cancellationToken);
            await base.StopAsync(cancellationToken);
        }
    }
}