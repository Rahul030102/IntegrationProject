using Npgsql;
using System.Text.Json;
using IntegrationAPI.Models;

namespace IntegrationAPI.Services
{
    public class BulkCommandHandler
    {
        private readonly string _connString;

        public BulkCommandHandler(string connString)
        {
            _connString = connString;
        }

        public async Task<List<Guid>> SaveBulkCommandAsync(BulkCommandModel model)
        {
            var requestIds = new List<Guid>();

            await using var conn = new NpgsqlConnection(_connString);
            await conn.OpenAsync();

            foreach (var meter in model.Meters)
            {
                // 1️⃣ Generate requestId in C#
                var requestId = Guid.NewGuid();

                var sql = @"INSERT INTO trans.t_command_ondemand 
                            (requestid, meterserialno, obiscode, operation, request) 
                            VALUES (@rid, @msn, @obis, @op, @req::json);";

                await using var cmd = new NpgsqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("rid", requestId);
                cmd.Parameters.AddWithValue("msn", meter);
                cmd.Parameters.AddWithValue("obis", model.Obiscode ?? string.Empty);
                cmd.Parameters.AddWithValue("op", model.Type ?? string.Empty);
                cmd.Parameters.AddWithValue("req", JsonSerializer.Serialize(model));

                await cmd.ExecuteNonQueryAsync();
                requestIds.Add(requestId);
            }

            return requestIds;
        }
    }
}
