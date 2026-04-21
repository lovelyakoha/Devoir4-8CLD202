using MVC.Models;
using Azure.Messaging.ServiceBus;
using System.Text.Json;

namespace MVC.Business
{
    public class ServiceBusController
    {
        private readonly IConfiguration _configuration;
        private readonly ServiceBusClientOptions _serviceBusClientOptions;

        public ServiceBusController(IConfiguration configuration)
        {
            _configuration = configuration;
            _serviceBusClientOptions = new ServiceBusClientOptions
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
        }

        private async Task SendMessageAsync(string queueName, ServiceBusMessage message, int defer = 0)
        {
            var connectionString = _configuration.GetConnectionString("servicebus")
                ?? _configuration.GetConnectionString("messaging") ?? "";

            await using var serviceBusClient = new ServiceBusClient(connectionString, _serviceBusClientOptions);
            var sender = serviceBusClient.CreateSender(queueName);

            if (defer != 0)
            {
                var scheduleTime = DateTimeOffset.UtcNow.AddMinutes(5);
                await sender.ScheduleMessageAsync(message, scheduleTime);
            }
            else
                await sender.SendMessageAsync(message);
        }

        public async Task SendImageToResize(Guid imageName, Guid id)
        {
            var queueName = _configuration["ApplicationConfiguration:ImageQueueName"] ?? "image-resize";
            Console.WriteLine("Envoi d'un message pour ImageResize : " + DateTime.Now.ToString());
            var message = new ServiceBusMessage(JsonSerializer.Serialize(new Tuple<Guid, Guid>(imageName, id)));
            await SendMessageAsync(queueName, message);
        }

        public async Task SendContentTextToValidation(string text, Guid commentId, Guid postId)
        {
            var queueName = _configuration["ApplicationConfiguration:ContentQueueName"] ?? "content-validation";
            Console.WriteLine("Envoi d'un message pour Text Content Validation : " + DateTime.Now.ToString());
            var message = new ServiceBusMessage(JsonSerializer.Serialize(new ContentTypeValidation(ContentType.Text, text, commentId, postId)));
            await SendMessageAsync(queueName, message);
        }

        public async Task SendContentImageToValidation(Guid imageName, Guid commentId, Guid postId)
        {
            var queueName = _configuration["ApplicationConfiguration:ContentQueueName"] ?? "content-validation";
            Console.WriteLine("Envoi d'un message pour Image Content Validation : " + DateTime.Now.ToString());
            var message = new ServiceBusMessage(JsonSerializer.Serialize(new ContentTypeValidation(ContentType.Image, imageName.ToString(), commentId, postId)));
            await SendMessageAsync(queueName, message, 1);
        }
    }
}