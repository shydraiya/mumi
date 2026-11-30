using UnityEngine;

namespace Mumi.SampleMultiplayer
{
    [CreateAssetMenu(menuName = "Mumi/Discovery Item", fileName = "DiscoveryItem")]
    public sealed class DiscoveryItem : ScriptableObject
    {
        [SerializeField] private string itemId;
        [SerializeField] private string displayName;
        [SerializeField] private Sprite image;
        [SerializeField, TextArea(5, 20)] private string description;
        public string Id => itemId;
        public string DisplayName => displayName;
        public Sprite Image => image;
        public string Description => description;

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(itemId)) itemId = System.Guid.NewGuid().ToString("N");
        }
#endif
    }
}
