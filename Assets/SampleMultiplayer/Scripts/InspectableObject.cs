using UnityEngine;

namespace Mumi.SampleMultiplayer
{
    [DisallowMultipleComponent]
    public sealed class InspectableObject : MonoBehaviour
    {
        [SerializeField] private DiscoveryItem item;
        [Header("Aim highlight")]
        [Tooltip("Optional exact meshes to outline. Empty uses this object's renderers, excluding nested inspection points.")]
        [SerializeField] private Renderer[] highlightRenderers;
        [Tooltip("For a wound on a combined body mesh, assign small surface colliders here. Only these regions are outlined, never the entire body.")]
        [SerializeField] private Collider[] highlightRegions;
        [SerializeField] private Color highlightColor = new Color(1f, .78f, .35f, 1f);
        [SerializeField, Range(1f, 6f)] private float outlineWidth = 2.5f;
        private Renderer[] cachedRenderers;
        public DiscoveryItem Item => item;
        public void Configure(DiscoveryItem value,Collider region=null){item=value;if(region!=null)highlightRegions=new[]{region};cachedRenderers=null;}
        public Collider[] HighlightRegions => highlightRegions;
        public Color HighlightColor => highlightColor;
        public float OutlineWidth => outlineWidth;
        public Renderer[] HighlightRenderers
        {
            get
            {
                if (highlightRenderers != null && highlightRenderers.Length > 0) return highlightRenderers;
                if (cachedRenderers == null)
                {
                    var owned = new System.Collections.Generic.List<Renderer>();
                    foreach (var renderer in GetComponentsInChildren<Renderer>(true))
                        if (renderer.GetComponentInParent<InspectableObject>() == this) owned.Add(renderer);
                    cachedRenderers = owned.ToArray();
                }
                return cachedRenderers;
            }
        }

        public bool CanInspectFrom(Vector3 eye,float maxDistance,Transform observer)
        {
            if(!isActiveAndEnabled)return false;
            foreach(var region in GetComponentsInChildren<Collider>())
            {
                if(!region.enabled || region.GetComponentInParent<InspectableObject>()!=this)continue;
                Vector3 point=region is MeshCollider mesh && !mesh.convex?region.bounds.ClosestPoint(eye):region.ClosestPoint(eye);float distance=Vector3.Distance(eye,point);
                if(distance>maxDistance)continue;
                if(distance<.001f)return true;
                var hits=Physics.RaycastAll(eye,(point-eye).normalized,distance+.02f,~0,QueryTriggerInteraction.Collide);
                System.Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
                foreach(var hit in hits)
                {
                    if(observer!=null && hit.transform.IsChildOf(observer))continue;
                    var inspection=hit.collider.GetComponentInParent<InspectableObject>();
                    if(hit.collider.isTrigger && inspection==null)continue;
                    // Match the client's first-hit rule, including surface inspection triggers.
                    if(inspection==this)return true;
                    break;
                }
            }
            return false;
        }

        private void OnTransformChildrenChanged() => cachedRenderers = null;
    }
}
