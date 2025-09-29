using System;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Npgsql;
using NpgsqlTypes;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using RabbitWorker.Models;

namespace RabbitWorker.Services
{
    public class RabbitMqPingWorker : BackgroundService
    {
        private readonly PingService _pingService;
        private readonly string _connString = "Host=localhost;Username=postgres;Password=965023;Database=HES";
        private readonly string _queueName = "ping_results";
        private IConnection _connection;
        private IModel _channel;

        public RabbitMqPingWorker(PingService pingService)
        {
            _pingService = pingService;
            ConnectToRabbit();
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
            _channel.QueueDeclare(_queueName, durable: true, exclusive: false, autoDelete: false);
        }

        protected override Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var consumer = new EventingBasicConsumer(_channel);
            consumer.Received += async (model, ea) =>
            {
                try
                {
                    var message = Encoding.UTF8.GetString(ea.Body.ToArray());
                    var meter = JsonSerializer.Deserialize<MeterMessage>(message);

                    if (meter == null || string.IsNullOrWhiteSpace(meter.MeterSerialNo))
                    {
                        _channel.BasicAck(ea.DeliveryTag, false);
                        return;
                    }

                    // Fetch IP if null
                    string ip = meter.Ip;
                    if (string.IsNullOrWhiteSpace(ip))
                    {
                        await using var conn = new NpgsqlConnection(_connString);
                        await conn.OpenAsync();
                        var sql = "SELECT ipaddress FROM master.m_meterinfo WHERE meterserialno=@msn";
                        await using var cmd = new NpgsqlCommand(sql, conn);
                        cmd.Parameters.AddWithValue("msn", meter.MeterSerialNo);
                        var result = await cmd.ExecuteScalarAsync();

                        if (result == null)
                        {
                            Console.WriteLine($"⚠️ Meter {meter.MeterSerialNo} not found in DB.");
                            _channel.BasicAck(ea.DeliveryTag, false);
                            return;
                        }

                        ip = result switch
                        {
                            NpgsqlInet inet => inet.Address.ToString(),
                            string ipStr => ipStr,
                            _ => throw new Exception("Unexpected IP type in DB")
                        };
                    }

                    // Ping
                    var (status, attempts) = await _pingService.PingAsync(ip);

                    // Update DB
                    await using var connUpdate = new NpgsqlConnection(_connString);
                    await connUpdate.OpenAsync();
                    var sqlUpdate = @"
UPDATE trans.t_command_ondemand
SET status=@status, attemptnumber=@attempts, response=@response, responsetimestamp=NOW()
WHERE meterserialno=@msn
ORDER BY entrytimestamp DESC
LIMIT 1";
                    await using var cmdUpdate = new NpgsqlCommand(sqlUpdate, connUpdate);
                    cmdUpdate.Parameters.AddWithValue("msn", meter.MeterSerialNo);
                    cmdUpdate.Parameters.AddWithValue("status", (short)(status ? 1 : 3));
                    cmdUpdate.Parameters.AddWithValue("attempts", (short)attempts);
                    cmdUpdate.Parameters.AddWithValue("response", status ? "Success" : "Failed");
                    int rows = await cmdUpdate.ExecuteNonQueryAsync();

                    Console.WriteLine($"📌 Meter {meter.MeterSerialNo} → {(status ? "Success ✅" : "Failed ❌")}, DB rows updated: {rows}");

                    _channel.BasicAck(ea.DeliveryTag, false);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"❌ Error processing meter: {ex.Message}");
                    _channel.BasicNack(ea.DeliveryTag, false, true);
                }
            };

            _channel.BasicConsume(queue: _queueName, autoAck: false, consumer: consumer);
            Console.WriteLine($"✅ RabbitMqPingWorker consuming queue {_queueName}");
            return Task.CompletedTask;
        }

        public override void Dispose()
        {
            _channel?.Close();
            _connection?.Close();
            base.Dispose();
        }
    }
}
