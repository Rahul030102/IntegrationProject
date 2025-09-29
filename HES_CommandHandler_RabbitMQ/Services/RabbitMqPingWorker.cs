using System;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Npgsql;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace HES_CommandHandler.Services.Workers
{
    public class RabbitMqPingWorker : BackgroundService
    {
        private readonly PingService _pingService;
        private readonly string _connString = "Host=localhost;Username=postgres;Password=965023;Database=HES";
        private IConnection _connection;
        private IModel _channel;
        private readonly string _queueName = "ping_results";

        public RabbitMqPingWorker(PingService pingService)
        {
            _pingService = pingService;
        }

        protected override Task ExecuteAsync(CancellationToken stoppingToken)
        {
            ConnectToRabbit();

            var consumer = new EventingBasicConsumer(_channel);
            consumer.Received += async (model, ea) =>
            {
                try
                {
                    var body = ea.Body.ToArray();
                    var message = Encoding.UTF8.GetString(body);
                    var meterData = JsonSerializer.Deserialize<MeterMessageMinimal>(message);

                    if (meterData == null || string.IsNullOrWhiteSpace(meterData.MeterSerialNo))
                    {
                        Console.WriteLine("⚠️ Invalid message, skipping.");
                        _channel.BasicAck(ea.DeliveryTag, false);
                        return;
                    }

                    // Fetch IP from DB
                    string ip;
                    await using (var conn = new NpgsqlConnection(_connString))
                    {
                        await conn.OpenAsync();
                        var sql = "SELECT ipaddress FROM master.m_meterinfo WHERE meterserialno=@msn";
                        await using var cmd = new NpgsqlCommand(sql, conn);
                        cmd.Parameters.AddWithValue("msn", meterData.MeterSerialNo);

                        var result = await cmd.ExecuteScalarAsync();
                        if (result == null)
                        {
                            Console.WriteLine($"⚠️ Meter {meterData.MeterSerialNo} not found, skipping.");
                            _channel.BasicAck(ea.DeliveryTag, false);
                            return;
                        }

                        ip = result switch
                        {
                            System.Net.IPAddress ipAddr => ipAddr.ToString(),
                            string ipStr => ipStr,
                            _ => throw new Exception("Unexpected IP type")
                        };
                    }

                    // Ping and save result
                    await _pingService.PingAndSaveAsync(null, meterData.MeterSerialNo, ip);

                    _channel.BasicAck(ea.DeliveryTag, false);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"❌ Error processing meter: {ex.Message}");
                    _channel.BasicNack(ea.DeliveryTag, false, true);
                }
            };

            _channel.BasicConsume(queue: _queueName, autoAck: false, consumer: consumer);
            return Task.CompletedTask;
        }

        private void ConnectToRabbit()
        {
            var factory = new ConnectionFactory
            {
                HostName = "localhost",
                AutomaticRecoveryEnabled = true,
                NetworkRecoveryInterval = TimeSpan.FromSeconds(10)
            };

            _connection = factory.CreateConnection();
            _channel = _connection.CreateModel();
            _channel.QueueDeclare(
                queue: _queueName,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null
            );
        }

        public override void Dispose()
        {
            if (_channel?.IsOpen == true) _channel.Close();
            if (_connection?.IsOpen == true) _connection.Close();
            base.Dispose();
        }
    }

    public class MeterMessageMinimal
    {
        public string MeterSerialNo { get; set; }
    }
}
