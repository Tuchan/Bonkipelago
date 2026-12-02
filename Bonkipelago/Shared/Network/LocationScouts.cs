using Archipelago.MultiClient.Net;
using Archipelago.MultiClient.Net.Models;
using Archipelago.MultiClient.Net.Packets;

namespace Bonkipelago
{
    internal static class LocationScouts
    {
        public static async Task<NetworkItem[]> GetAsync(ArchipelagoSession session, params long[] locations)
        {
            if (locations.Length == 0)
                return Array.Empty<NetworkItem>();

            var requested = locations.ToHashSet();
            var reply = new TaskCompletionSource<NetworkItem[]>(TaskCreationOptions.RunContinuationsAsynchronously);
            void Receive(ArchipelagoPacketBase packet)
            {
                if (packet is LocationInfoPacket info && info.Locations != null
                    && requested.SetEquals(info.Locations.Select(item => item.Location)))
                    reply.TrySetResult(info.Locations);
            }

            session.Socket.PacketReceived += Receive;
            try
            {
                await session.Socket.SendPacketAsync(new LocationScoutsPacket { Locations = requested.ToArray() });
                return await reply.Task.WaitAsync(TimeSpan.FromSeconds(6));
            }
            catch (Exception e)
            {
                Log.Warning("Could not look up Archipelago locations: " + e.GetBaseException().Message);
                return Array.Empty<NetworkItem>();
            }
            finally
            {
                session.Socket.PacketReceived -= Receive;
            }
        }
    }
}
