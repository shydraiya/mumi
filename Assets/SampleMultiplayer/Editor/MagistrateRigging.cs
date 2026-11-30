using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class MagistrateRigging
    {
        private const string Folder = "Assets/SampleMultiplayer/Prefabs/StoryCharacters/";
        private const string Wear = "Assets/Joseon_Royal_Wear/Meshes/Male/";
        private const string Player = "Assets/SampleMultiplayer/Prefabs/SampleNetworkPlayer.prefab";

        [MenuItem("Mumi/Rig Magistrate")]
        public static void CreateAndReplace()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode first.");
            var model = CreateModel(false);
            var prefab = PrefabUtility.SaveAsPrefabAsset(model, Folder + "Magistrate_Incognito.prefab");
            Object.DestroyImmediate(model);
            var group = GameObject.Find("Story Characters");
            if (group != null)
            {
                Transform previous = null;
                var oldInstances = new List<GameObject>();
                foreach (Transform child in group.transform)
                    if (PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(child.gameObject) == Folder + "Magistrate_Incognito.prefab")
                    { if (previous == null) previous = child; oldInstances.Add(child.gameObject); }
                Vector3 position = previous ? previous.position : new Vector3(8.2f, .02f, -1.1f);
                Quaternion rotation = previous ? previous.rotation : Quaternion.Euler(0, 25, 0);
                foreach (var old in oldInstances) Undo.DestroyObjectImmediate(old);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                Undo.RegisterCreatedObjectUndo(instance, "Replace magistrate with rigged model");
                instance.name = "Magistrate - Incognito";
                instance.transform.SetParent(group.transform, false);
                instance.transform.SetPositionAndRotation(position, rotation);
                PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
                Selection.activeGameObject = instance;
                EditorSceneManager.MarkSceneDirty(group.scene);
                EditorSceneManager.SaveScene(group.scene);
            }
            var player = CreateModel(true);
            PrefabUtility.SaveAsPrefabAsset(player, Folder + "Magistrate_Player.prefab");
            Object.DestroyImmediate(player);
            AssetDatabase.SaveAssets();
        }

        // Uses the original Generic skeleton and controller paths, including complete arms/fingers.
        public static GameObject CreateModel(bool playable)
        {
            string source = playable ? Player : "Assets/CustomPackage/Prefabs/SM_Marchant_Male.prefab";
            var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(source));
            root.name = playable ? "Magistrate Player" : "Magistrate - Incognito";
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var body = root.GetComponentInChildren<SkinnedMeshRenderer>();
            var original = body.sharedMesh;
            var mesh = Object.Instantiate(original);
            mesh.name = "Magistrate_CompleteArms_Body";
            mesh.SetTriangles(Array.Empty<int>(), 11); // Straw hat.
            mesh.SetTriangles(Array.Empty<int>(), 14); // Straw shoes.
            // Keep only the inner shirt collar under the robe. Arms, hands and legs remain whole.
            var baked = new Mesh(); body.BakeMesh(baked);
            var vertices = baked.vertices;
            var bindVertices = mesh.vertices;
            var bodyWeights = original.boneWeights;
            var bodyMatrices = new Matrix4x4[body.bones.Length];
            for (int i = 0; i < bodyMatrices.Length; i++)
                bodyMatrices[i] = body.transform.worldToLocalMatrix * body.bones[i].localToWorldMatrix * original.bindposes[i];
            // Narrow the original baggy trousers underneath the robe, retaining the leg rig.
            foreach (int index in new HashSet<int>(original.GetTriangles(12)))
            {
                var v = body.transform.TransformPoint(vertices[index]);
                if (v.y < .25f) continue;
                string side = v.x < 0 ? "b_L_" : "b_R_";
                var thigh = body.bones[Bone(body, side+"Thigh")].position;
                var knee = body.bones[Bone(body, side+"Calf")].position;
                var center = Vector3.Lerp(thigh, knee, Mathf.InverseLerp(thigh.y, knee.y, v.y));
                v.x = center.x+(v.x-center.x)*.65f;
                v.z = center.z+(v.z-center.z)*.65f;
                bindVertices[index] = Blend(bodyMatrices, bodyWeights[index]).inverse.MultiplyPoint3x4(body.transform.InverseTransformPoint(v));
            }
            mesh.vertices = bindVertices;
            var collar = new List<int>();
            var triangles = original.GetTriangles(0);
            for (int i = 0; i < triangles.Length; i += 3)
            {
                var center = (vertices[triangles[i]] + vertices[triangles[i+1]] + vertices[triangles[i+2]]) / 3;
                if (center.y < 1.32f || Mathf.Abs(center.x) > .17f) continue;
                collar.Add(triangles[i]); collar.Add(triangles[i+1]); collar.Add(triangles[i+2]);
            }
            Object.DestroyImmediate(baked);
            mesh.SetTriangles(collar, 0);
            var neck = new List<int>();
            triangles = original.GetTriangles(7);
            for (int i = 0; i < triangles.Length; i += 3)
            {
                var center = (vertices[triangles[i]] + vertices[triangles[i+1]] + vertices[triangles[i+2]]) / 3;
                if (center.y < 1.47f) continue;
                neck.Add(triangles[i]); neck.Add(triangles[i+1]); neck.Add(triangles[i+2]);
            }
            mesh.SetTriangles(neck, 7);
            // Mask the covered upper trousers to prevent their loose fabric intersecting the outer robe.
            // This does not remove any arm geometry, bones, or animation bindings.
            var lowerTrousers = new List<int>();
            triangles = original.GetTriangles(12);
            for (int i = 0; i < triangles.Length; i += 3)
            {
                float height = (vertices[triangles[i]].y+vertices[triangles[i+1]].y+vertices[triangles[i+2]].y)/3;
                if (height > .35f) continue;
                lowerTrousers.Add(triangles[i]); lowerTrousers.Add(triangles[i+1]); lowerTrousers.Add(triangles[i+2]);
            }
            mesh.SetTriangles(lowerTrousers, 12);
            body.sharedMesh = Save(mesh, Folder + mesh.name + ".asset");
            body.updateWhenOffscreen = true;

            AddClothing(root, body, original, "SM_Dopo.FBX", "Rigged Dopo", 0);
            AddClothing(root, body, original, "SM_Gat.FBX", "Rigged Gat", 1);
            AddClothing(root, body, original, "SM_Taesa_Hye.FBX", "Rigged Shoes", 2);
            var animator = root.GetComponent<Animator>();
            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<GameObject>(Player).GetComponent<Animator>().runtimeAnimatorController;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (!playable)
            {
                var capsule = root.AddComponent<CapsuleCollider>();
                capsule.center = new Vector3(0, .86f, 0); capsule.height = 1.72f; capsule.radius = .28f;
            }
            AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/CustomPackage/Animations/Male_Idle.anim").SampleAnimation(root, 0);
            return root;
        }

        private static void AddClothing(GameObject root, SkinnedMeshRenderer body, Mesh original, string file, string label, int kind)
        {
            var source = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Wear + file));
            try
            {
                var filter = source.GetComponentInChildren<MeshFilter>();
                var mesh = Object.Instantiate(filter.sharedMesh);
                mesh.name = "Magistrate_" + label.Replace(" ", "_");
                var vertices = mesh.vertices;
                var normals = mesh.normals;
                var weights = new BoneWeight[vertices.Length];
                var reference = new Mesh(); body.BakeMesh(reference);
                var referenceVertices = reference.vertices;
                var candidates = new HashSet<int>();
                foreach (int sub in new[] { 0, 8, 12 })
                    foreach (int index in original.GetTriangles(sub)) candidates.Add(index);
                var samples = new List<Sample>();
                var originalWeights = original.boneWeights;
                foreach (int index in candidates) samples.Add(new Sample { position = body.transform.TransformPoint(referenceVertices[index]), weight = originalWeights[index] });
                Object.DestroyImmediate(reference);
                var tree = new WeightTree(samples.ToArray());
                var matrices = new Matrix4x4[body.bones.Length];
                for (int i = 0; i < matrices.Length; i++)
                    matrices[i] = body.transform.worldToLocalMatrix * body.bones[i].localToWorldMatrix * original.bindposes[i];
                for (int i = 0; i < vertices.Length; i++)
                {
                    var v = filter.transform.TransformPoint(vertices[i]);
                    if (kind == 0)
                    {
                        v.y -= .09f;
                        float chest = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.05f, 1.25f, v.y))
                            * (1-Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.20f, .35f, Mathf.Abs(v.x))));
                        v.x *= 1 + .16f*chest; v.z *= 1 + .35f*chest;
                        if (v.y < .85f)
                        {
                            float lower = 1-Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.55f, .85f, v.y));
                            v.z *= 1+.25f*lower;
                        }
                        // Fit the sleeve around the existing forearm; never detach or move the hand.
                        float sleeve = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.23f, .45f, Mathf.Abs(v.x)));
                        if (v.y > .72f)
                        {
                            v.x *= Mathf.Lerp(1f, .92f, sleeve);
                            v.y -= .025f * sleeve;
                            v.z += (v.x < 0 ? .14f : .065f) * sleeve;
                        }
                        if (Mathf.Abs(v.x) > .30f && v.y > .65f)
                        {
                            string side = v.x < 0 ? "b_L_" : "b_R_";
                            var elbow = body.bones[Bone(body, side+"Forearm")].position;
                            var wrist = body.bones[Bone(body, side+"Hand")].position;
                            var axis = wrist-elbow;
                            var center = elbow+axis*Mathf.Clamp01(Vector3.Dot(v-elbow,axis)/axis.sqrMagnitude);
                            v = center+(v-center)*1.12f;
                        }
                    }
                    else if (kind == 1) v.y -= .06f;
                    var weight = kind == 0 && (v.y >= .9f || (Mathf.Abs(v.x) > .30f && v.y > .65f))
                        ? tree.Find(v, body) : Weight(body, v, kind);
                    weights[i] = weight;
                    var inverse = Blend(matrices, weight).inverse;
                    vertices[i] = inverse.MultiplyPoint3x4(body.transform.InverseTransformPoint(v));
                    if (normals.Length == vertices.Length)
                        normals[i] = inverse.inverse.transpose.MultiplyVector(body.transform.InverseTransformDirection(filter.transform.TransformDirection(normals[i]))).normalized;
                }
                mesh.vertices = vertices; mesh.normals = normals;
                mesh.boneWeights = weights; mesh.bindposes = original.bindposes;
                mesh.RecalculateBounds(); mesh.RecalculateTangents();
                mesh = Save(mesh, Folder + mesh.name + ".asset");
                var part = new GameObject(label);
                part.transform.SetParent(body.transform, false);
                var skin = part.AddComponent<SkinnedMeshRenderer>();
                skin.sharedMesh = mesh; skin.bones = body.bones; skin.rootBone = body.rootBone;
                skin.localBounds = new Bounds(new Vector3(0, 1f, 0), new Vector3(3, 3, 3));
                skin.updateWhenOffscreen = true;
                string material = kind == 0 ? "Magistrate_-_Incognito_Plain_Dopo" : kind == 1 ? "Magistrate_-_Incognito_Black_Gat" : "Magistrate_-_Incognito_Plain_Shoes";
                skin.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Folder + material + ".mat");
                if (skin.sharedMaterial == null) throw new InvalidOperationException("Missing costume material: " + material);
                if (kind == 0)
                {
                    skin.sharedMaterial.SetFloat("_Cull", 0);
                    skin.sharedMaterial.doubleSidedGI = true;
                    EditorUtility.SetDirty(skin.sharedMaterial);
                }
            }
            finally { Object.DestroyImmediate(source); }
        }

        private static BoneWeight Weight(SkinnedMeshRenderer body, Vector3 v, int kind)
        {
            if (kind == 1) return Mix(body, "b_Head", 1);
            if (kind == 2) return Mix(body, v.x < 0 ? "b_L_Foot" : "b_R_Foot", 1);
            if (v.y < .9f)
            {
                float leg = 1-Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.48f, .9f, v.y));
                float calf = .4f*(1-Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.27f, .48f, v.y)));
                float right = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.065f, .065f, v.x));
                return Mix(body, "b_Pelvis", 1-leg, "b_L_Thigh", (leg-calf)*(1-right), "b_R_Thigh", (leg-calf)*right,
                    v.x < 0 ? "b_L_Calf" : "b_R_Calf", calf);
            }
            float top = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.95f, 1.38f, v.y));
            return Mix(body, "b_Spine", 1-top, "b_Spine3", top);
        }

        private struct Sample { public Vector3 position; public BoneWeight weight; }

        // Spatial nearest-neighbor transfer keeps elbows and shoulders consistent with the source body.
        private sealed class WeightTree
        {
            private readonly Sample[] points;
            public WeightTree(Sample[] points) { this.points = points; Build(0, points.Length, 0); }
            private void Build(int start, int count, int depth)
            {
                if (count < 2) return;
                int axis = depth % 3;
                Array.Sort(points, start, count, Comparer<Sample>.Create((a,b) => a.position[axis].CompareTo(b.position[axis])));
                int half = count/2;
                Build(start, half, depth+1); Build(start+half+1, count-half-1, depth+1);
            }
            public BoneWeight Find(Vector3 position, SkinnedMeshRenderer body)
            {
                var nearest = new int[4];
                var distances = new[] { float.MaxValue, float.MaxValue, float.MaxValue, float.MaxValue };
                Search(position, 0, points.Length, 0, nearest, distances);
                var sums = new Dictionary<int,float>();
                for (int i = 0; i < 4; i++)
                {
                    var w = points[nearest[i]].weight;
                    float amount = 1 / Mathf.Max(.00001f, distances[i]);
                    Add(sums, body, w.boneIndex0, w.weight0*amount);
                    Add(sums, body, w.boneIndex1, w.weight1*amount);
                    Add(sums, body, w.boneIndex2, w.weight2*amount);
                    Add(sums, body, w.boneIndex3, w.weight3*amount);
                }
                var ranked = new List<KeyValuePair<int,float>>(sums);
                ranked.Sort((a,b) => b.Value.CompareTo(a.Value));
                while (ranked.Count < 4) ranked.Add(new KeyValuePair<int,float>(0,0));
                float total = ranked[0].Value+ranked[1].Value+ranked[2].Value+ranked[3].Value;
                return new BoneWeight { boneIndex0=ranked[0].Key, weight0=ranked[0].Value/total,
                    boneIndex1=ranked[1].Key, weight1=ranked[1].Value/total, boneIndex2=ranked[2].Key, weight2=ranked[2].Value/total,
                    boneIndex3=ranked[3].Key, weight3=ranked[3].Value/total };
            }
            private static void Add(Dictionary<int,float> sums, SkinnedMeshRenderer body, int index, float value)
            {
                if (value <= 0) return;
                string name = body.bones[index].name;
                if (name.Contains("Hand") || name.Contains("Finger")) index = Bone(body, name.StartsWith("b_L_") ? "b_L_Forearm" : "b_R_Forearm");
                sums.TryGetValue(index, out float before); sums[index] = before+value;
            }
            private void Search(Vector3 position, int start, int count, int depth, int[] nearest, float[] distances)
            {
                if (count == 0) return;
                int half=count/2, middle=start+half;
                float distance=(points[middle].position-position).sqrMagnitude;
                if (distance < distances[3])
                {
                    int slot=3;
                    while (slot>0 && distance<distances[slot-1]) { distances[slot]=distances[slot-1]; nearest[slot]=nearest[slot-1]; slot--; }
                    distances[slot]=distance; nearest[slot]=middle;
                }
                float delta=position[depth%3]-points[middle].position[depth%3];
                if (delta<0) Search(position,start,half,depth+1,nearest,distances);
                else Search(position,middle+1,count-half-1,depth+1,nearest,distances);
                if (delta*delta > distances[3]) return;
                if (delta<0) Search(position,middle+1,count-half-1,depth+1,nearest,distances);
                else Search(position,start,half,depth+1,nearest,distances);
            }
        }

        private static BoneWeight Mix(SkinnedMeshRenderer body, string a, float wa, string b = null, float wb = 0, string c = null, float wc = 0, string d = null, float wd = 0)
        {
            return new BoneWeight { boneIndex0 = Bone(body,a), weight0 = wa, boneIndex1 = b == null ? 0 : Bone(body,b), weight1 = wb,
                boneIndex2 = c == null ? 0 : Bone(body,c), weight2 = wc, boneIndex3 = d == null ? 0 : Bone(body,d), weight3 = wd };
        }

        private static int Bone(SkinnedMeshRenderer body, string name)
        {
            for (int i = 0; i < body.bones.Length; i++) if (body.bones[i].name == name) return i;
            throw new InvalidOperationException("Missing bone " + name);
        }

        private static Matrix4x4 Blend(Matrix4x4[] matrices, BoneWeight weight)
        {
            var result = new Matrix4x4();
            for (int i = 0; i < 16; i++) result[i] = matrices[weight.boneIndex0][i]*weight.weight0
                + matrices[weight.boneIndex1][i]*weight.weight1 + matrices[weight.boneIndex2][i]*weight.weight2 + matrices[weight.boneIndex3][i]*weight.weight3;
            return result;
        }

        private static Mesh Save(Mesh mesh, string path)
        {
            var previous = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (previous == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            EditorUtility.CopySerialized(mesh, previous);
            previous.vertices = mesh.vertices; previous.UploadMeshData(false);
            EditorUtility.SetDirty(previous); Object.DestroyImmediate(mesh); return previous;
        }
    }
}
