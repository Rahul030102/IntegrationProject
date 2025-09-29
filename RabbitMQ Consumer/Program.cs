using System;
using System.Text;
using System.Text.Json;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using IntegrationAPI.Models;
using RabbitMQ_Consumer.Services;

class Program
{
    static async Task Main()
    {
        var connString = "Host=localhost;Port=5432;Database=HES;Username=postgres;Password=965023";
        var repo = new MeterRepository(connString);
        var pingService = new PingService(repo);

        var factory = new ConnectionFactory()
        {
            HostName = "localhost",
            UserName = "guest",
            Password = "guest"
        };

        using var connection = factory.CreateConnection();
        using var channel = connection.CreateModel();

        channel.QueueDeclare(
            queue: "hes_commands",
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null
        );

        Console.WriteLine(" [*] Waiting for messages...");

        var consumer = new EventingBasicConsumer(channel);
        consumer.Received += async (model, ea) =>
        {
            var body = ea.Body.ToArray();
            var jsonMessage = Encoding.UTF8.GetString(body);

            BulkCommandModel bulkCommand = null;

            try
            {
                bulkCommand = JsonSerializer.Deserialize<BulkCommandModel>(jsonMessage);
            }
            catch (JsonException)
            {
                var temp = JsonSerializer.Deserialize<TempBulkCommand>(jsonMessage);
                bulkCommand = new BulkCommandModel
                {
                    JobSource = temp.JobSource,
                    JobName = temp.JobName,
                    JobType = temp.JobType,
                    Type = temp.Type,
                    Obiscode = temp.Obiscode,
                    TimeoutTime = temp.TimeoutTime,
                    Callback = temp.Callback,
                    FormattedValues = temp.FormattedValues,
                    Meters = temp.Meters?.Select(msn => new Meter { MeterSerialNo = msn, Ip = "" }).ToList()
                };
            }

            Console.WriteLine($" [x] Received command '{bulkCommand.JobName}' with {bulkCommand.Meters.Count} meters");

            foreach (var meter in bulkCommand.Meters)
            {
                var ip = await repo.GetIpByMeterSerialAsync(meter.MeterSerialNo);

                // Insert a new row for this meter
                var requestId = await repo.InsertCommandAsync(bulkCommand, meter.MeterSerialNo);

                if (string.IsNullOrEmpty(ip))
                {
                    Console.WriteLine($"    ⚠️ No IP found for meter {meter.MeterSerialNo}");
                    await repo.UpdateStatusAsync(requestId, meter.MeterSerialNo, false, 0);
                    continue;
                }

                bool success = false;
                int attempts = 0;

                // Ping up to 3 times
                for (int i = 1; i <= 3; i++)
                {
                    attempts = i;
                    success = await pingService.PingAsync(ip);
                    if (success) break;
                }

                // Update the row we just inserted
                await repo.UpdateStatusAsync(requestId, meter.MeterSerialNo, success, attempts);

                Console.WriteLine($"    [{meter.MeterSerialNo}] IP={ip} -> {(success ? "✅ SUCCESS" : "❌ FAILED")} after {attempts} attempts");
            }
        };

        channel.BasicConsume(queue: "hes_commands",
                             autoAck: true,
                             consumer: consumer);

        Console.WriteLine(" Press [enter] to exit.");
        Console.ReadLine();
    }
}

// Temporary class for string-array Meters
public class TempBulkCommand
{
    public string JobSource { get; set; }
    public string JobName { get; set; }
    public string JobType { get; set; }
    public string Type { get; set; }
    public string Obiscode { get; set; }
    public DateTime TimeoutTime { get; set; }
    public Callback Callback { get; set; }
    public List<string> Meters { get; set; }
    public List<FormattedValues> FormattedValues { get; set; }
}
