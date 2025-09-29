using Microsoft.AspNetCore.Mvc;
using Npgsql;
using RabbitMQ.Client;
using System.Text;
using System.Text.Json;
using IntegrationAPI.Models;
using IntegrationAPI.Services; // validators

[ApiController]
[Route("API/[controller]")]
public class CommandController : ControllerBase
{
    private readonly IConfiguration _config;

    public CommandController(IConfiguration config)
    {
        _config = config;
    }

    [HttpPost]
    public async Task<IActionResult> SendCommand([FromBody] BulkCommandModel request)
    {
        if (request == null)
            return BadRequest("Request body is required.");

        var connString = _config.GetConnectionString("HesDb");

        // Validate OBIS code & operation
        var obisValidation = ObisValidator.Validate(request.Obiscode, request.JobType);
        if (!obisValidation.IsValid)
            return BadRequest(obisValidation.Error);

        if (request.Meters == null || request.Meters.Count == 0)
            return BadRequest("At least one meter must be provided.");

        // Generate requestId in C#
        Guid requestId = Guid.NewGuid();

        await using (var conn = new NpgsqlConnection(connString))
        {
            await conn.OpenAsync();

            foreach (var meter in request.Meters)
            {
                // Validate meter exists
                var validator = new MeterValidator(connString);
                bool existsInMeterInfo = await validator.ExistsInMeterInfoAsync(meter.MeterSerialNo);
                bool existsInCommand = await validator.ExistsInCommandAsync(meter.MeterSerialNo);

                if (!existsInMeterInfo && !existsInCommand)
                    return BadRequest($"Meter '{meter.MeterSerialNo}' does not exist in the system.");

                // Optional: skip duplicate meters (avoid unique constraint error)
                var checkSql = "SELECT COUNT(1) FROM trans.t_command_ondemand WHERE meterserialno = @msn";
                await using (var checkCmd = new NpgsqlCommand(checkSql, conn))
                {
                    checkCmd.Parameters.AddWithValue("msn", meter.MeterSerialNo);
                    var exists = (long)await checkCmd.ExecuteScalarAsync() > 0;
                    if (exists)
                        continue; // skip duplicate meter
                }

                var sql = @"INSERT INTO trans.t_command_ondemand 
                            (requestid, meterserialno, obiscode, operation, request, status, attemptnumber, entrytimestamp) 
                            VALUES (@id, @msn, @obis, @op, @req::json, 0, 0, now());";

                await using var cmd = new NpgsqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("id", requestId);
                cmd.Parameters.AddWithValue("msn", meter.MeterSerialNo);
                cmd.Parameters.AddWithValue("obis", request.Obiscode);
                cmd.Parameters.AddWithValue("op", request.JobType);
                cmd.Parameters.AddWithValue("req", JsonSerializer.Serialize(request));

                await cmd.ExecuteNonQueryAsync();
            }
        }

        // Publish full request to RabbitMQ
        var factory = new ConnectionFactory()
        {
            HostName = _config["RabbitMQ:Host"],
            UserName = _config["RabbitMQ:UserName"], // ✅ fixed key
            Password = _config["RabbitMQ:Password"]
        };

        using var connection = factory.CreateConnection();
        using var channel = connection.CreateModel();

        channel.QueueDeclare(
            queue: _config["RabbitMQ:Queue"],
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null
        );

        var message = new
        {
            RequestId = requestId,
            request.JobSource,
            request.JobName,
            request.JobType,
            request.Obiscode,
            request.Meters,
            request.Callback,
            request.FormattedValues
        };

        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));

        channel.BasicPublish(
            exchange: "",
            routingKey: _config["RabbitMQ:Queue"],
            basicProperties: null,
            body: body
        );

        return Ok(new { status = "success", requestId });
    }
}
