using Microsoft.AspNetCore.Mvc;
using IntegrationAPI.Models;
using IntegrationAPI.Services;
using RabbitMQ.Client;
using System.Text;
using System.Text.Json;

[ApiController]
[Route("API/[controller]")]
public class BulkCommandController : ControllerBase
{
    private readonly IConfiguration _config;

    public BulkCommandController(IConfiguration config)
    {
        _config = config;
    }

    [HttpPost]
    public async Task<IActionResult> PostBulkCommand([FromBody] BulkCommandModel model)
    {
        if (model == null || model.Meters == null || !model.Meters.Any())
            return BadRequest("Meters list is required.");

        var connString = _config.GetConnectionString("HesDb");
        var handler = new BulkCommandHandler(connString);

        // 1️⃣ Save all meters to DB
        var requestIds = await handler.SaveBulkCommandAsync(model);

        // 2️⃣ Optional: publish each command to RabbitMQ
        var factory = new ConnectionFactory()
        {
            HostName = _config["RabbitMQ:Host"]
        };

        using var connection = factory.CreateConnection();
        using var channel = connection.CreateModel();
        channel.QueueDeclare(queue: _config["RabbitMQ:Queue"], durable: true, exclusive: false, autoDelete: false);

        foreach (var rid in requestIds)
        {
            var message = new
            {
                RequestId = rid,
                model.Meters,
                model.Obiscode,
                model.Type,
                model.JobName,
                model.Callback
            };

            var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));
            channel.BasicPublish(exchange: "", routingKey: _config["RabbitMQ:Queue"], basicProperties: null, body: body);
        }

        return Ok(new { status = "success", requestIds });
    }
}

