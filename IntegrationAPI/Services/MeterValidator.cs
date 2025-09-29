using Npgsql;
using System.Threading.Tasks;

namespace IntegrationAPI.Services
{
    public class MeterValidator
    {
        private readonly string _connString;

        public MeterValidator(string connString)
        {
            _connString = connString;
        }

        // Check if meter exists in onboarded meters
        public async Task<bool> ExistsInMeterInfoAsync(string meterSerialNo)
        {
            await using var conn = new NpgsqlConnection(_connString);
            await conn.OpenAsync();

            var sql = "SELECT COUNT(*) FROM master.m_meterinfo WHERE meterserialno = @msn";
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("msn", meterSerialNo);

            var count = (long)await cmd.ExecuteScalarAsync();
            return count > 0;
        }

        // Check if meter exists in commands table
        public async Task<bool> ExistsInCommandAsync(string meterSerialNo)
        {
            await using var conn = new NpgsqlConnection(_connString);
            await conn.OpenAsync();

            var sql = "SELECT COUNT(*) FROM trans.t_command_ondemand WHERE meterserialno = @msn";
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("msn", meterSerialNo);

            var count = (long)await cmd.ExecuteScalarAsync();
            return count > 0;
        }
    }
}

