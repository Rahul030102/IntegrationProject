using System.Net.NetworkInformation;
using System.Threading.Tasks;

namespace RabbitMQ_Consumer.Services
{
    public class PingService
    {
        private readonly MeterRepository _repository;

        public PingService(MeterRepository repository)
        {
            _repository = repository;
        }

        public async Task<bool> PingAsync(string ip)
        {
            using var ping = new Ping();
            try
            {
                var reply = await ping.SendPingAsync(ip, 2000);
                return reply.Status == IPStatus.Success;
            }
            catch
            {
                return false;
            }
        }

        // Ping with 3 attempts and update DB
        public async Task<bool> PingAndUpdateStatusAsync(Guid requestId, string meterSerialNo, string ip)
        {
            bool success = false;
            int attempt = 0;

            for (int i = 1; i <= 3; i++)
            {
                attempt = i;
                success = await PingAsync(ip);
                if (success) break; // stop on first success
            }

            await _repository.UpdateStatusAsync(requestId, meterSerialNo, success, attempt);
            return success;
        }
    }
}
