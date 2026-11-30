namespace Mumi.SampleMultiplayer
{
    // Owned by the server only. Claims are synchronous; reserve before spawning and roll back on failure.
    public sealed class CharacterSelectionRoster
    {
        public const ulong Unclaimed = ulong.MaxValue;
        public const int Capacity = 3;
        public enum Result : byte { None, Accepted, Taken, Unavailable, AlreadySelected, SpawnFailed }
        private readonly ulong[] owners = { Unclaimed, Unclaimed, Unclaimed };

        public ulong Owner(int character) => character >= 0 && character < Capacity ? owners[character] : Unclaimed;
        public int Choice(ulong client)
        {
            for (int i = 0; i < owners.Length; i++) if (owners[i] == client && client != Unclaimed) return i;
            return -1;
        }
        public Result TryClaim(ulong client, int character)
        {
            if (client == Unclaimed || character < 0 || character >= Capacity) return Result.Unavailable;
            if (Choice(client) >= 0) return Result.AlreadySelected;
            if (owners[character] != Unclaimed) return Result.Taken;
            owners[character] = client;
            return Result.Accepted;
        }
        public bool Release(ulong client)
        {
            int choice = Choice(client);
            if (choice < 0) return false;
            owners[choice] = Unclaimed;
            return true;
        }
        public void Clear() { for (int i = 0; i < owners.Length; i++) owners[i] = Unclaimed; }
    }
}
