using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Npgsql;
using IntegrationAPI.Models;
using HES_CommandHandler.Services;

namespace HES_CommandHandler.Services.Workers
{
    public class MeterProcessingWorker : BackgroundService
    {
        private readonly PingService _pingService;
        private readonly RabbitMQService _rabbitMq;
        private readonly string _connString = "Host=localhost;Username=postgres;Password=965023;Database=HES";
        private readonly int _pollIntervalSeconds = 5;

        public MeterProcessingWorker(PingService pingService, RabbitMQService rabbitMq)
        {
            _pingService = pingService;
            _rabbitMq = rabbitMq;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            Console.WriteLine("🚀 MeterProcessingWorker started.");

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    var newMeters = await FetchNewMetersAsync();

                    foreach (var meter in newMeters)
                    {
                        // Ensure BulkRequest is not null
                        if (meter.BulkRequest == null)
                        {
                            meter.BulkRequest = new BulkCommandModel
                            {
                                JobSource = "HES",
                                JobName = "AutoPing",
                                JobType = "Read",
                                Type = "Ping",
                                Obiscode = "1-0:1.8.0",
                                TimeoutTime = DateTime.UtcNow.AddMinutes(5),
                                Callback = new Callback { CallBackOn = new List<string> { "Success", "Fail" } },
     //                           Meters = new List<Meter> { meter.MeterSerialNo },
                                FormattedValues = new List<FormattedValues>()
                            };
                        }

                        // Optional: publish to RabbitMQ if needed
                        //_rabbitMq.PublishMeterJob(meter.BulkRequest, meter.MeterSerialNo, meter.Ip);

                        // Ping and update DB
                        await _pingService.PingAndSaveAsync(meter.BulkRequest, meter.MeterSerialNo, meter.Ip);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"❌ Error in MeterProcessingWorker: {ex.Message}");
                }

                await Task.Delay(TimeSpan.FromSeconds(_pollIntervalSeconds), stoppingToken);
            }
        }

        private async Task<List<MeterJob>> FetchNewMetersAsync()
        {
            var result = new List<MeterJob>();

            await using var conn = new NpgsqlConnection(_connString);
            await conn.OpenAsync();

            // Fetch jobs and IPs only from m_meterinfo
            var sql = @"
SELECT c.request::json, c.meterserialno, m.ipaddress::text AS ipaddress
FROM trans.t_command_ondemand c
JOIN master.m_meterinfo m ON c.meterserialno = m.meterserialno
WHERE c.status = 0 OR c.response IS NULL
ORDER BY c.entrytimestamp ASC
LIMIT 50;
";

            await using var cmd = new NpgsqlCommand(sql, conn);
            await using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                var requestJson = reader.IsDBNull(0) ? null : reader.GetString(0);
                BulkCommandModel bulkRequest = null;

                if (!string.IsNullOrEmpty(requestJson))
                {
                    bulkRequest = JsonSerializer.Deserialize<BulkCommandModel>(requestJson);
                }

                var msn = reader.GetString(1);
                var ipString = reader.IsDBNull(2) ? null : reader.GetString(2);

                if (string.IsNullOrWhiteSpace(ipString))
                {
                    Console.WriteLine($"⚠️ Meter {msn} has no IP, skipping.");
                    continue;
                }

                result.Add(new MeterJob
                {
                    BulkRequest = bulkRequest,
                    MeterSerialNo = msn,
                    Ip = ipString
                });
            }

            return result;
        }



    }

    public class MeterJob
    {
        public BulkCommandModel BulkRequest { get; set; }
        public string MeterSerialNo { get; set; }
        public string Ip { get; set; }
    }
}
