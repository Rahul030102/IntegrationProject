using IntegrationAPI.Models;
using System.Collections.Generic;

public class BulkPingStarter
{
    public BulkCommandModel BulkRequest { get; private set; }

    public BulkPingStarter()
    {
        BulkRequest = new BulkCommandModel
        {
            JobSource = "HES",
            JobName = "PingJob",
            JobType = "Ping",
            Type = "OnDemand",
            Obiscode = "1-0:1.8.0",
            TimeoutTime = DateTime.UtcNow.AddMinutes(10),
            Callback = new Callback
            {
                CallBackOn = new List<string> { "Success", "Failure" },
                CallBackUrl = "http://localhost:5000/callback"
            },
            Meters = new List<Meter>(),           // ✅ Initialize list
            FormattedValues = new List<FormattedValues>()
        };
    }

    public void AddMeter(string meterSerialNo, string ip)
    {
        // ✅ Wrap meter info in Meter object
        BulkRequest.Meters.Add(new Meter
        {
            MeterSerialNo = meterSerialNo,
  //          IP = ip
        });
    }

    public void AddFormattedValue(string fromDate, string toDate)
    {
        BulkRequest.FormattedValues.Add(new FormattedValues
        {
            FromDate = fromDate,
            ToDate = toDate
        });
    }
}
