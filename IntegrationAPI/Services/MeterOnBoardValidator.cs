using System.Text.RegularExpressions;
using IntegrationAPI.Models;
using Npgsql;

namespace IntegrationAPI.Services
{
    public static class MeterOnboardValidator
    {
        public static async Task<(bool IsValid, string Error)> ValidateAsync(MeterOnboardRequest request, string connString)
        {
            if (request == null) return (false, "Request body is required.");

            // ✅ MeterSerialNo (required, alphanumeric only)
            if (string.IsNullOrWhiteSpace(request.MeterSerialNo))
                return (false, "MeterSerialNo is required.");

            if (!Regex.IsMatch(request.MeterSerialNo, @"^[a-zA-Z0-9]+$"))
                return (false, "MeterSerialNo must contain only letters and numbers.");

            // ✅ Check for duplicates in DB
            await using (var conn = new NpgsqlConnection(connString))
            {
                await conn.OpenAsync();
                var sql = "SELECT COUNT(*) FROM master.m_meterinfo WHERE meterserialno = @msn";
                await using var cmd = new NpgsqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("msn", request.MeterSerialNo);
                var count = (long)await cmd.ExecuteScalarAsync();
                if (count > 0)
                    return (false, $"MeterSerialNo '{request.MeterSerialNo}' already exists.");
            }

            // ✅ Manufacturer (required)
            if (string.IsNullOrWhiteSpace(request.Manufacturer))
                return (false, "Manufacturer is required.");

            // ✅ MeterCategory (required, must be D1–D4)
            if (string.IsNullOrWhiteSpace(request.MeterCategory))
                return (false, "MeterCategory is required.");

            var allowedCategories = new[] { "D1", "D2", "D3", "D4" };
            if (!allowedCategories.Contains(request.MeterCategory))
                return (false, $"MeterCategory must be one of: {string.Join(", ", allowedCategories)}");

            // ✅ IpAddress (optional but must be valid if present)
            if (!string.IsNullOrWhiteSpace(request.IpAddress) &&
                !System.Net.IPAddress.TryParse(request.IpAddress, out _))
                return (false, $"IpAddress '{request.IpAddress}' is not valid.");

            // ✅ PortNumber (optional but must be int if present)
            if (request.PortNumber != null && !int.TryParse(request.PortNumber, out _))
                return (false, $"PortNumber '{request.PortNumber}' is not valid.");

            return (true, null); // ✅ Passed all checks
        }
    }
}
