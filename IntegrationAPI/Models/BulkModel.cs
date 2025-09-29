using System;
using System.Collections.Generic;

namespace IntegrationAPI.Models
{
    public class Callback
    {
        public List<string> CallBackOn { get; set; }
        public string CallBackUrl { get; set; }
    }

    public class BulkCommandModel
    {
        /* JobSource: HES | MDM | WFM */
        public string JobSource { get; set; }
        public string JobName { get; set; }
        public string JobType { get; set; }
        public string Type { get; set; }
        public string Obiscode { get; set; }
        public DateTime TimeoutTime { get; set; }
        public Callback Callback { get; set; }

        // ✅ Change from List<string> to List<Meter>
        public List<Meter> Meters { get; set; }

        public List<FormattedValues>? FormattedValues { get; set; }
    }

    public class Meter
    {
        public string MeterSerialNo { get; set; }
        public string Ip { get; set; }
    }

    public class FormattedValues
    {
        public string FromDate { get; set; }
        public string ToDate { get; set; }
    }
}
