using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Npgsql;
using NpgsqlTypes;
using RabbitWorker.Services;

namespace RabbitWorker.Services
{
    public class RabbitWorkerService : BackgroundService
    {
        private readonly PingService _pingService;
        private readonly string _connString = "Host=localhost;Username=postgres;Password=965023;Database=HES";

        public RabbitWorkerService(PingService pingService)
        {
            _pingService = pingService;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await using var conn = new NpgsqlConnection(_connString);
                    await conn.OpenAsync(stoppingToken);

                    var sql = "SELECT meterserialno, ipaddress FROM master.m_meterinfo WHERE isactive = true";
                    await using var cmd = new NpgsqlCommand(sql, conn);
                    await using var reader = await cmd.ExecuteReaderAsync(stoppingToken);

                    while (await reader.ReadAsync(stoppingToken))
                    {
                        var msn = reader.GetString(0);
                        var ip = reader.IsDBNull(1) ? null : reader.GetFieldValue<NpgsqlInet>(1).Address.ToString();

                        if (string.IsNullOrWhiteSpace(ip))
                        {
                            Console.WriteLine($"⚠️ Meter {msn} has no IP, skipping.");
                            continue;
                        }

                        Console.WriteLine($"📌 Pinging meter {msn}, IP {ip}");

                        var (status, attempts) = await _pingService.PingAsync(ip);

                        // Update DB with latest row for this meter
                        await using var connUpdate = new NpgsqlConnection(_connString);
                        await connUpdate.OpenAsync(stoppingToken);

                        var sqlUpdate = @"
UPDATE trans.t_command_ondemand t
SET status=@status,
    attemptnumber=@attempts,
    response=@response,
    responsetimestamp=NOW()
WHERE id = (
    SELECT id
    FROM trans.t_command_ondemand
    WHERE meterserialno=@msn
    ORDER BY entrytimestamp DESC
    LIMIT 1
);";

                        await using var cmdUpdate = new NpgsqlCommand(sqlUpdate, connUpdate);
                        cmdUpdate.Parameters.AddWithValue("msn", msn);
                        cmdUpdate.Parameters.AddWithValue("status", (short)(status ? 1 : 3));
                        cmdUpdate.Parameters.AddWithValue("attempts", (short)attempts);
                        cmdUpdate.Parameters.AddWithValue("response", status ? "Success" : "Failed");

                        int rows = await cmdUpdate.ExecuteNonQueryAsync();

                        Console.WriteLine($"📌 Meter {msn} → {(status ? "Success ✅" : "Failed ❌")}, DB rows updated: {rows}");
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"❌ Error in worker loop: {ex.Message}");
                }

                // Delay before next poll (adjust as needed)
                await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
            }
        }
    }
}
