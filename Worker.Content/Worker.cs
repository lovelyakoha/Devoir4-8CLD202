using Azure.Core;
using Azure.Messaging.ServiceBus;
using Azure.Messaging.EventHubs.Producer;
using Azure.Messaging.EventHubs;
using System.Collections.Concurrent;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Specialized;
using Azure.AI.ContentSafety;
using System.Text.Json;
using Microsoft.Azure.Cosmos;
using MVC.Models;
using Azure;

namespace Worker_Content
{
    public class Worker : BackgroundService
    {
        private readonly ILogger<Worker> _logger;
        private readonly IConfiguration _configuration;
        private ServiceBusClient _serviceBusClient;
        private ServiceBusProcessor _processor;
        private ConcurrentQueue<ServiceBusReceivedMessage> _messageQueue;
        private BlobServiceClient _blobServiceClient;
        private CosmosClient _cosmosClient;
        private Container _containerPosts;
        private Container _containerComments;
        private ContentSafetyClient _contentSafetyClient;
        private SemaphoreSlim _semaphore;
        private EventHubProducerClient _eventHubProducer;
        private const int ConcurentJobLimit = 1;

        public Worker(ILogger<Worker> logger, IConfiguration configuration)
        {
            _logger = logger;
            _configuration = configuration;

            var contentSafetyEndpoint = _configuration["ContentSafety:Endpoint"] ?? _configuration["CONTENT_SAFETY_ENDPOINT"] ?? "";
            var contentSafetyKey = _configuration["ContentSafety:Key"] ?? _configuration["CONTENT_SAFETY_KEY"] ?? "";
            var cosmosDbKey = _configuration.GetConnectionString("cosmos") ?? _configuration["CosmosDb:ConnectionString"] ?? "";
            var blobKey = _configuration.GetConnectionString("unvalidated") ?? _configuration["BlobStorage:ConnectionString"] ?? "";
            var serviceBusKey = _configuration.GetConnectionString("servicebus") ?? _configuration["ServiceBus:ConnectionString"] ?? "";
            var eventHubKey = _configuration.GetConnectionString("eventhubs") ?? _configuration["EventHub:ConnectionString"] ?? "";
            var sbQueueName = _configuration["ApplicationConfiguration:ContentQueueName"] ?? "content-validation";
            var cosmosDatabaseName = _configuration["ApplicationConfiguration:CosmosDatabaseName"] ?? "ApplicationDB";
            var cosmosPostsContainer = _configuration["ApplicationConfiguration:CosmosPostsContainerName"] ?? "Posts";
            var cosmosCommentsContainer = _configuration["ApplicationConfiguration:CosmosCommentsContainerName"] ?? "Comments";
            var blobContainer1 = _configuration["ApplicationConfiguration:UnvalidatedBlob"] ?? "unvalidated";
            var blobContainer2 = _configuration["ApplicationConfiguration:ValidatedBlob"] ?? "validated";
            var eventHubName = _configuration["ApplicationConfiguration:EventHubName"] ?? "cosmosynceventhub";

            // Content Safety
            if (!string.IsNullOrEmpty(contentSafetyEndpoint) && !string.IsNullOrEmpty(contentSafetyKey))
                _contentSafetyClient = new ContentSafetyClient(new Uri(contentSafetyEndpoint), new AzureKeyCredential(contentSafetyKey));

            // CosmosDb
            CosmosClientOptions cosmosClientOptions = new CosmosClientOptions
            {
                MaxRetryAttemptsOnRateLimitedRequests = 9,
                MaxRetryWaitTimeOnRateLimitedRequests = TimeSpan.FromSeconds(30),
                RequestTimeout = TimeSpan.FromSeconds(60),
                ConnectionMode = ConnectionMode.Gateway,
                EnableTcpConnectionEndpointRediscovery = true
            };

            if (!string.IsNullOrEmpty(cosmosDbKey))
            {
                _cosmosClient = new CosmosClient(cosmosDbKey, cosmosClientOptions);
                _containerPosts = _cosmosClient.GetContainer(cosmosDatabaseName, cosmosPostsContainer);
                _containerComments = _cosmosClient.GetContainer(cosmosDatabaseName, cosmosCommentsContainer);
            }

            // Blob
            BlobClientOptions blobClientOptions = new BlobClientOptions
            {
                Retry = {
                    Delay = TimeSpan.FromSeconds(2),
                    MaxRetries = 5,
                    Mode = RetryMode.Exponential,
                    MaxDelay = TimeSpan.FromSeconds(10)
                },
            };

            if (!string.IsNullOrEmpty(blobKey))
                _blobServiceClient = new BlobServiceClient(blobKey, blobClientOptions);

            // Service Bus
            _messageQueue = new ConcurrentQueue<ServiceBusReceivedMessage>();

            ServiceBusClientOptions clientOptions = new ServiceBusClientOptions
            {
                RetryOptions = new ServiceBusRetryOptions
                {
                    Delay = TimeSpan.FromSeconds(10),
                    MaxDelay = TimeSpan.FromSeconds(60),
                    Mode = ServiceBusRetryMode.Exponential,
                    MaxRetries = 6,
                },
                TransportType = ServiceBusTransportType.AmqpWebSockets,
                ConnectionIdleTimeout = TimeSpan.FromMinutes(10)
            };

            if (!string.IsNullOrEmpty(serviceBusKey))
            {
                _serviceBusClient = new ServiceBusClient(serviceBusKey, clientOptions);
                _processor = _serviceBusClient.CreateProcessor(sbQueueName, new ServiceBusProcessorOptions
                {
                    MaxConcurrentCalls = 5,
                    AutoCompleteMessages = false
                });

                _processor.ProcessMessageAsync += MessageHandler;
                _processor.ProcessErrorAsync += ErrorHandler;
            }

            _semaphore = new SemaphoreSlim(ConcurentJobLimit);

            if (!string.IsNullOrEmpty(eventHubKey))
                _eventHubProducer = new EventHubProducerClient(eventHubKey, eventHubName);
        }

        private async Task MessageHandler(ProcessMessageEventArgs args)
        {
            await _semaphore.WaitAsync();
            _messageQueue.Enqueue(args.Message);
            _ = ProcessMessagesAsync(args);
        }

        private async Task ProcessMessagesAsync(ProcessMessageEventArgs args)
        {
            try
            {
                ContentTypeValidation message = JsonSerializer.Deserialize<ContentTypeValidation>(args.Message.Body.ToString())!;

                if (message == null)
                    throw new InvalidOperationException("Message deserialization failed.");

                _logger.LogInformation($"Processing message: {args.Message.MessageId}, PostId : {message.PostId}, ContentType : {message.ContentType}");

                bool Approved;
                Uri uri;

                switch (message.ContentType)
                {
                    case MVC.Models.ContentType.Text:
                        Approved = await ProcessTextValidationAsync(message.Content);
                        await UpdateCommentDatabaseAsync(message.CommentId, message.PostId, Approved);
                        break;

                    case MVC.Models.ContentType.Image:
                        using (MemoryStream ms = new MemoryStream())
                        {
                            Approved = await ProcessImageValidationAsync(message.Content, ms);
                            uri = await UploadImageAsync(message.Content, ms);
                        }
                        await PublishPostContentModeratedAsync(message.PostId, uri, Approved);
                        await DeleteImageAsync(message.Content);
                        break;
                }

                await args.CompleteMessageAsync(args.Message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error processing message: {args.Message.MessageId}");
                await HandleMessageErrorAsync(args);
            }
            finally
            {
                _semaphore.Release();
            }
        }

        private async Task DeleteImageAsync(string imageId)
        {
            var blobContainer1 = _configuration["ApplicationConfiguration:UnvalidatedBlob"] ?? "unvalidated";
            var blob = _blobServiceClient.GetBlobContainerClient(blobContainer1).GetBlockBlobClient(imageId.ToString());
            await blob.DeleteAsync();
        }

        private async Task UpdateCommentDatabaseAsync(Guid commentId, Guid postId, bool Approved)
        {
            var evt = new CommentContentModeratedEvent
            {
                CommentId = commentId,
                PostId = postId,
                Approved = Approved
            };
            await PublishDatabaseEventAsync(evt, DatabaseEventTypes.CommentContentModerated);
        }

        private async Task PublishPostContentModeratedAsync(Guid postId, Uri blobUri, bool Approved)
        {
            var evt = new PostContentModeratedEvent
            {
                PostId = postId,
                Approved = Approved,
                NewUrl = blobUri.ToString()
            };
            await PublishDatabaseEventAsync(evt, DatabaseEventTypes.PostContentModerated);
        }

        private async Task<Uri> UploadImageAsync(string imageId, MemoryStream ms)
        {
            var blobContainer2 = _configuration["ApplicationConfiguration:ValidatedBlob"] ?? "validated";
            var blob2 = _blobServiceClient.GetBlobContainerClient(blobContainer2).GetBlockBlobClient(imageId.ToString());
            ms.Position = 0;
            await blob2.UploadAsync(ms);
            return blob2.Uri;
        }

        private async Task PublishDatabaseEventAsync(object payload, string eventType)
        {
            var envelope = new DatabaseEventEnvelope
            {
                EventType = eventType,
                OccurredAtUtc = DateTime.UtcNow,
                Payload = payload
            };

            byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(envelope);

            using EventDataBatch batch = await _eventHubProducer.CreateBatchAsync();
            if (!batch.TryAdd(new EventData(bytes)))
                throw new InvalidOperationException("Unable to add database event to Event Hub batch.");

            await _eventHubProducer.SendAsync(batch);
        }

        private async Task<bool> ProcessTextValidationAsync(string Text)
        {
            AnalyzeTextOptions request = new AnalyzeTextOptions(Text);
            try
            {
                var response = await _contentSafetyClient.AnalyzeTextAsync(request);
                return CheckTextSeverity(response.Value.CategoriesAnalysis, TextCategory.Hate.ToString(), TextCategory.SelfHarm.ToString(), TextCategory.Sexual.ToString(), TextCategory.Violence.ToString());
            }
            catch (RequestFailedException ex)
            {
                _logger.LogError("Analyze text failed. Status: {0}, Error: {1}", ex.Status, ex.Message);
                throw;
            }
        }

        private bool CheckTextSeverity(IReadOnlyList<TextCategoriesAnalysis> analysis, params string[] categories)
        {
            foreach (var category in categories)
            {
                int severity = analysis.FirstOrDefault(a => a.Category == category)?.Severity ?? 0;
                if (severity > 0) return true;
            }
            return false;
        }

        private async Task<bool> ProcessImageValidationAsync(string imageId, MemoryStream ms)
        {
            var blobContainer1 = _configuration["ApplicationConfiguration:UnvalidatedBlob"] ?? "unvalidated";
            var blob = _blobServiceClient.GetBlobContainerClient(blobContainer1).GetBlockBlobClient(imageId.ToString());
            await blob.DownloadToAsync(ms);
            ms.Position = 0;

            ContentSafetyImageData image = new ContentSafetyImageData(BinaryData.FromStream(ms));
            AnalyzeImageOptions request = new AnalyzeImageOptions(image);
            try
            {
                var response = await _contentSafetyClient.AnalyzeImageAsync(request);
                return CheckImageSeverity(response.Value.CategoriesAnalysis, ImageCategory.Hate.ToString(), ImageCategory.SelfHarm.ToString(), ImageCategory.Sexual.ToString(), ImageCategory.Violence.ToString());
            }
            catch (RequestFailedException ex)
            {
                _logger.LogError("Analyze image failed. Status: {0}, Error: {1}", ex.Status, ex.Message);
                throw;
            }
        }

        private bool CheckImageSeverity(IReadOnlyList<ImageCategoriesAnalysis> analysis, params string[] categories)
        {
            foreach (var category in categories)
            {
                int severity = analysis.FirstOrDefault(a => a.Category == category)?.Severity ?? 0;
                if (severity > 0) return false;
            }
            return true;
        }

        private async Task HandleMessageErrorAsync(ProcessMessageEventArgs args)
        {
            if (args.Message.DeliveryCount > 5)
                await args.DeadLetterMessageAsync(args.Message, "Processing Error", "Exceed Maximum retries");
            else
                await args.AbandonMessageAsync(args.Message);
        }

        private Task ErrorHandler(ProcessErrorEventArgs args)
        {
            _logger.LogError(args.Exception, "Error processing messages.");
            return Task.CompletedTask;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (_processor == null)
            {
                _logger.LogWarning("Service Bus processor not configured.");
                return;
            }

            await _processor.StartProcessingAsync(stoppingToken);

            while (!stoppingToken.IsCancellationRequested)
            {
                if (_logger.IsEnabled(LogLevel.Information))
                    _logger.LogInformation("Worker running at: {time}", DateTimeOffset.Now);
                await Task.Delay(5000, stoppingToken);
            }

            await _processor.StopProcessingAsync(stoppingToken);
        }

        public override async Task StopAsync(CancellationToken stoppingToken)
        {
            if (_processor != null)
                await _processor.CloseAsync();
            await base.StopAsync(stoppingToken);
        }
    }
}