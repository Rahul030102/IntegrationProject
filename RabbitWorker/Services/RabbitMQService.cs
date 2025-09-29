using System;
using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitWorker.Models;

namespace RabbitWorker.Services
{
    public class RabbitMQService
    {
        private readonly IConnection _connection;
        private readonly IModel _channel;
        private readonly string _queueName = "ping_results";

        public RabbitMQService(string host = "localhost")
        {
            var factory = new ConnectionFactory
            {
                HostName = host,
                AutomaticRecoveryEnabled = true,
                NetworkRecoveryInterval = TimeSpan.FromSeconds(10)
            };
            _connection = factory.CreateConnection();
            _channel = _connection.CreateModel();
            _channel.QueueDeclare(_queueName, durable: true, exclusive: false, autoDelete: false);
        }

        public void PublishMeter(MeterMessage meter)
        {
            var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(meter));
            _channel.BasicPublish("", _queueName, null, body);
            Console.WriteLine($"📤 Published meter {meter.MeterSerialNo} to RabbitMQ");
        }
    }
}
