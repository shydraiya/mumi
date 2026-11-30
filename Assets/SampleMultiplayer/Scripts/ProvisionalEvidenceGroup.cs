using UnityEngine;

namespace Mumi.SampleMultiplayer
{
    // Keeps the authored prototype objects intact in the scene and showcase.
    // RoundSession applies the host's content setting after scene loading.
    [DisallowMultipleComponent]
    public sealed class ProvisionalEvidenceGroup : MonoBehaviour
    {
        private void Start()
        {
            var session=RoundSession.Instance;
            Apply(session!=null && (session.View?.includeProvisionalEvidence??session.settings.includeProvisionalEvidence));
        }
        public void Apply(bool includeProvisionalEvidence)=>gameObject.SetActive(includeProvisionalEvidence);
    }
}
