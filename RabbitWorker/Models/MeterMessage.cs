using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
namespace RabbitWorker.Models
{
    public class MeterMessage
    {
        public string MeterSerialNo { get; set; }
        public string Ip { get; set; } // optional, can be fetched from DB
    }
}
