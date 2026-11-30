using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Mumi.SampleMultiplayer.Editor
{
    /// <summary>Creates editable, textured clue prefabs without modifying the main scene or imported sources.</summary>
    public static class StoryClueAssetBuilder
    {
        public const string Root = "Assets/MeshyImports/StoryClues";
        public const string Authored = Root + "/Authored";
        public const string Output = Authored + "/Unity";
        public const string ScenePath = Output + "/StoryClues_Showcase.unity";
        [Serializable] private class Catalog { public Entry[] entries; }
        [Serializable] private class Entry { public string id, title, description, kind, group, document; }
        private static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();
        private static readonly Dictionary<string, GameObject> Models = new Dictionary<string, GameObject>();
        private static readonly Dictionary<string, GameObject> Prefabs = new Dictionary<string, GameObject>();
        private static readonly Dictionary<string, DiscoveryItem> Items = new Dictionary<string, DiscoveryItem>();
        private static string activeMeshPrefix;
        private static int meshIndex;

        [MenuItem("Mumi/Story Clues/Build Textured Assets")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode first.");
            Materials.Clear(); Models.Clear(); Prefabs.Clear(); Items.Clear();
            Directory.CreateDirectory(Output + "/Materials");
            Directory.CreateDirectory(Output + "/Meshes");
            Directory.CreateDirectory(Output + "/Prefabs");
            Directory.CreateDirectory(Output + "/Items");
            Directory.CreateDirectory(Output + "/Icons");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            ConfigureTextures();
            var catalog = JsonUtility.FromJson<Catalog>(File.ReadAllText(Authored + "/Data/clue-catalog.json"));
            foreach (string name in new[] { "BrassCandlestick", "FamilyPendant", "SistersNorigae", "BojagiBundle", "SewingKit", "InstrumentCase", "KitchenKnife" })
                ImportModel(name);
            BasicMaterials();
            foreach (var entry in catalog.entries) CreateItem(entry);
            foreach (var entry in catalog.entries)
            {
                activeMeshPrefix = entry.id; meshIndex = 0;
                var root = CreateClue(entry);
                root.name = entry.id + "_" + EnglishName(entry.id);
                AddInspection(root, Items[entry.id]);
                if (root.GetComponentsInChildren<Collider>().Length == 0) AddBoundsCollider(root);
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, Output + "/Prefabs/" + root.name + ".prefab");
                Prefabs[entry.id] = prefab;
                Object.DestroyImmediate(root);
            }
            CreateSupportingAssets();
            CreateCorpse();
            RenderIcons(catalog);
            CreateScene(catalog);
            AssetDatabase.SaveAssets();
            File.WriteAllText("Artifacts/StoryClues/unity-build-report.json", JsonUtility.ToJson(new BuildReport {
                cluePrefabs = Prefabs.Count, itemAssets = Items.Count, texturedModels = Models.Count,
                scene = ScenePath, validation = "Authored prefab and material references created; scene validation pending."
            }, true));
            Debug.Log("Story clue assets built: " + Prefabs.Count + " clue prefabs, " + Models.Count + " PBR model sources. Scene: " + ScenePath);
        }

        [Serializable] private class BuildReport { public int cluePrefabs, itemAssets, texturedModels; public string scene, validation; }

        private static void ConfigureTextures()
        {
            foreach (string path in Directory.GetFiles(Root, "*.png", SearchOption.AllDirectories).Select(p => p.Replace('\\', '/')))
            {
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                bool normal = path.Contains("_normal");
                bool linear = normal || path.Contains("_metallic") || path.Contains("_roughness") || path.Contains("metallic_smoothness");
                importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.sRGBTexture = !linear;
                importer.alphaIsTransparency = !linear;
                importer.maxTextureSize = 2048;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                if (path.Contains("/Documents/"))
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.spritePixelsPerUnit = 100;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                }
                importer.SaveAndReimport();
            }
        }

        private static void ImportModel(string name)
        {
            string folder = Root + "/" + name;
            var material = NewMaterial(name + "_PBR");
            material.SetTexture("_BaseMap", LoadTexture(folder + "/texture_0_base_color.png"));
            material.SetTexture("_BumpMap", LoadTexture(folder + "/texture_0_normal.png"));
            material.SetTexture("_MetallicGlossMap", LoadTexture(folder + "/metallic_smoothness.png"));
            material.SetFloat("_Smoothness", 1);
            material.SetFloat("_BumpScale", .65f);
            material.EnableKeyword("_NORMALMAP"); material.EnableKeyword("_METALLICSPECGLOSSMAP");
            var importer = AssetImporter.GetAtPath(folder + "/" + name + ".fbx") as ModelImporter;
            if (importer == null) throw new FileNotFoundException(name + " FBX was not imported");
            importer.isReadable = true; importer.importAnimation = false;
            foreach (var embedded in AssetDatabase.LoadAllAssetsAtPath(importer.assetPath).OfType<Material>())
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(embedded), material);
            importer.SaveAndReimport();
            Models[name] = AssetDatabase.LoadAssetAtPath<GameObject>(folder + "/" + name + ".fbx");
            Materials[name] = material;
        }

        private static Texture2D LoadTexture(string path)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null) throw new FileNotFoundException(path);
            return texture;
        }

        private static Material NewMaterial(string name)
        {
            var path = Output + "/Materials/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, path); }
            return mat;
        }

        private static Material Surface(string name, string textureName, Color color, bool transparent = false)
        {
            if (Materials.TryGetValue(name, out var cached)) return cached;
            var mat = NewMaterial(name); mat.SetColor("_BaseColor", color); mat.SetFloat("_Smoothness", .18f);
            mat.SetTexture("_BaseMap", !string.IsNullOrEmpty(textureName) ? LoadTexture(Authored + "/Textures/" + textureName + ".png") : null);
            mat.SetFloat("_Cull", (float)CullMode.Off);
            if (transparent)
            {
                mat.SetFloat("_AlphaClip", 1); mat.SetFloat("_Cutoff", .15f);
                mat.EnableKeyword("_ALPHATEST_ON"); mat.renderQueue = (int)RenderQueue.AlphaTest;
                mat.SetOverrideTag("RenderType", "TransparentCutout");
            }
            Materials[name] = mat; EditorUtility.SetDirty(mat); return mat;
        }

        private static void BasicMaterials()
        {
            Surface("Hanji", "Hanji", Color.white);
            Surface("Wood", "WoodGrain", Color.white);
            Surface("DarkIron", "InspectorCloth", new Color(.12f, .14f, .15f));
            var brass = Surface("Brass", "Hanji", new Color(.69f, .47f, .17f));
            brass.SetFloat("_Metallic", .7f); brass.SetFloat("_Smoothness", .4f);
            Surface("BlueCloth", "WifeBlueCloth", Color.white);
            Surface("MagistrateCloth", "MagistrateLining", Color.white);
            Surface("InspectorCloth", "InspectorCloth", Color.white);
            Surface("BojagiPattern", "BojagiPattern", Color.white);
            Surface("WifeSleeve", "WifeSleeve", Color.white, true);
            Surface("WifeFragment", "WifeFragment", Color.white, true);
            Surface("FamilyMark", "FamilyMark", Color.white, true);
            Surface("SistersMark", "SistersMark", Color.white, true);
            Surface("SistersInscription", "SistersInscription", Color.white, true);
            Surface("WaxSeal", "WaxSeal", Color.white, true);
            foreach (var name in new[] { "BloodPool", "BloodSmear", "HeadWound", "AshOverBlood", "CandlestickDust" }) Surface(name, name, Color.white, true);
        }

        private static void CreateItem(Entry e)
        {
            string path = Output + "/Items/" + e.id + ".asset";
            var item = AssetDatabase.LoadAssetAtPath<DiscoveryItem>(path);
            if (item == null) { item = ScriptableObject.CreateInstance<DiscoveryItem>(); AssetDatabase.CreateAsset(item, path); }
            var data = new SerializedObject(item);
            data.FindProperty("itemId").stringValue = e.id;
            data.FindProperty("displayName").stringValue = e.title;
            data.FindProperty("description").stringValue = e.description;
            if (!string.IsNullOrEmpty(e.document)) data.FindProperty("image").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(Authored + "/Documents/" + e.id + ".png");
            data.ApplyModifiedPropertiesWithoutUndo(); Items[e.id] = item;
        }

        private static GameObject CreateClue(Entry e)
        {
            var root = new GameObject(e.id);
            if (!string.IsNullOrEmpty(e.document)) { Document(root.transform, e.document); return root; }
            switch (e.id)
            {
                case "CL004":
                    Box(root.transform,"Door Frame",new Vector3(0,.12f,0),new Vector3(.055f,.30f,.055f),Materials["Wood"]);
                    Box(root.transform,"Latch",new Vector3(.04f,.15f,0),new Vector3(.14f,.025f,.025f),Materials["DarkIron"]);
                    Quad(root.transform,"Dried Blood Under Cloth",new Vector3(.02f,.157f,.017f),new Vector2(.06f,.10f),Materials["BloodSmear"],Quaternion.Euler(90,0,0));
                    Cloth(root.transform,"Caught Lining",new Vector3(.035f,.17f,.025f),new Vector2(.07f,.11f),Materials["MagistrateCloth"],Quaternion.Euler(65,0,12));
                    break;
                case "CL006":
                    var pendant=Model(root.transform,"FamilyPendant",.13f,true);
                    ProjectMark(root.transform,pendant,"Engraved Family Mark",.34f,new Vector2(.032f,.032f),Materials["FamilyMark"]);
                    break;
                case "CL008": Testimony(root.transform,"Innkeeper",Materials["Hanji"]); break;
                case "CL009":
                    var bundle = Model(root.transform,"BojagiBundle",.27f,false);
                    // A shared pattern makes the witness description visually verifiable.
                    var clothMaterial=Object.Instantiate(Materials["BojagiBundle"]); clothMaterial.name="Bojagi_SharedPattern";
                    clothMaterial.SetTexture("_BaseMap", LoadTexture(Authored+"/Textures/BojagiPattern.png"));
                    var saved=Save(clothMaterial,Output+"/Materials/Bojagi_SharedPattern.mat");
                    foreach(var r in bundle.GetComponentsInChildren<Renderer>()) r.sharedMaterials=r.sharedMaterials.Select(_=>saved).ToArray();
                    WaxFragment(root.transform,new Vector3(.07f,.012f,.09f));
                    break;
                case "CL010":
                    Model(root.transform,"SewingKit",.25f,false);
                    Quad(root.transform,"Repaired Blue Sleeve",new Vector3(.18f,.005f,0),new Vector2(.15f,.23f),Materials["WifeSleeve"],Quaternion.identity);
                    Thread(root.transform,"Matching Cream Stitches",new[]{new Vector3(.13f,.008f,-.01f),new Vector3(.17f,.008f,.015f),new Vector3(.21f,.008f,-.005f)},.0008f,Materials["Hanji"]);
                    break;
                case "CL012":
                    var weapon=Model(root.transform,"BrassCandlestick",.28f,true);
                    ProjectMark(root.transform,weapon,"Blood On Base",.11f,new Vector2(.09f,.065f),Materials["BloodSmear"]);
                    Thread(root.transform,"Blue Thread",new[]{new Vector3(-.02f,.012f,.035f),new Vector3(.01f,.017f,.045f),new Vector3(.045f,.009f,.02f)},.0012f,Materials["BlueCloth"]);
                    Thread(root.transform,"Hair",new[]{new Vector3(.045f,.013f,-.02f),new Vector3(.03f,.012f,.01f),new Vector3(.06f,.01f,.04f)},.0005f,Materials["DarkIron"]);
                    break;
                case "CL013":
                    var ornament=Model(root.transform,"SistersNorigae",.16f,true);
                    ProjectMark(root.transform,ornament,"Reverse Name Inscription",.52f,new Vector2(.024f,.012f),Materials["SistersInscription"],true);
                    break;
                case "CL016": Cloth(root.transform,"Inspectors Torn Sleeve",Vector3.zero,new Vector2(.10f,.15f),Materials["InspectorCloth"],Quaternion.identity); break;
                case "CL017":
                    Quad(root.transform,"First Impact",new Vector3(-.027f,.002f,0),new Vector2(.075f,.07f),Materials["HeadWound"],Quaternion.identity);
                    Quad(root.transform,"Second Impact",new Vector3(.035f,.003f,.015f),new Vector2(.055f,.06f),Materials["HeadWound"],Quaternion.identity);
                    break;
                case "CL018": Quad(root.transform,"Matching Torn Blue Fragment",Vector3.zero,new Vector2(.15f,.23f),Materials["WifeFragment"],Quaternion.identity); break;
                case "CL019":
                    Box(root.transform,"Table Surface",new Vector3(0,-.015f,0),new Vector3(.45f,.03f,.3f),Materials["Wood"]);
                    Quad(root.transform,"Missing Candlestick Dust Ring",new Vector3(-.10f,.002f,0),new Vector2(.15f,.15f),Materials["CandlestickDust"],Quaternion.identity);
                    var candle=Model(root.transform,"BrassCandlestick",.28f,true);candle.transform.localPosition=Vector3.right*.1f;
                    break;
                case "CL020":
                    Quad(root.transform,"Blood Layer",Vector3.up*.001f,new Vector2(.40f,.4f),Materials["BloodPool"],Quaternion.identity);
                    Quad(root.transform,"Ash Above Blood",Vector3.up*.0025f,new Vector2(.34f,.35f),Materials["AshOverBlood"],Quaternion.identity);
                    Cloth(root.transform,"Brown Fibres",new Vector3(.13f,.004f,-.05f),new Vector2(.023f,.045f),Materials["MagistrateCloth"],Quaternion.identity);
                    break;
                case "CL021":
                    Thread(root.transform,"Broken Cord Left",new[]{new Vector3(-.13f,.005f,0),new Vector3(-.08f,.009f,.04f),new Vector3(-.018f,.005f,.008f)},.002f,Materials["Hanji"]);
                    Thread(root.transform,"Broken Cord Right",new[]{new Vector3(.025f,.005f,.008f),new Vector3(.07f,.01f,-.03f),new Vector3(.13f,.005f,.04f)},.002f,Materials["Hanji"]);
                    WaxFragment(root.transform,new Vector3(-.015f,.004f,.008f));
                    Document(root.transform,"DocumentInventory",new Vector3(0,.002f,.20f));
                    break;
                case "CL022": Testimony(root.transform,"Village Witness",Materials["BlueCloth"]); break;
                default: throw new InvalidOperationException("No clue visual: "+e.id);
            }
            return root;
        }

        private static void Document(Transform parent,string id,Vector3 position=default)
        {
            var mat=NewMaterial(id+"_Paper");mat.SetTexture("_BaseMap",LoadTexture(Authored+"/Documents/"+id+".png"));
            mat.SetFloat("_Smoothness",.05f);mat.SetFloat("_Cull",0);mat.SetFloat("_AlphaClip",1);mat.SetFloat("_Cutoff",.4f);mat.EnableKeyword("_ALPHATEST_ON");
            Quad(parent,"Document "+id,position,new Vector2(.22f,.33f),mat,Quaternion.identity);
        }

        private static void Testimony(Transform parent,string name,Material mat)
        {
            // Review-only physical marker: the actual testimony text is in the linked DiscoveryItem and JSON.
            Box(parent,name+" testimony marker",new Vector3(0,.04f,0),new Vector3(.18f,.08f,.13f),mat);
        }

        private static GameObject Model(Transform parent,string name,float maxSize,bool upright)
        {
            var go=Object.Instantiate(Models[name]);go.name=name;go.transform.SetParent(parent,false);
            go.transform.localPosition=Vector3.zero;
            foreach(var r in go.GetComponentsInChildren<Renderer>())r.sharedMaterials=r.sharedMaterials.Select(_=>Materials[name]).ToArray();
            var bounds=BoundsOf(go);
            if(upright)
            {
                if(bounds.size.x>bounds.size.y && bounds.size.x>bounds.size.z)go.transform.localRotation=Quaternion.Euler(0,0,90)*go.transform.localRotation;
                else if(bounds.size.z>bounds.size.y)go.transform.localRotation=Quaternion.Euler(90,0,0)*go.transform.localRotation;
                bounds=BoundsOf(go);
            }
            float size=Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z);
            go.transform.localScale*=maxSize/Mathf.Max(size,.00001f);
            bounds=BoundsOf(go);
            go.transform.position+=new Vector3(parent.position.x-bounds.center.x,parent.position.y-bounds.min.y,parent.position.z-bounds.center.z);
            return go;
        }

        private static Bounds BoundsOf(GameObject root)
        {
            var renderers=root.GetComponentsInChildren<Renderer>();
            if(renderers.Length==0)return new Bounds(root.transform.position,Vector3.one*.01f);
            var b=renderers[0].bounds;foreach(var r in renderers.Skip(1))b.Encapsulate(r.bounds);return b;
        }

        private static void ProjectMark(Transform parent,GameObject model,string name,float height,Vector2 size,Material mat,bool reverse=false)
        {
            // Project each vertex onto the actual model; a free-floating quad cannot carry comparison evidence.
            var bounds=BoundsOf(model);
            var outward=bounds.size.x<bounds.size.z ? Vector3.right : Vector3.forward;
            if(reverse)outward=-outward;
            var tangent=Vector3.Cross(Vector3.up,outward).normalized;
            var center=new Vector3(bounds.center.x,bounds.min.y+bounds.size.y*height,bounds.center.z);
            var colliders=new List<MeshCollider>();
            foreach(var filter in model.GetComponentsInChildren<MeshFilter>())
            {
                var collider=filter.gameObject.AddComponent<MeshCollider>();collider.sharedMesh=filter.sharedMesh;colliders.Add(collider);
            }
            const int n=10;var vertices=new Vector3[(n+1)*(n+1)];var uvs=new Vector2[vertices.Length];var valid=new bool[vertices.Length];var triangles=new List<int>();
            try
            {
                Physics.SyncTransforms();
                for(int y=0;y<=n;y++)for(int x=0;x<=n;x++)
                {
                    int i=y*(n+1)+x;float u=x/(float)n,v=y/(float)n;
                    var point=center+tangent*((u-.5f)*size.x)+Vector3.up*((v-.5f)*size.y);
                    var ray=new Ray(point+outward*.5f,-outward);float nearest=2;RaycastHit best=default;
                    foreach(var collider in colliders)if(collider.Raycast(ray,out var hit,1f)&&hit.distance<nearest){nearest=hit.distance;best=hit;valid[i]=true;}
                    vertices[i]=parent.InverseTransformPoint(valid[i]?best.point+best.normal*.00045f:point);uvs[i]=new Vector2(u,v);
                }
                for(int y=0;y<n;y++)for(int x=0;x<n;x++)
                {
                    int i=y*(n+1)+x;
                    if(valid[i]&&valid[i+1]&&valid[i+n+2])triangles.AddRange(new[]{i,i+1,i+n+2});
                    if(valid[i]&&valid[i+n+2]&&valid[i+n+1])triangles.AddRange(new[]{i,i+n+2,i+n+1});
                }
                var mesh=new Mesh{name=name,vertices=vertices,uv=uvs,triangles=triangles.ToArray()};mesh.RecalculateNormals();mesh.RecalculateBounds();
                MeshObject(parent,name,Vector3.zero,Quaternion.identity,mesh,mat);
            }
            finally{foreach(var collider in colliders)Object.DestroyImmediate(collider);}
        }

        private static GameObject Box(Transform parent,string name,Vector3 pos,Vector3 scale,Material mat)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(parent,false);go.transform.localPosition=pos;go.transform.localScale=scale;
            go.GetComponent<Renderer>().sharedMaterial=mat;return go;
        }

        private static GameObject Quad(Transform parent,string name,Vector3 pos,Vector2 size,Material mat,Quaternion rotation)
        {
            var mesh=new Mesh {name=name};
            mesh.vertices=new[]{new Vector3(-size.x/2,0,-size.y/2),new Vector3(-size.x/2,0,size.y/2),new Vector3(size.x/2,0,size.y/2),new Vector3(size.x/2,0,-size.y/2)};
            mesh.uv=new[]{new Vector2(0,0),new Vector2(0,1),new Vector2(1,1),new Vector2(1,0)};mesh.triangles=new[]{0,1,2,0,2,3};mesh.RecalculateNormals();mesh.RecalculateBounds();
            return MeshObject(parent,name,pos,rotation,mesh,mat);
        }

        private static GameObject Cloth(Transform parent,string name,Vector3 pos,Vector2 size,Material mat,Quaternion rotation)
        {
            const int n=12;var vertices=new Vector3[(n+1)*(n+1)];var uvs=new Vector2[vertices.Length];var triangles=new List<int>();
            for(int y=0;y<=n;y++)for(int x=0;x<=n;x++)
            {
                int i=y*(n+1)+x;float u=x/(float)n,v=y/(float)n;
                vertices[i]=new Vector3((u-.5f)*size.x,.004f*Mathf.Sin(u*13+v*4),(v-.5f)*size.y);uvs[i]=new Vector2(u,v);
                if(x<n&&y<n){triangles.AddRange(new[]{i,i+n+1,i+n+2,i,i+n+2,i+1});}
            }
            var mesh=new Mesh{name=name,vertices=vertices,uv=uvs,triangles=triangles.ToArray()};mesh.RecalculateNormals();mesh.RecalculateBounds();
            return MeshObject(parent,name,pos,rotation,mesh,mat);
        }

        private static GameObject MeshObject(Transform parent,string name,Vector3 pos,Quaternion rotation,Mesh mesh,Material mat)
        {
            var saved=Save(mesh,Output+"/Meshes/"+activeMeshPrefix+"_"+(meshIndex++).ToString("D2")+".asset");
            var go=new GameObject(name);go.transform.SetParent(parent,false);go.transform.localPosition=pos;go.transform.localRotation=rotation;
            go.AddComponent<MeshFilter>().sharedMesh=saved;go.AddComponent<MeshRenderer>().sharedMaterial=mat;return go;
        }

        private static void Thread(Transform parent,string name,Vector3[] points,float radius,Material mat)
        {
            for(int i=1;i<points.Length;i++)
            {
                var go=GameObject.CreatePrimitive(PrimitiveType.Cylinder);go.name=name+" "+i;go.transform.SetParent(parent,false);
                var d=points[i]-points[i-1];go.transform.localPosition=(points[i]+points[i-1])*.5f;go.transform.localRotation=Quaternion.FromToRotation(Vector3.up,d.normalized);go.transform.localScale=new Vector3(radius*2,d.magnitude*.5f,radius*2);go.GetComponent<Renderer>().sharedMaterial=mat;
                Object.DestroyImmediate(go.GetComponent<Collider>());
            }
        }

        private static void WaxFragment(Transform parent,Vector3 pos)
        {
            var wax=Surface("WaxBody","Hanji",new Color(.48f,.09f,.07f));
            Box(parent,"Broken Wax Body",pos,new Vector3(.026f,.004f,.021f),wax);
            Quad(parent,"Matching Seal Fragment",pos+Vector3.up*.0022f,new Vector2(.026f,.021f),Materials["WaxSeal"],Quaternion.identity);
        }

        private static void AddBoundsCollider(GameObject root)
        {
            var b=BoundsOf(root);var c=root.AddComponent<BoxCollider>();c.center=root.transform.InverseTransformPoint(b.center);
            c.size=new Vector3(Mathf.Max(b.size.x,.02f),Mathf.Max(b.size.y,.015f),Mathf.Max(b.size.z,.02f));
        }

        private static void AddInspection(GameObject root,DiscoveryItem item)
        {
            var inspect=root.GetComponent<InspectableObject>()??root.AddComponent<InspectableObject>();
            var data=new SerializedObject(inspect);data.FindProperty("item").objectReferenceValue=item;data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static T Save<T>(T created,string path) where T:Object
        {
            created.name=Path.GetFileNameWithoutExtension(path);
            var existing=AssetDatabase.LoadAssetAtPath<T>(path);
            if(existing!=null)
            {
                if(existing is Mesh targetMesh && created is Mesh sourceMesh)
                {
                    targetMesh.Clear();targetMesh.indexFormat=sourceMesh.indexFormat;targetMesh.vertices=sourceMesh.vertices;targetMesh.normals=sourceMesh.normals;targetMesh.uv=sourceMesh.uv;
                    targetMesh.subMeshCount=sourceMesh.subMeshCount;
                    for(int i=0;i<sourceMesh.subMeshCount;i++)targetMesh.SetTriangles(sourceMesh.GetTriangles(i),i);
                    targetMesh.bounds=sourceMesh.bounds;targetMesh.name=created.name;targetMesh.UploadMeshData(false);
                }
                else EditorUtility.CopySerialized(created,existing);
                Object.DestroyImmediate(created);EditorUtility.SetDirty(existing);return existing;
            }
            AssetDatabase.CreateAsset(created,path);return created;
        }

        private static void CreateSupportingAssets()
        {
            foreach(var name in Models.Keys)
            {
                activeMeshPrefix="Support_"+name;meshIndex=0;
                var root=new GameObject(name+"_Textured");
                float size=name=="InstrumentCase"?1.1f:name=="KitchenKnife"?.30f:name=="BrassCandlestick"?.28f:.22f;
                Model(root.transform,name,size,name=="BrassCandlestick"||name=="SistersNorigae"||name=="FamilyPendant");
                AddBoundsCollider(root);PrefabUtility.SaveAsPrefabAsset(root,Output+"/Prefabs/"+root.name+".prefab");Object.DestroyImmediate(root);
            }
            activeMeshPrefix="Support";meshIndex=0;
            var papers=new GameObject("DocumentBundle");
            for(int i=0;i<6;i++)
            {
                var p=Quad(papers.transform,"Hanji sheet "+i,new Vector3(.003f*(i%2),i*.001f,0),new Vector2(.22f,.33f),Materials["Hanji"],Quaternion.Euler(0,i*2,0));
            }
            Thread(papers.transform,"Bundle Cord",new[]{new Vector3(-.12f,.008f,0),new Vector3(.12f,.008f,0)},.002f,Materials["InspectorCloth"]);
            WaxFragment(papers.transform,new Vector3(0,.01f,0));
            AddBoundsCollider(papers);PrefabUtility.SaveAsPrefabAsset(papers,Output+"/Prefabs/DocumentBundle.prefab");Object.DestroyImmediate(papers);
            var cloth=new GameObject("Bojagi_Unwrapped");Cloth(cloth.transform,"Patterned cotton",Vector3.zero,new Vector2(.42f,.42f),Materials["BojagiPattern"],Quaternion.identity);AddBoundsCollider(cloth);PrefabUtility.SaveAsPrefabAsset(cloth,Output+"/Prefabs/Bojagi_Unwrapped.prefab");Object.DestroyImmediate(cloth);
            // Keep references to already available historical props instead of copying external meshes.
            var reused=new Dictionary<string,string>{
                {"Brazier","Assets/Naganeupseong/Prefabs/Prop/Fire_pot01a.prefab"},
                {"StorageChest","Assets/Naganeupseong/Prefabs/Prop/Pantry_Chest.prefab"},
                {"SmallTable","Assets/Naganeupseong/Prefabs/Prop/Small_Dining_Table.prefab"},
                {"Jar","Assets/Naganeupseong/Prefabs/Prop/Jar01a.prefab"},
                {"LaundryBasket","Assets/Naganeupseong/Prefabs/Prop/Basket01a.prefab"}};
            foreach(var pair in reused)
            {
                var source=AssetDatabase.LoadAssetAtPath<GameObject>(pair.Value);if(source==null)continue;
                var go=(GameObject)PrefabUtility.InstantiatePrefab(source);go.name=pair.Key+"_Reused";
                PrefabUtility.SaveAsPrefabAsset(go,Output+"/Prefabs/"+go.name+".prefab");Object.DestroyImmediate(go);
            }
        }

        private static void CreateCorpse()
        {
            activeMeshPrefix="Corpse";meshIndex=0;
            var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SampleMultiplayer/Prefabs/MerchantRobe/SM_Marchant_Male_Corpse_Prone.prefab");
            if(source==null)throw new FileNotFoundException("Existing prone corpse prefab missing.");
            var posed=Object.Instantiate(source);posed.transform.position=Vector3.zero;
            var result=new GameObject("InspectorCorpse_Clues");
            var head=posed.GetComponentsInChildren<Transform>().First(t=>t.name=="b_Head").position;
            var hand=posed.GetComponentsInChildren<Transform>().First(t=>t.name=="b_R_Hand").position;
            foreach(var skin in posed.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mesh=new Mesh{name="Corpse_"+skin.name};skin.BakeMesh(mesh);
                var vertices=mesh.vertices;var matrix=skin.transform.localToWorldMatrix;
                for(int i=0;i<vertices.Length;i++)vertices[i]=matrix.MultiplyPoint3x4(vertices[i]);
                mesh.vertices=vertices;mesh.RecalculateNormals();mesh.RecalculateBounds();
                var go=MeshObject(result.transform,skin.name,Vector3.zero,Quaternion.identity,mesh,skin.sharedMaterials.First());
                go.GetComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;
                go.AddComponent<MeshCollider>().sharedMesh=go.GetComponent<MeshFilter>().sharedMesh;
            }
            Object.DestroyImmediate(posed);
            var b=BoundsOf(result);var offset=new Vector3(-b.center.x,-b.min.y,-b.center.z);
            foreach(Transform t in result.transform)t.localPosition+=offset;
            head+=offset;hand+=offset;
            var wounds=Object.Instantiate(Prefabs["CL017"],result.transform);wounds.name="CL017_HeadWounds";
            wounds.transform.localPosition=head+Vector3.up*.055f;
            var fragment=Object.Instantiate(Prefabs["CL018"],result.transform);fragment.name="CL018_ClothInHand";
            fragment.transform.localScale=Vector3.one*.36f;fragment.transform.localPosition=hand+Vector3.up*.012f;
            Physics.SyncTransforms();
            // The robe can cover the hand bone; place the small fragment on the visible surface, not inside it.
            var handRay=new Ray(hand+Vector3.up,Vector3.down);float nearestHand=2f;RaycastHit handHit=default;bool foundHand=false;
            foreach(var collider in result.GetComponentsInChildren<MeshCollider>())
                if(collider.Raycast(handRay,out var hit,2f)&&hit.distance<nearestHand){nearestHand=hit.distance;handHit=hit;foundHand=true;}
            if(foundHand)fragment.transform.localPosition=handHit.point+Vector3.up*.012f;
            // The original prefab is a scene pose reference. The derived body is static and has no Animator.
            var blood=Quad(result.transform,"Floor Blood",new Vector3(head.x,.002f,head.z),new Vector2(.5f,.4f),Materials["BloodPool"],Quaternion.identity);
            PrefabUtility.SaveAsPrefabAsset(result,Output+"/Prefabs/InspectorCorpse_Clues.prefab");Object.DestroyImmediate(result);
        }

        private static void RenderIcons(Catalog catalog)
        {
            foreach(var entry in catalog.entries)
            {
                if(!string.IsNullOrEmpty(entry.document))continue;
                var texture=RenderPrefab(Prefabs[entry.id],512);
                string path=Output+"/Icons/"+entry.id+".png";File.WriteAllBytes(path,texture.EncodeToPNG());Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;importer.mipmapEnabled=false;importer.SaveAndReimport();
                var so=new SerializedObject(Items[entry.id]);so.FindProperty("image").objectReferenceValue=AssetDatabase.LoadAssetAtPath<Sprite>(path);so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static Texture2D RenderPrefab(GameObject prefab,int size)
        {
            var preview=new PreviewRenderUtility();var go=Object.Instantiate(prefab);
            try
            {
                preview.AddSingleGO(go);var b=BoundsOf(go);float extent=Mathf.Max(b.size.x,b.size.y,b.size.z,.05f);
                preview.camera.orthographic=true;preview.camera.orthographicSize=extent*.77f;
                preview.camera.nearClipPlane=.001f;preview.camera.farClipPlane=100;
                preview.camera.transform.position=b.center+new Vector3(1,1.65f,1.45f).normalized*extent*4;
                preview.camera.transform.LookAt(b.center);preview.camera.backgroundColor=new Color(.16f,.19f,.20f);preview.camera.clearFlags=CameraClearFlags.SolidColor;
                preview.lights[0].intensity=1.3f;preview.lights[0].transform.rotation=Quaternion.Euler(45,35,0);preview.lights[1].intensity=.65f;preview.ambientColor=new Color(.38f,.38f,.38f);
                preview.BeginStaticPreview(new Rect(0,0,size,size));preview.Render(true);return preview.EndStaticPreview();
            }
            finally { preview.Cleanup(); }
        }

        private static void CreateScene(Catalog catalog)
        {
            var previous=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
            try
            {
                RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.43f,.46f,.50f);
                var light=new GameObject("Soft Key Light").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.35f;light.transform.rotation=Quaternion.Euler(48,-30,0);light.shadows=LightShadows.Soft;
                var ground=Box(null,"Review Floor",new Vector3(0,-.08f,-1),new Vector3(18,.15f,18),Surface("ReviewFloor",null,new Color(.14f,.18f,.20f)));
                var group=new GameObject("24 Story Clues");var targets=new List<Transform>();
                for(int i=0;i<catalog.entries.Length;i++)
                {
                    var entry=catalog.entries[i];float x=(i%6-2.5f)*1.55f;float z=(1.5f-i/6)*1.65f;
                    Box(group.transform,entry.id+" Display",new Vector3(x,.30f,z),new Vector3(1.32f,.6f,1.22f),Surface("DisplayStand","InspectorCloth",new Color(.27f,.28f,.27f)));
                    var obj=(GameObject)PrefabUtility.InstantiatePrefab(Prefabs[entry.id],scene);obj.transform.SetParent(group.transform);obj.transform.position=new Vector3(x,.615f,z);targets.Add(obj.transform);
                    var label=new GameObject(entry.id+" Label");label.transform.SetParent(group.transform);label.transform.position=new Vector3(x-.57f,.46f,z-.618f);
                    var text=label.AddComponent<TextMesh>();text.text=entry.id+"\n"+EnglishName(entry.id);text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");text.fontSize=50;text.characterSize=.018f;text.color=new Color(.91f,.84f,.65f);label.GetComponent<MeshRenderer>().sharedMaterial=text.font.material;
                }
                var extra=new GameObject("Supporting Props");
                var supportNames=new[]{"InspectorCorpse_Clues","InstrumentCase_Textured","KitchenKnife_Textured","DocumentBundle","Bojagi_Unwrapped","Brazier_Reused","StorageChest_Reused","SmallTable_Reused","Jar_Reused","LaundryBasket_Reused"};
                for(int i=0;i<supportNames.Length;i++)
                {
                    var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Output+"/Prefabs/"+supportNames[i]+".prefab");if(prefab==null)continue;
                    var obj=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);obj.transform.SetParent(extra.transform);obj.transform.position=new Vector3((i%5-2)*2.3f,.02f,-5.3f-i/5*1.5f);
                    if(supportNames[i].EndsWith("_Reused"))
                    {
                        var b=BoundsOf(obj);float max=Mathf.Max(b.size.x,b.size.y,b.size.z);obj.transform.localScale*=.8f/Mathf.Max(.001f,max);
                        b=BoundsOf(obj);obj.transform.position+=new Vector3(0,.02f-b.min.y,0);
                    }
                }
                var camera=new GameObject("Main Camera",typeof(Camera),typeof(AudioListener),typeof(ClueShowcaseViewer));camera.tag="MainCamera";
                camera.transform.position=new Vector3(8,10,-11);camera.transform.LookAt(new Vector3(0,.2f,-.5f));
                var cam=camera.GetComponent<Camera>();cam.fieldOfView=46;cam.nearClipPlane=.03f;cam.farClipPlane=100;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.09f,.12f,.14f);cam.cullingMask=1<<30;
                // Layers isolate the review camera from the user's currently open scene during additive authoring.
                foreach(var rootObject in scene.GetRootGameObjects())foreach(var child in rootObject.GetComponentsInChildren<Transform>(true))child.gameObject.layer=30;
                light.cullingMask=1<<30;
                var viewer=camera.GetComponent<ClueShowcaseViewer>();viewer.catalog=catalog.entries.Select(e=>Items[e.id]).ToArray();viewer.displayTargets=targets.ToArray();
                EditorSceneManager.SaveScene(scene,ScenePath);
                Directory.CreateDirectory("Artifacts/StoryClues");
                var rt=new RenderTexture(1920,1200,24);cam.targetTexture=rt;cam.Render();var old=RenderTexture.active;RenderTexture.active=rt;
                var image=new Texture2D(1920,1200,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1920,1200),0,0);image.Apply();File.WriteAllBytes("Artifacts/StoryClues/Overview.png",image.EncodeToPNG());
                Object.DestroyImmediate(image);RenderTexture.active=old;cam.targetTexture=null;rt.Release();Object.DestroyImmediate(rt);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene,true);
                UnityEngine.SceneManagement.SceneManager.SetActiveScene(previous);
            }
        }

        private static string EnglishName(string id)
        {
            var names=new[]{"Old Death Record","Secret Report","Burned Testimony","Caught Lining","Wanted Notice","Family Pendant","Private Summons","Innkeeper Testimony","Wax On Bojagi","Repaired Sleeve","Burned Identity Note","Bloodied Candlestick","Sisters Ornament","Inspectors Reply","Secret Petition","Inspectors Sleeve","Two Head Wounds","Cloth In Hand","Missing Candlestick","Ash Over Blood","Broken Seal Cord","Child Witness","Investigation Draft","Witness Statement"};
            return names[int.Parse(id.Substring(2))-1];
        }

        [MenuItem("Mumi/Story Clues/Validate Assets")]
        public static void ValidateAssets()
        {
            var catalog=JsonUtility.FromJson<Catalog>(File.ReadAllText(Authored+"/Data/clue-catalog.json"));
            int validated=0;var failures=new List<string>();
            foreach(var entry in catalog.entries)
            {
                var path=Output+"/Prefabs/"+entry.id+"_"+EnglishName(entry.id)+".prefab";
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if(prefab==null){failures.Add(entry.id+": missing prefab");continue;}
                var inspect=prefab.GetComponent<InspectableObject>();
                if(inspect==null||inspect.Item==null||inspect.Item.Id!=entry.id)failures.Add(entry.id+": invalid inspection data");
                if(inspect!=null&&inspect.Item!=null&&inspect.Item.Image==null)failures.Add(entry.id+": missing image");
                if(prefab.GetComponentsInChildren<Collider>().Length==0)failures.Add(entry.id+": missing collider");
                foreach(var renderer in prefab.GetComponentsInChildren<Renderer>())foreach(var mat in renderer.sharedMaterials)
                    if(mat==null||mat.shader==null||mat.shader.name.Contains("Error"))failures.Add(entry.id+": invalid material");
                foreach(var filter in prefab.GetComponentsInChildren<MeshFilter>())
                {
                    var mesh=filter.sharedMesh;
                    if(mesh==null){failures.Add(entry.id+": missing mesh");continue;}
                    foreach(var vertex in mesh.vertices)
                        if(float.IsNaN(vertex.x)||float.IsInfinity(vertex.x)||float.IsNaN(vertex.y)||float.IsInfinity(vertex.y)||float.IsNaN(vertex.z)||float.IsInfinity(vertex.z)) {failures.Add(entry.id+": invalid vertex");break;}
                    if(mesh.triangles.Length==0)failures.Add(entry.id+": empty mesh");
                }
                validated++;
            }
            var corpse=AssetDatabase.LoadAssetAtPath<GameObject>(Output+"/Prefabs/InspectorCorpse_Clues.prefab");
            if(corpse==null||corpse.GetComponentsInChildren<InspectableObject>().Length!=2)failures.Add("Corpse inspection points missing");
            int reachable=0;
            if(corpse!=null)
            {
                var instance=Object.Instantiate(corpse);instance.transform.position=new Vector3(0,100,0);
                try
                {
                    Physics.SyncTransforms();
                    foreach(var inspection in instance.GetComponentsInChildren<InspectableObject>())
                    {
                        var collider=inspection.GetComponent<Collider>();if(collider==null)continue;
                        var ray=new Ray(collider.bounds.center+Vector3.up,Vector3.down);
                        if(Physics.Raycast(ray,out var hit,2f,~0,QueryTriggerInteraction.Collide)&&hit.collider.GetComponentInParent<InspectableObject>()==inspection)reachable++;
                    }
                }
                finally{Object.DestroyImmediate(instance);}
                if(reachable!=2)failures.Add("Corpse inspection raycasts reachable: "+reachable+"/2");
            }
            var report=new ValidationReport{cluesValidated=validated,corpsePointsReachable=reachable,failures=failures.ToArray(),sceneExists=File.Exists(ScenePath)};
            File.WriteAllText("Artifacts/StoryClues/unity-validation.json",JsonUtility.ToJson(report,true));
            if(failures.Count>0)throw new InvalidOperationException(string.Join("\n",failures));
            Debug.Log("Story clue validation passed: 24 prefabs, images, stable IDs, colliders, materials, finite mesh vertices and two corpse inspection points.");
        }

        [Serializable]private class ValidationReport{public int cluesValidated,corpsePointsReachable;public string[] failures;public bool sceneExists;}

        [MenuItem("Mumi/Story Clues/Render Detail Previews")]
        public static void RenderDetails()
        {
            foreach(var name in new[]{"InspectorCorpse_Clues","InstrumentCase_Textured","KitchenKnife_Textured","SewingKit_Textured"})
            {
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Output+"/Prefabs/"+name+".prefab");
                var image=RenderPrefab(prefab,1024);File.WriteAllBytes("Artifacts/StoryClues/"+name+".png",image.EncodeToPNG());Object.DestroyImmediate(image);
            }
        }

        [MenuItem("Mumi/Story Clues/Open Showcase")]
        public static void OpenShowcase()
        {
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            EditorSceneManager.OpenScene(ScenePath);
        }
    }
}
