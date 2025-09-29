using IntegrationAPI.Models;
using Npgsql;
using System;
using System.Collections.Generic;
using System.Net.NetworkInformation;
using System.Text.Json;
using System.Threading.Tasks;

namespace HES_CommandHandler.Services
{
    public class PingService
    {
        private readonly string _connString;
        private readonly RabbitMQService _rabbitMq;

        public PingService(string connString, RabbitMQService rabbitMq)
        {
            _connString = connString;
            _rabbitMq = rabbitMq;
        }

        /// <summary>
        /// Ping an IP up to maxAttempts times
        /// </summary>
        private async Task<(int status, int attemptsUsed)> PingWithAttemptsAsync(string ip, int maxAttempts = 3, int timeoutMs = 2000)
        {
            for (int attempt = 1; attempt <= maxAttempts; attempt++)
            {
                try
                {
                    using var ping = new Ping();
                    var reply = await ping.SendPingAsync(ip, timeoutMs);
                    if (reply.Status == IPStatus.Success)
                        return (1, attempt); // success
                }
                catch
                {
                    // ignore exceptions, continue retrying
                }
            }
            return (0, maxAttempts); // unreachable
        }

        /// <summary>
        /// Ping a meter, update DB, and publish to RabbitMQ
        /// </summary>
        public async Task PingAndSaveAsync(BulkCommandModel bulkRequest, string meterSerialNo, string ip)
        {
            var (status, attemptsUsed) = await PingWithAttemptsAsync(ip, 3);
            short statusValue = (short)(status == 1 ? 1 : 3);

            Console.WriteLine($"IP {ip} → {(status == 1 ? "Reachable ✅" : "Unreachable ❌")} (Attempts: {attemptsUsed})");

            await using var conn = new NpgsqlConnection(_connString);
            await conn.OpenAsync();

            // Generate requestId in C#
            var requestId = Guid.NewGuid();

            var sql = @"
INSERT INTO trans.t_command_ondemand
    (requestid, meterserialno, obiscode, operation, request, status, attemptnumber, entrytimestamp)
VALUES
    (@requestId, @msn, @obis, @op, @req::json, @status, @attempts, NOW())
ON CONFLICT (meterserialno)
DO UPDATE SET
    status = EXCLUDED.status,
    attemptnumber = EXCLUDED.attemptnumber,
    responsetimestamp = NOW()
RETURNING requestid;";

            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("requestId", requestId);
            cmd.Parameters.AddWithValue("msn", meterSerialNo);
            cmd.Parameters.AddWithValue("obis", bulkRequest.Obiscode ?? string.Empty);
            cmd.Parameters.AddWithValue("op", bulkRequest.Type ?? string.Empty);
            cmd.Parameters.AddWithValue("req", JsonSerializer.Serialize(bulkRequest));
            cmd.Parameters.AddWithValue("status", statusValue);
            cmd.Parameters.AddWithValue("attempts", (short)attemptsUsed);

            var returnedId = (Guid)await cmd.ExecuteScalarAsync();

            // Publish to RabbitMQ
            _rabbitMq.PublishPingResult(meterSerialNo, ip, statusValue, (short)attemptsUsed, returnedId);
        }

        /// <summary>
        /// Ping multiple meters
        /// </summary>
        public async Task PingAllMetersAsync(List<(BulkCommandModel bulkRequest, string meterSerialNo, string ip)> meters)
        {
            foreach (var (bulkRequest, msn, ip) in meters)
            {
                await PingAndSaveAsync(bulkRequest, msn, ip);
            }
        }
    }
}