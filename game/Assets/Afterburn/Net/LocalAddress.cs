using System.Collections.Generic;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Afterburn.Net
{
    /// <summary>The address of this PC, for the other player to type.</summary>
    public static class LocalAddress
    {
        /// <summary>
        /// Null without a network. A PC often has more than one address, for instance for virtual machines. The one
        /// with a way out is the one other PCs can reach.
        /// </summary>
        public static string Find()
        {
            try
            {
                return Addresses().FirstOrDefault();
            }
            catch (NetworkInformationException)
            {
                // For instance when a network goes away at this very moment.
                return null;
            }
        }

        private static IEnumerable<string> Addresses() =>
            from network in NetworkInterface.GetAllNetworkInterfaces()
            where network.OperationalStatus == OperationalStatus.Up
                && network.NetworkInterfaceType != NetworkInterfaceType.Loopback
            let properties = network.GetIPProperties()
            from address in properties.UnicastAddresses
            where address.Address.AddressFamily == AddressFamily.InterNetwork
            orderby properties.GatewayAddresses.Any(gateway =>
                gateway.Address.AddressFamily == AddressFamily.InterNetwork) descending
            select address.Address.ToString();
    }
}
