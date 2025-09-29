using System.Net.NetworkInformation;
using System.Threading.Tasks;

namespace RabbitWorker.Services
{
    public class PingService
    {
        public async Task<(bool status, int attempts)> PingAsync(string ip, int maxAttempts = 3)
        {
            for (int i = 1; i <= maxAttempts; i++)
            {
                try
                {
                    using var ping = new Ping();
                    var reply = await ping.SendPingAsync(ip, 2000);
                    if (reply.Status == IPStatus.Success)
                        return (true, i);
                }
                catch { }
            }
            return (false, maxAttempts);
        }
    }
}
