
namespace HES_CommandHandler_RabbitMQ
{
    public class CommandMessage
    {
        public Guid RequestId { get; set; }
        public string MeterSerialNo { get; set; }
        public string ObisCode { get; set; }
        public string Operation { get; set; }
        public object Request { get; set; }
    }
}
