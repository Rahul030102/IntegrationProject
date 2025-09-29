using System;
using System.Text;
using System.Text.Json;
using RabbitMQ.Client;

namespace HES_CommandHandler.Services
{
    public class RabbitMQService
    {
        private readonly string _hostName;
        private readonly string _queueName;
        private readonly string _userName;
        private readonly string _password;

        public RabbitMQService()
        {
            _hostName = "localhost"; // or from config
            _queueName = "ping_results";
            _userName = "guest";
            _password = "guest";
        }

        public void PublishPingResult(string meterSerialNo, string ip, short status, short attempts, Guid requestId)
        {
            var factory = new ConnectionFactory()
            {
                HostName = _hostName,
                UserName = _userName,
                Password = _password
            };

            using var connection = factory.CreateConnection();
            using var channel = connection.CreateModel();

            channel.QueueDeclare(queue: _queueName,
                                 durable: true,
                                 exclusive: false,
                                 autoDelete: false,
                                 arguments: null);

            var message = new
            {
                RequestId = requestId,
                MeterSerialNo = meterSerialNo,
                IpAddress = ip,
                Status = status,
                Attempts = attempts,
                Timestamp = DateTime.UtcNow
            };

            var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));

            channel.BasicPublish(exchange: "",
                                 routingKey: _queueName,
                                 basicProperties: null,
                                 body: body);

            Console.WriteLine($"✅ Published ping result to RabbitMQ for {meterSerialNo} ({ip})");
        }
    }
}