using System;
using System.Collections.Generic;

namespace Mumi.SampleMultiplayer
{
    // Each local player owns a record. No shared static state or replicated discoveries.
    // A future round/profile save service can restore these stable item IDs.
    [Serializable]
    public sealed class DiscoveryRecord
    {
        public string roundId;
        public string playerId;
        public List<string> discoveredItemIds = new List<string>();
        public bool Discover(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || discoveredItemIds.Contains(id)) return false;
            discoveredItemIds.Add(id);
            return true;
        }
    }
}
