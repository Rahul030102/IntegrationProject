using IntegrationAPI.Models;
using IntegrationAPI.Services;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using System.Net;

[ApiController]
[Route("API/[controller]")]
public class MeterController : ControllerBase
{
    private readonly IConfiguration _config;

    public MeterController(IConfiguration config)
    {
        _config = config;
    }

    [HttpPost("Onboard")]
    public async Task<IActionResult> OnboardMeter([FromBody] MeterOnboardRequest request)
    {
        var connString = _config.GetConnectionString("HesDb");

        // ✅ Validate meter request including duplicates
        var validation = await MeterOnboardValidator.ValidateAsync(request, connString);
        if (!validation.IsValid)
            return BadRequest(validation.Error);

        await using var conn = new NpgsqlConnection(connString);
        await conn.OpenAsync();

        // Step 1: Insert the meter into master.m_meterinfo
        var insertSql = @"
            INSERT INTO master.m_meterinfo
                (manufacturer, meterserialno, metercategory, systemtitle, ipaddress, portnumber)
            VALUES (@manufacturer, @msn, @category, @systemtitle, @ip, @port);";

        await using (var cmd = new NpgsqlCommand(insertSql, conn))
        {
            cmd.Parameters.AddWithValue("manufacturer", request.Manufacturer);
            cmd.Parameters.AddWithValue("msn", request.MeterSerialNo);
            cmd.Parameters.AddWithValue("category", request.MeterCategory);
            cmd.Parameters.AddWithValue("systemtitle", request.SystemTitle);
            cmd.Parameters.AddWithValue("ip", IPAddress.Parse(request.IpAddress));
            cmd.Parameters.AddWithValue("port", string.IsNullOrWhiteSpace(request.PortNumber) ? DBNull.Value : (object)request.PortNumber);

            await cmd.ExecuteNonQueryAsync();
        }

        // Step 2: Map OBIS code and operation dynamically
        string obis = request.MeterCategory switch
        {
            "D1" => "1.2.1.2.1",
            "D2" => "2.11.11",
            "D3" => "3.1.2.1",
            "D4" => "1.2.1.2.1",  // Default mapping
            _ => "1.2.1.2.1"
        };

        string operation = obis switch
        {
            "1.2.1.2.1" => "get",
            "2.11.11" => "post",
            "3.1.2.1" => "ping",
            _ => "get"
        };

        // Step 3: Update all pending commands in trans.t_command_ondemand
        var updateSql = @"
            UPDATE trans.t_command_ondemand
            SET obiscode = @obis,
                operation = @operation
            WHERE meterserialno = @msn
              AND status = 0;"; // Only pending commands

        await using (var updateCmd = new NpgsqlCommand(updateSql, conn))
        {
            updateCmd.Parameters.AddWithValue("msn", request.MeterSerialNo);
            updateCmd.Parameters.AddWithValue("obis", obis);
            updateCmd.Parameters.AddWithValue("operation", operation);

            var rowsUpdated = await updateCmd.ExecuteNonQueryAsync();
            Console.WriteLine($"Updated OBIS & operation for {rowsUpdated} pending commands.");
        }

        return Ok(new { status = "success", message = "Meter onboarded successfully.", obis, operation });
    }
}
