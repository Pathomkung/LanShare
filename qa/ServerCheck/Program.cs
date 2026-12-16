using System.Net;
using System.Net.Sockets;
using LanShare;
var test = new LanAddress("LAN", IPAddress.Parse("192.168.39.5"), 23, 1);
if (!test.Includes(IPAddress.Parse("192.168.38.27")) || test.Includes(IPAddress.Parse("192.168.40.7"))
    || test.Includes(IPAddress.Parse("127.0.0.1"))) throw new Exception("Local prefix check failed");
foreach (var item in LanAddress.GetAvailable())
    Console.Error.WriteLine(item.Label + " /" + item.PrefixLength + " priority " + item.Priority);
var loopback = new LanAddress("Loopback", IPAddress.Loopback, 8, 0);
var folder = Path.GetFullPath(args[0]);
int port = int.Parse(args[1]);
for (int i = 0; i < 2; i++)
{
    await using var server = await ShareServer.StartAsync(folder,loopback,port);
    Console.WriteLine(server.Link);
    Console.ReadLine();
}
Console.WriteLine("closed");
