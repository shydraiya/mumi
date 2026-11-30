using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class MerchantRobeFitting
    {
        // Creates independent mesh assets; source FBX and merchant prefab remain intact.
        [MenuItem("Mumi/Fit Scene Merchant Robe")]
        public static void Fit()
        {
            if (EditorApplication.isPlaying) throw new System.InvalidOperationException("Exit Play mode first.");
            var merchant = GameObject.Find("SM_Marchant_Male");
            var robe = GameObject.Find("SM_Durumagi01a");
            if (merchant == null || robe == null) throw new System.InvalidOperationException("Place both named models in the scene first.");
            foreach (var child in merchant.GetComponentsInChildren<Transform>(true))
                if (child.name == "SM_Durumagi01a_Fitted")
                    throw new System.InvalidOperationException("A fitted robe already exists.");
            var body = merchant.GetComponentInChildren<SkinnedMeshRenderer>();
            var robeFilter = robe.GetComponentInChildren<MeshFilter>();
            var bodyImporter = (ModelImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(body.sharedMesh));
            var robeImporter = (ModelImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(robeFilter.sharedMesh));
            bool bodyReadable = bodyImporter.isReadable, robeReadable = robeImporter.isReadable;
            try
            {
                if (!bodyReadable) { bodyImporter.isReadable = true; bodyImporter.SaveAndReimport(); }
                if (!robeReadable) { robeImporter.isReadable = true; robeImporter.SaveAndReimport(); }
                var source = body.sharedMesh;
                var bodyVertices = source.vertices;
                var bodyWeights = source.boneWeights;
                var candidateSet = new HashSet<int>();
                // Shirt, exposed body and trousers provide arm/torso/leg skin weights.
                foreach (int submesh in new[] { 0, 8, 12 })
                    foreach (int index in source.GetTriangles(submesh)) candidateSet.Add(index);
                var candidates = new List<int>(candidateSet);
                var fitted = Object.Instantiate(robeFilter.sharedMesh);
                fitted.name = "Merchant_Durumagi_Skinned";
                var vertices = fitted.vertices;
                var normals = fitted.normals;
                var tangents = fitted.tangents;
                // Keep the robe's manually chosen scale and vertical fitting offset.
                var pose = Matrix4x4.TRS(new Vector3(0, -.09f, 0), robe.transform.localRotation, robe.transform.lossyScale);
                var toBody = body.transform.worldToLocalMatrix * merchant.transform.localToWorldMatrix * pose;
                var normalMatrix = toBody.inverse.transpose;
                var weights = new BoneWeight[vertices.Length];
                for (int i = 0; i < vertices.Length; i++)
                {
                    vertices[i] = toBody.MultiplyPoint3x4(vertices[i]);
                    if (normals.Length == vertices.Length) normals[i] = normalMatrix.MultiplyVector(normals[i]).normalized;
                    if (tangents.Length == vertices.Length)
                    {
                        var tangent = toBody.MultiplyVector(new Vector3(tangents[i].x, tangents[i].y, tangents[i].z)).normalized;
                        tangents[i] = new Vector4(tangent.x, tangent.y, tangent.z, tangents[i].w);
                    }
                    var nearest = new int[4];
                    var distances = new[] { float.MaxValue, float.MaxValue, float.MaxValue, float.MaxValue };
                    foreach (int index in candidates)
                    {
                        float distance = (bodyVertices[index] - vertices[i]).sqrMagnitude;
                        if (distance >= distances[3]) continue;
                        int slot = 3;
                        while (slot > 0 && distance < distances[slot - 1])
                        {
                            distances[slot] = distances[slot - 1]; nearest[slot] = nearest[slot - 1]; slot--;
                        }
                        distances[slot] = distance; nearest[slot] = index;
                    }
                    var blend = new Dictionary<int, float>();
                    for (int n = 0; n < 4; n++)
                    {
                        var bw = bodyWeights[nearest[n]];
                        float influence = 1f / Mathf.Max(.000001f, distances[n]);
                        Add(blend, bw.boneIndex0, bw.weight0 * influence);
                        Add(blend, bw.boneIndex1, bw.weight1 * influence);
                        Add(blend, bw.boneIndex2, bw.weight2 * influence);
                        Add(blend, bw.boneIndex3, bw.weight3 * influence);
                    }
                    var ranked = new List<KeyValuePair<int, float>>(blend);
                    ranked.Sort((a, b) => b.Value.CompareTo(a.Value));
                    while (ranked.Count < 4) ranked.Add(new KeyValuePair<int, float>(0, 0));
                    float total = ranked[0].Value + ranked[1].Value + ranked[2].Value + ranked[3].Value;
                    weights[i] = new BoneWeight
                    {
                        boneIndex0 = ranked[0].Key, weight0 = ranked[0].Value / total,
                        boneIndex1 = ranked[1].Key, weight1 = ranked[1].Value / total,
                        boneIndex2 = ranked[2].Key, weight2 = ranked[2].Value / total,
                        boneIndex3 = ranked[3].Key, weight3 = ranked[3].Value / total
                    };
                }
                for (int i = 0; i < vertices.Length; i++)
                {
                    float x = Mathf.Abs(vertices[i].x);
                    if (x > .25f && vertices[i].y > .85f)
                    {
                        vertices[i].y -= (x - .25f) * .32f;
                        vertices[i].x = Mathf.Sign(vertices[i].x) * (.25f + (x - .25f) * .93f);
                    }
                }
                fitted.vertices = vertices; fitted.normals = normals; fitted.tangents = tangents;
                fitted.RecalculateNormals(); fitted.RecalculateTangents();
                fitted.boneWeights = weights; fitted.bindposes = source.bindposes; fitted.RecalculateBounds();
                const string folder = "Assets/SampleMultiplayer/Prefabs/MerchantRobe";
                if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/SampleMultiplayer/Prefabs", "MerchantRobe");
                AssetDatabase.CreateAsset(fitted, AssetDatabase.GenerateUniqueAssetPath(folder + "/Merchant_Durumagi_Skinned.asset"));
                var noHat = Object.Instantiate(source); noHat.name = "Merchant_NoHat_NoShirt";
                // Retain submesh/material indices, removing only hat and covered shirt triangles.
                noHat.SetTriangles(new int[0], 11); noHat.SetTriangles(new int[0], 0);
                var neckTriangles = noHat.GetTriangles(7);
                var neckKept = new List<int>();
                for (int i = 0; i < neckTriangles.Length; i += 3)
                {
                    var center = (bodyVertices[neckTriangles[i]] + bodyVertices[neckTriangles[i+1]] + bodyVertices[neckTriangles[i+2]]) / 3f;
                    if (center.y < 1.46f && Mathf.Abs(center.x) > .085f) continue;
                    neckKept.Add(neckTriangles[i]); neckKept.Add(neckTriangles[i+1]); neckKept.Add(neckTriangles[i+2]);
                }
                noHat.SetTriangles(neckKept, 7);
                var armTriangles = noHat.GetTriangles(8);
                var hands = new List<int>();
                for (int i = 0; i < armTriangles.Length; i += 3)
                {
                    float amount = 0;
                    for (int j = 0; j < 3; j++)
                    {
                        var weight = bodyWeights[armTriangles[i+j]];
                        amount += HandWeight(body.bones, weight.boneIndex0, weight.weight0) + HandWeight(body.bones, weight.boneIndex1, weight.weight1)
                            + HandWeight(body.bones, weight.boneIndex2, weight.weight2) + HandWeight(body.bones, weight.boneIndex3, weight.weight3);
                    }
                    if (amount / 3f < .55f) continue;
                    hands.Add(armTriangles[i]); hands.Add(armTriangles[i+1]); hands.Add(armTriangles[i+2]);
                }
                noHat.SetTriangles(hands, 8);
                AssetDatabase.CreateAsset(noHat, AssetDatabase.GenerateUniqueAssetPath(folder + "/Merchant_NoHat_NoShirt.asset"));
                Undo.RecordObject(body, "Remove merchant hat and covered shirt"); body.sharedMesh = noHat;
                PrefabUtility.RecordPrefabInstancePropertyModifications(body);
                var clothing = new GameObject("SM_Durumagi01a_Fitted");
                Undo.RegisterCreatedObjectUndo(clothing, "Fit merchant robe");
                clothing.transform.SetParent(body.transform, false);
                var skin = clothing.AddComponent<SkinnedMeshRenderer>(); skin.sharedMesh = fitted;
                skin.sharedMaterials = robeFilter.GetComponent<Renderer>().sharedMaterials;
                skin.bones = body.bones; skin.rootBone = body.rootBone;
                skin.localBounds = new Bounds(new Vector3(0,.9f,0), new Vector3(3,3,3));
                Undo.RecordObject(robe, "Hide original robe reference"); robe.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(robe);
                AssetDatabase.SaveAssets();
                Selection.activeGameObject = merchant;
                EditorSceneManager.MarkSceneDirty(merchant.scene);
                Debug.Log("Fitted robe with transferred skin weights. Hat and old shirt removed from scene mesh copy.");
            }
            finally
            {
                if (bodyImporter.isReadable != bodyReadable) { bodyImporter.isReadable = bodyReadable; bodyImporter.SaveAndReimport(); }
                if (robeImporter.isReadable != robeReadable) { robeImporter.isReadable = robeReadable; robeImporter.SaveAndReimport(); }
            }
        }

        private static void Add(Dictionary<int,float> weights, int bone, float value)
        {
            if (value <= 0) return;
            weights.TryGetValue(bone, out float previous); weights[bone] = previous + value;
        }

        private static float HandWeight(Transform[] bones, int index, float weight)
        {
            string name = bones[index].name;
            return name.Contains("Hand") || name.Contains("Finger") ? weight : 0;
        }
    }
}
