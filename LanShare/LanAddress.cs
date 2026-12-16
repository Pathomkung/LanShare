using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace LanShare;

internal sealed record LanAddress(string Name, IPAddress Address, int PrefixLength, int Priority)
{
    public string Label => $"{Address}   ·   {Name}";

    internal bool Includes(IPAddress? peer)
    {
        if (peer == null || peer.AddressFamily != AddressFamily.InterNetwork) return false;
        if (IPAddress.IsLoopback(Address)) return IPAddress.IsLoopback(peer);
        if (!IsLocal(peer) || PrefixLength is < 1 or > 32) return false;
        var host = Address.GetAddressBytes();
        var client = peer.GetAddressBytes();
        for (int bit = 0; bit < PrefixLength; bit++)
            if (((host[bit / 8] ^ client[bit / 8]) & (128 >> (bit % 8))) != 0) return false;
        return true;
    }

    private static bool IsLocal(IPAddress address)
    {
        var b = address.GetAddressBytes();
        return b[0] == 10 || (b[0] == 192 && b[1] == 168)
            || (b[0] == 172 && b[1] is >= 16 and <= 31)
            || (b[0] == 169 && b[1] == 254)
            || (b[0] == 100 && b[1] is >= 64 and <= 127);
    }

    internal static List<LanAddress> GetAvailable()
    {
        var result = new List<LanAddress>();
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up ||
                nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                continue;
            try
            {
                var props = nic.GetIPProperties();
                int priority = props.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork
                    && !g.Address.Equals(IPAddress.Any)) ? 20 : 0;
                if (nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211) priority += 5;
                string name = (nic.Name + " " + nic.Description).ToLowerInvariant();
                if (new[] { "virtual", "vpn", "hyper-v", "zerotier", "wireguard", "tailscale", "vmware", "vethernet" }
                    .Any(name.Contains)) priority -= 40;
                foreach (var ip in props.UnicastAddresses)
                {
                    if (ip.Address.AddressFamily != AddressFamily.InterNetwork || !IsLocal(ip.Address)
                        || ip.DuplicateAddressDetectionState != DuplicateAddressDetectionState.Preferred
                        || ip.PrefixLength is < 1 or > 32) continue;
                    result.Add(new(nic.Name, ip.Address, ip.PrefixLength,
                        priority - (ip.Address.GetAddressBytes()[0] == 169 ? 60 : 0)));
                }
            }
            catch (NetworkInformationException) { /* Adapter was disconnected while enumerating. */ }
        }
        return result.OrderByDescending(item => item.Priority).ThenBy(item => item.Name).ToList();
    }
}
