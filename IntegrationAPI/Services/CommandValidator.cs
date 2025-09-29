using IntegrationAPI.Models;

namespace IntegrationAPI.Services
{
    public static class BulkCommandValidator
    {
        public static (bool IsValid, string Error) Validate(BulkCommandModel request)
        {
            if (request == null)
                return (false, "Request body is required.");

            if (string.IsNullOrWhiteSpace(request.JobSource))
                return (false, "JobSource is required.");

            if (string.IsNullOrWhiteSpace(request.JobName))
                return (false, "JobName is required.");

            if (string.IsNullOrWhiteSpace(request.JobType))
                return (false, "JobType is required.");

            if (string.IsNullOrWhiteSpace(request.Obiscode))
                return (false, "Obiscode is required.");

            if (request.Meters == null || request.Meters.Count == 0)
                return (false, "At least one meter must be provided.");

            foreach (var meter in request.Meters)
            {
                if (string.IsNullOrWhiteSpace(meter.MeterSerialNo))
                    return (false, "MeterSerialNo is required for each meter.");

                if (string.IsNullOrWhiteSpace(meter.Ip))
                    return (false, $"IP address is required for meter {meter.MeterSerialNo ?? "UNKNOWN"}.");
            }

            return (true, null);
        }
    }
}
