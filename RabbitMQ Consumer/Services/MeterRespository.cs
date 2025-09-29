using IntegrationAPI.Models;
using Npgsql;
using System;
using System.Text.Json;

using System.Threading.Tasks;

namespace RabbitMQ_Consumer.Services
{
    public class MeterRepository
    {
        private readonly string _connectionString;

        public MeterRepository(string connectionString)
        {
            _connectionString = connectionString;
        }

        // Get IP from meter info table
        public async Task<string> GetIpByMeterSerialAsync(string meterSerialNo)
        {
            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();

            var cmd = new NpgsqlCommand(
                "SELECT ipaddress FROM master.m_meterinfo WHERE meterserialno = @msn LIMIT 1", conn);
            cmd.Parameters.AddWithValue("msn", meterSerialNo);

            var result = await cmd.ExecuteScalarAsync();
            return result?.ToString();
        }

        // Fetch latest requestId for a meter
        public async Task<Guid?> GetLatestRequestIdAsync(string meterSerialNo)
        {
            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();

            var cmd = new NpgsqlCommand(
                @"SELECT requestid 
                  FROM trans.t_command_ondemand
                  WHERE meterserialno = @msn
                  ORDER BY entrytimestamp DESC
                  LIMIT 1", conn);
            cmd.Parameters.AddWithValue("msn", meterSerialNo);

            var result = await cmd.ExecuteScalarAsync();
            return result == null ? null : (Guid)result;
        }

        // Update command status by requestId
        public async Task UpdateStatusAsync(Guid requestId, string meterSerialNo, bool success, int attemptNumber)
        {
            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();

            var cmd = new NpgsqlCommand(
                @"UPDATE trans.t_command_ondemand
                  SET status = @status,
                      attemptnumber = @attempts,
                      response = @response,
                      responsetimestamp = now()
                  WHERE requestid = @requestId", conn);

            cmd.Parameters.AddWithValue("status", success ? 1 : -1);
            cmd.Parameters.AddWithValue("attempts", attemptNumber);
            cmd.Parameters.AddWithValue("response", success ? "SUCCESS" : "FAILED");
            cmd.Parameters.AddWithValue("requestId", requestId);

            await cmd.ExecuteNonQueryAsync();
        }

        public async Task<Guid> InsertCommandAsync(BulkCommandModel command, string meterSerialNo)
        {
            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();

            Guid requestId = Guid.NewGuid();

            var cmd = new NpgsqlCommand(
                @"INSERT INTO trans.t_command_ondemand
          (requestid, meterserialno, obiscode, operation, request, status, attemptnumber, entrytimestamp)
          VALUES (@requestId, @msn, @obis, @op, @req::json, 0, 0, now())", conn);

            cmd.Parameters.AddWithValue("requestId", requestId);
            cmd.Parameters.AddWithValue("msn", meterSerialNo);
            cmd.Parameters.AddWithValue("obis", command.Obiscode);
            cmd.Parameters.AddWithValue("op", command.JobType);
            cmd.Parameters.AddWithValue("req", JsonSerializer.Serialize(command));

            await cmd.ExecuteNonQueryAsync();

            return requestId;
        }

    }
}
