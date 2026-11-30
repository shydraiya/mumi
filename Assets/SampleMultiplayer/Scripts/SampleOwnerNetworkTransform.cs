using Unity.Netcode.Components;

namespace Mumi.SampleMultiplayer
{
    // Sample-only owner-authoritative movement. Not a competitive-game authority model.
    public sealed class SampleOwnerNetworkTransform : NetworkTransform
    {
        protected override bool OnIsServerAuthoritative() => false;
    }
}
