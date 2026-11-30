using UnityEditor;
using UnityEngine;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class InspectionCollisionUtility
    {
        [MenuItem("Mumi/Refresh Selected Corpse Colliders")]
        public static void RefreshSelected()
        {
            if (Selection.activeGameObject == null) return;
            int count = 0;
            foreach (var skin in Selection.activeGameObject.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var collider = skin.GetComponent<MeshCollider>();
                if (collider == null || collider.sharedMesh == null) continue;
                var mesh = collider.sharedMesh;
                // Only update our authored collision snapshots, never imported/source meshes.
                string path = AssetDatabase.GetAssetPath(mesh);
                if (!path.StartsWith("Assets/SampleMultiplayer/Prefabs/MerchantRobe/") || !path.EndsWith("_InvestigationCollision.asset")) continue;
                var baked = new Mesh();
                try
                {
                    skin.BakeMesh(baked); baked.name = mesh.name;
                    Undo.RecordObject(mesh, "Refresh corpse inspection collision");
                    EditorUtility.CopySerialized(baked, mesh); EditorUtility.SetDirty(mesh);
                    collider.sharedMesh = null; collider.sharedMesh = mesh;
                    count++;
                }
                finally { Object.DestroyImmediate(baked); }
            }
            AssetDatabase.SaveAssets();
            Physics.SyncTransforms();
            Debug.Log("Refreshed corpse investigation colliders: " + count);
        }
    }
}
