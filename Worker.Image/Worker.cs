using Azure.Core;
using Azure.Messaging.ServiceBus;
using System.Collections.Concurrent;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Specialized;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Processing;
using System.Text.Json;
using MVC.Models;

namespace Worker_Image
{
    public class Worker : BackgroundService
    {
        private readonly ILogger<Worker> _logger;
        private readonly IConfiguration _configuration;
        private ServiceBusClient _serviceBusClient;
        private ServiceBusProcessor _processor;
        private ConcurrentQueue<ServiceBusReceivedMessage> _messageQueue;
        private BlobServiceClient _blobServiceClient;
        private SemaphoreSlim _semaphore;

        private const int ConcurentJobLimit = 5;
        private const int ProcessingDelayMS = 1000;

        public Worker(ILogger<Worker> logger, IConfiguration configuration)
        {
            _logger = logger;
            _configuration = configuration;

            var blobKey = _configuration.GetConnectionString("unvalidated") ?? _configuration["BlobStorage:ConnectionString"] ?? "";
            var serviceBusKey = _configuration.GetConnectionString("servicebus") ?? _configuration["ServiceBus:ConnectionString"] ?? "";
            var sbResizeQueue = _configuration["ApplicationConfiguration:ImageQueueName"] ?? "image-resize";
            var blobContainer1 = _configuration["ApplicationConfiguration:UnvalidatedBlob"] ?? "unvalidated";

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
                _processor = _serviceBusClient.CreateProcessor(sbResizeQueue, new ServiceBusProcessorOptions
                {
                    MaxConcurrentCalls = 5,
                    AutoCompleteMessages = false
                });

                _processor.ProcessMessageAsync += MessageHandler;
                _processor.ProcessErrorAsync += ErrorHandler;
            }

            _semaphore = new SemaphoreSlim(ConcurentJobLimit);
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
                var message = JsonSerializer.Deserialize<Tuple<Guid, Guid>>(args.Message.Body.ToString());
                if (message == null)
                    throw new InvalidOperationException("Message deserialization failed.");

                _logger.LogInformation($"Processing message: {args.Message.MessageId}, PostId : {message.Item2}, Image : {message.Item1}");

                using (MemoryStream ms = new MemoryStream())
                {
                    try
                    {
                        await ProcessImageAsync(message.Item1, ms);
                        await SendContentValidationAfterResizeAsync(message.Item1, message.Item2);
                        await args.CompleteMessageAsync(args.Message);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, $"Error processing image for message: {args.Message.MessageId}");
                        await HandleMessageProcessingErrorAsync(args);
                    }
                }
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

        private async Task ProcessImageAsync(Guid imageId, MemoryStream ms)
        {
            var blobContainer1 = _configuration["ApplicationConfiguration:UnvalidatedBlob"] ?? "unvalidated";
            var blobContainer2 = _configuration["ApplicationConfiguration:ValidatedBlob"] ?? "validated";

            bool Container1 = await _blobServiceClient.GetBlobContainerClient(blobContainer1).GetBlobClient(imageId.ToString()).ExistsAsync();

            var blob = _blobServiceClient.GetBlobContainerClient(Container1 ? blobContainer1 : blobContainer2).GetBlockBlobClient(imageId.ToString());
            await blob.DownloadToAsync(ms);
            ms.Position = 0;

            using (var image = Image.Load(ms))
            {
                image.Mutate(c => c.Resize(500, 0));
                ms.Position = 0;
                await image.SaveAsPngAsync(ms);
                ms.Position = 0;
            }

            await Task.Delay(ProcessingDelayMS);
            await blob.UploadAsync(ms);
        }

        private async Task SendContentValidationAfterResizeAsync(Guid imageId, Guid postId)
        {
            var sbContentQueue = _configuration["ApplicationConfiguration:ContentQueueName"] ?? "content-validation";
            var payload = new ContentTypeValidation(MVC.Models.ContentType.Image, imageId.ToString(), Guid.Empty, postId);
            ServiceBusMessage message = new ServiceBusMessage(JsonSerializer.Serialize(payload));

            await using var sender = _serviceBusClient.CreateSender(sbContentQueue);
            await sender.SendMessageAsync(message);
        }

        private async Task HandleMessageProcessingErrorAsync(ProcessMessageEventArgs args)
        {
            if (args.Message.DeliveryCount > 5)
                await args.DeadLetterMessageAsync(args.Message, "Image Processing Error", "Exceed Maximum retries");
            else
                await args.AbandonMessageAsync(args.Message);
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