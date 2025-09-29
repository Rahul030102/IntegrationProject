namespace IntegrationAPI.Models
{
    public class MeterOnboardRequest
    {
        public string Manufacturer { get; set; }
        public string MeterSerialNo { get; set; }
        public string MeterCategory { get; set; }
        public string SystemTitle { get; set; }
        public string IpAddress { get; set; }
        public string? PortNumber { get; set; }
    }
}
