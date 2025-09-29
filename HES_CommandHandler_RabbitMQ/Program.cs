using HES_CommandHandler.Services;
using Npgsql;
using NpgsqlTypes;
using IntegrationAPI.Models;

class Program
{
    static async Task Main(string[] args)
    {
        var connString = "Host=localhost;Username=postgres;Password=965023;Database=HES";

        // Initialize services
        var rabbitMqService = new RabbitMQService();
        var pingService = new PingService(connString, rabbitMqService);

        // Example BulkCommandModel (fill in actual values)
        var bulkRequest = new BulkCommandModel
        {
            JobSource = "HES",
            JobName = "TestJob",
            JobType = "Read",
            Type = "ReadType",
            Obiscode = "1-0:1.8.0",
            TimeoutTime = DateTime.UtcNow.AddMinutes(5),
            Callback = new Callback { CallBackOn = new List<string> { "Success" }, CallBackUrl = "http://callback.url" },
            Meters = new List<Meter>(),  // Will be filled from DB
            FormattedValues = new List<FormattedValues>()
        };

        var ipList = new List<(string meterSerialNo, string ip)>();

        // Step 1: Fetch all meters + IPs from master.m_meterinfo
        await using (var conn = new NpgsqlConnection(connString))
        {
            await conn.OpenAsync();

            var sql = @"SELECT meterserialno, ipaddress FROM master.m_meterinfo WHERE isactive = true;";

            await using var cmd = new NpgsqlCommand(sql, conn);
            await using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                var msn = reader.GetString(0);
                var npgsqlInet = reader.GetFieldValue<NpgsqlInet>(1);
                var ip = npgsqlInet.Address.ToString();

                Console.WriteLine($"📌 Found meter {msn} with IP {ip}");
                ipList.Add((msn, ip));

                // Add meter serial to bulkRequest.Meters
  //              bulkRequest.Meters.Add(msn);
            }
        }

        if (!ipList.Any())
        {
            Console.WriteLine("⚠️ No active meters found in master.m_meterinfo.");
            return;
        }

        // Step 2: Ping each meter, save to DB & publish to RabbitMQ
        foreach (var (msn, ip) in ipList)
        {
            await pingService.PingAndSaveAsync(bulkRequest, msn, ip);
        }

        Console.WriteLine("✅ Finished pinging all meters and publishing results.");
    }
}