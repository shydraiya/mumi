using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class ValleyVillageSetup
    {
        public const string RootName="Valley Village";
        private const string AssetsRoot="Assets/SampleMultiplayer/ValleyMap";
        private static readonly Vector2[] MountainTrail={new Vector2(0,6),new Vector2(2,12),new Vector2(8,19),new Vector2(8,24),new Vector2(3,30),new Vector2(-2,35),new Vector2(0,40)};
        private static TerrainData terrainData;
        private static Transform generated;
        private static readonly List<VillagePlace> places=new List<VillagePlace>();
        private static readonly List<Vector2[]> paths=new List<Vector2[]>();

        [MenuItem("Mumi/Valley Map/Build Compact Village")]
        public static void Build()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Exit Play mode first.");
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=RoundFlowSetup.VillagePath || scene.isDirty)throw new InvalidOperationException("Open a saved, clean Village scene first.");
            var archive=scene.GetRootGameObjects().FirstOrDefault(g=>g.name=="Original Scene Archive");
            var original=scene.GetRootGameObjects().FirstOrDefault(g=>g.name=="map")??archive?.transform.Find("map")?.gameObject;
            if(original==null)throw new InvalidOperationException("Original map archive is missing.");
            var sourceTerrain=original.GetComponentInChildren<Terrain>(true);
            var sources=new[]{"Wooden_Bench_House_01","House_By_The_West_Gate_01","Bamboo_Rafter_House_01","Wooden_Bench_House_03"}
                .Select(name=>original.transform.Find(name).gameObject).ToArray();
            if(!AssetDatabase.IsValidFolder(AssetsRoot))AssetDatabase.CreateFolder("Assets/SampleMultiplayer","ValleyMap");
            var old=scene.GetRootGameObjects().FirstOrDefault(g=>g.name==RootName);if(old!=null)Object.DestroyImmediate(old);
            if(archive==null)archive=new GameObject("Original Scene Archive");
            foreach(var root in scene.GetRootGameObjects().ToArray())
            {
                if(root==archive || root.GetComponent<RoundSceneEntry>()!=null || root.name=="Village Preview" || root.GetComponent<ProvisionalEvidenceGroup>()!=null)continue;
                root.transform.SetParent(archive.transform,true);
            }
            archive.SetActive(false);
            generated=new GameObject(RootName).transform;places.Clear();paths.Clear();
            var layout=generated.gameObject.AddComponent<VillageLayout>();
            BuildTerrain(sourceTerrain.terrainData.terrainLayers,sourceTerrain.materialTemplate,layout);
            paths.Add(MountainTrail);paths.Add(new[]{new Vector2(0,-28),new Vector2(0,-12),new Vector2(0,6)});
            AddHouse(sources[0],"Couple House","couple","남편과 아내의 집",new Vector2(16,-1),0);
            AddHouse(sources[1],"Chief House","chief","촌장의 집",new Vector2(-16,9),180);
            AddHouse(sources[2],"Resident House A","resident-a","주민의 집 1",new Vector2(-13,-16),140);
            AddHouse(sources[3],"Resident House B","resident-b","주민의 집 2",new Vector2(14,-17),35);
            AddPlace("clearing","중앙 공터",new Vector2(0,0),new Vector2(0,-4));
            AddPlace("crime-scene","사건 현장 구역",new Vector2(10,21),new Vector2(8,19));
            AddPlace("rear-mountain","뒷산 산길",new Vector2(0,40),new Vector2(-2,35));
            PaintGround();
            BuildWell();BuildNature();BuildLighting();BuildLamps();
            layout.places=places.ToArray();layout.trail=MountainTrail.Select(p=>Point(p)+Vector3.up*.1f).ToArray();
            layout.boundaryWalls=BuildBoundaries();
            var settings=AssetDatabase.LoadAssetAtPath<RoundSettings>(RoundFlowSetup.Root+"/RoundSettings.asset");
            settings.spawnOrigin=new Vector3(0,.12f,-4);EditorUtility.SetDirty(settings);AssetDatabase.SaveAssetIfDirty(settings);
            VillageInvestigationSetup.Populate(layout,settings);
            var preview=scene.GetRootGameObjects().First(g=>g.name=="Village Preview").GetComponent<Camera>();
            preview.transform.position=new Vector3(0,2,-8);preview.transform.LookAt(new Vector3(0,1,7));
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();Physics.SyncTransforms();
            SceneView.lastActiveSceneView?.LookAt(new Vector3(0,3,5),Quaternion.Euler(52,0,0),55);
            Debug.Log("Compact valley built: four homes, central clearing, crime scene, rear trail, investigation evidence and NPCs; 60 x 75m boundary. Original scene archived.");
        }

        private static float Height(float x,float z)
        {
            float rear=5.5f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(15,42,z));
            float sides=27*Mathf.Pow(Mathf.Clamp01((Mathf.Abs(x)-25)/38),1.3f);
            float north=23*Mathf.Pow(Mathf.Clamp01((z-43)/27),1.2f);
            float south=20*Mathf.Pow(Mathf.Clamp01((-z-30)/33),1.3f);
            float edge=Mathf.Clamp01(Mathf.Max((Mathf.Abs(x)-25)/18,(z-40)/16,(-z-28)/18));
            return rear+sides+north+south+edge*(Mathf.PerlinNoise(x*.06f+22,z*.06f+7)*6);
        }
        private static Vector3 Point(Vector2 p)=>new Vector3(p.x,Height(p.x,p.y),p.y);
        private static void BuildTerrain(TerrainLayer[] layers,Material material,VillageLayout layout)
        {
            string path=AssetsRoot+"/ValleyTerrain.asset";terrainData=AssetDatabase.LoadAssetAtPath<TerrainData>(path);
            if(terrainData==null){terrainData=new TerrainData();AssetDatabase.CreateAsset(terrainData,path);}
            terrainData.heightmapResolution=257;terrainData.alphamapResolution=256;terrainData.baseMapResolution=512;terrainData.size=new Vector3(144,64,144);terrainData.terrainLayers=layers;
            var heights=new float[257,257];for(int z=0;z<257;z++)for(int x=0;x<257;x++)heights[z,x]=(1+Height(x/256f*144-72,z/256f*144-72))/64;
            terrainData.SetHeights(0,0,heights);EditorUtility.SetDirty(terrainData);
            var go=Terrain.CreateTerrainGameObject(terrainData);go.name="Valley Terrain";go.transform.SetParent(generated,false);go.transform.position=new Vector3(-72,-1,-72);
            layout.terrain=go.GetComponent<Terrain>();layout.terrain.materialTemplate=material;layout.terrain.heightmapPixelError=5;layout.terrain.basemapDistance=180;layout.terrain.drawInstanced=true;
        }
        private static float Distance(Vector2 p,Vector2 a,Vector2 b)
        {var delta=b-a;float t=Mathf.Clamp01(Vector2.Dot(p-a,delta)/Mathf.Max(.001f,delta.sqrMagnitude));return Vector2.Distance(p,a+delta*t);}
        private static void PaintGround()
        {
            var alpha=new float[256,256,2];
            for(int z=0;z<256;z++)for(int x=0;x<256;x++)
            {
                var p=new Vector2(x/255f*144-72,z/255f*144-72);float distance=p.magnitude-4.5f;
                foreach(var path in paths)for(int i=1;i<path.Length;i++)distance=Mathf.Min(distance,Distance(p,path[i-1],path[i])-1.3f);
                distance=Mathf.Min(distance,Vector2.Distance(p,new Vector2(10,21))-3.3f);
                float dirt=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.3f,1.4f,distance+Mathf.PerlinNoise(p.x*.7f+23,p.y*.7f+9)*.5f));
                alpha[z,x,0]=1-dirt;alpha[z,x,1]=dirt;
            }
            terrainData.SetAlphamaps(0,0,alpha);EditorUtility.SetDirty(terrainData);
        }
        private static Bounds BoundsOf(GameObject root)
        {
            var renderers=root.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.enabled).ToArray();var b=renderers[0].bounds;foreach(var r in renderers.Skip(1))b.Encapsulate(r.bounds);return b;
        }
        private static void AddHouse(GameObject source,string name,string key,string label,Vector2 target,float yaw)
        {
            var go=Object.Instantiate(source,generated);go.name=name;go.SetActive(true);go.transform.rotation=Quaternion.Euler(0,yaw,0);go.transform.localScale*=1.2f;
            var bounds=BoundsOf(go);var point=Point(target);go.transform.position+=new Vector3(point.x-bounds.center.x,point.y-bounds.min.y-.15f,point.z-bounds.center.z);
            foreach(var filter in go.GetComponentsInChildren<MeshFilter>(true))
            {
                var renderer=filter.GetComponent<MeshRenderer>();
                if(renderer==null || !renderer.enabled || filter.sharedMesh==null || filter.GetComponent<Collider>()!=null || filter.name.StartsWith("SM_Roof"))continue;
                var collider=filter.gameObject.AddComponent<MeshCollider>();collider.sharedMesh=filter.sharedMesh;
            }
            foreach(var door in go.GetComponentsInChildren<InteractiveDoor>(true))
                if(door.pairedDoor!=null && !door.pairedDoor.transform.IsChildOf(go.transform))door.pairedDoor=null;
            Physics.SyncTransforms();
            var doors=go.GetComponentsInChildren<InteractiveDoor>(true);
            foreach(var door in doors)
            {
                if(door.pairedDoor!=null)continue;
                var pair=doors.Where(d=>d!=door && d.pairedDoor==null && d.name.Substring(0,Mathf.Min(10,d.name.Length))==door.name.Substring(0,Mathf.Min(10,door.name.Length)))
                    .OrderBy(d=>Vector3.Distance(d.interactionCollider.bounds.center,door.interactionCollider.bounds.center)).FirstOrDefault();
                if(pair!=null && Vector3.Distance(pair.interactionCollider.bounds.center,door.interactionCollider.bounds.center)<.8f){door.pairedDoor=pair;pair.pairedDoor=door;}
            }
            var entrances=doors.Where(d=>d.name.StartsWith("SM_Door01i"));
            var entrance=entrances.OrderBy(d=>new Vector2(d.interactionCollider.bounds.center.x,d.interactionCollider.bounds.center.z).sqrMagnitude).First();
            var doorBounds=entrance.interactionCollider.bounds;
            if(entrance.pairedDoor!=null)doorBounds.Encapsulate(entrance.pairedDoor.interactionCollider.bounds);
            var inward=entrance.transform.right;inward.y=0;inward.Normalize();
            if(Vector3.Dot(inward,-doorBounds.center)<0)inward=-inward;
            var top=new Vector3(doorBounds.center.x,doorBounds.min.y+.01f,doorBounds.center.z)-inward*.15f;
            var bottom=top+inward*5;bottom.y=Height(bottom.x,bottom.z)+.015f;
            AddRamp(go.transform,bottom,top,1.6f);
            paths.Add(new[]{Vector2.zero,new Vector2(bottom.x,bottom.z),new Vector2(top.x,top.z)});
            AddPlace(key,label,target,new Vector2(bottom.x,bottom.z));
            var props=new[]{new Vector2(target.x+2,target.y-4),new Vector2(target.x-2,target.y-4)};
            for(int i=0;i<props.Length;i++)Prop(i==0?"Jars":"Wicker_Basket",Point(props[i]),Quaternion.Euler(0,yaw,0),go.transform);
        }
        private static void AddPlace(string key,string label,Vector2 anchor,Vector2 approach)
        {var go=new GameObject(label);go.transform.SetParent(generated,false);go.transform.position=Point(anchor);places.Add(new VillagePlace{key=key,label=label,anchor=go.transform,approach=Point(approach)+Vector3.up*.05f});}
        private static Material Mat(string name,Color color,float roughness=.1f)
        {
            string path=AssetsRoot+"/"+name+".mat";var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(material==null){material=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(material,path);}
            material.SetColor("_BaseColor",color);material.SetFloat("_Smoothness",roughness);EditorUtility.SetDirty(material);return material;
        }
        private static GameObject MeshObject(string name,Mesh mesh,Material material,Transform parent,bool collision=false)
        {
            var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));go.transform.SetParent(parent,false);go.GetComponent<MeshFilter>().sharedMesh=mesh;go.GetComponent<MeshRenderer>().sharedMaterial=material;
            if(collision)go.AddComponent<MeshCollider>().sharedMesh=mesh;return go;
        }
        private static void AddRamp(Transform parent,Vector3 bottom,Vector3 top,float width)
        {
            var side=Vector3.Cross((top-bottom).normalized,Vector3.up).normalized*width*.5f;
            var flat=bottom-top;flat.y=0;flat=top+flat.normalized*2;
            var lowerFlat=flat;lowerFlat.y=Height(flat.x,flat.z)-.05f;
            var lowerTop=top;lowerTop.y=Height(top.x,top.z)-.05f;
            var mesh=new Mesh{name="EntranceRamp"};
            mesh.vertices=new[]{bottom-side,bottom+side,flat-side,flat+side,top-side,top+side,lowerFlat-side,lowerFlat+side,lowerTop-side,lowerTop+side};
            mesh.triangles=new[]{0,1,2,1,3,2,2,3,4,3,5,4,0,2,6,2,4,6,4,8,6,1,7,3,3,7,5,5,7,9,4,5,8,5,9,8};mesh.RecalculateNormals();mesh.RecalculateBounds();
            mesh=SaveMesh(mesh,"Ramp-"+parent.name);
            var ramp=MeshObject("Low entrance ramp",mesh,Mat("EarthRamp",new Color(.27f,.23f,.17f)),parent,true).transform;
            ramp.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            ramp.localScale=new Vector3(1/parent.lossyScale.x,1/parent.lossyScale.y,1/parent.lossyScale.z);
        }
        private static Mesh SaveMesh(Mesh mesh,string name)
        {mesh.name=name;string path=AssetsRoot+"/"+name+".asset";var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(old!=null){EditorUtility.CopySerialized(mesh,old);Object.DestroyImmediate(mesh);return old;}AssetDatabase.CreateAsset(mesh,path);return mesh;}
        private static Mesh RockMesh(string name,int seed)
        {
            string path=AssetsRoot+"/"+name+".asset";var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(existing!=null)return existing;
            var random=new System.Random(seed);const int rings=6,segments=11;var vertices=new List<Vector3>();var triangles=new List<int>();
            for(int y=0;y<=rings;y++)for(int x=0;x<=segments;x++)
            {float phi=y/(float)rings*Mathf.PI,angle=x/(float)segments*Mathf.PI*2;float r=.88f+(float)random.NextDouble()*.24f;vertices.Add(new Vector3(Mathf.Sin(phi)*Mathf.Cos(angle),Mathf.Cos(phi),Mathf.Sin(phi)*Mathf.Sin(angle))*r);}
            for(int y=0;y<rings;y++)for(int x=0;x<segments;x++){int a=y*(segments+1)+x,b=a+segments+1;triangles.AddRange(new[]{a,a+1,b,a+1,b+1,b});}
            var mesh=new Mesh{name=name};mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,path);return mesh;
        }
        private static GameObject Shape(string name,PrimitiveType type,Transform parent,Vector3 position,Vector3 scale,Material material,bool collision=false)
        {
            var go=GameObject.CreatePrimitive(type);go.name=name;go.transform.SetParent(parent,false);go.transform.localPosition=position;go.transform.localScale=scale;go.GetComponent<Renderer>().sharedMaterial=material;
            if(!collision)Object.DestroyImmediate(go.GetComponent<Collider>());return go;
        }
        private static GameObject Prop(string name,Vector3 position,Quaternion rotation,Transform parent)
        {
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Naganeupseong/Prefabs/Prop/"+name+".prefab");if(asset==null)return null;
            var go=(GameObject)PrefabUtility.InstantiatePrefab(asset);go.transform.SetParent(parent,true);go.transform.SetPositionAndRotation(position,rotation);var b=BoundsOf(go);go.transform.position+=Vector3.up*(position.y-b.min.y);return go;
        }
        private static void BuildWell()
        {
            var well=new GameObject("Central well");well.transform.SetParent(generated,false);well.transform.position=Point(new Vector2(-3,0));
            var stone=Mat("Stone",new Color(.29f,.31f,.29f));var wood=Mat("WeatheredWood",new Color(.18f,.12f,.075f));
            var rock=RockMesh("ValleyRock",73);
            for(int i=0;i<14;i++){float a=i*Mathf.PI*2/14;var go=MeshObject("Well stone",rock,stone,well.transform,true);go.transform.localPosition=new Vector3(Mathf.Cos(a)*.8f,.35f,Mathf.Sin(a)*.8f);go.transform.localScale=new Vector3(.27f,.36f,.24f);}
            Shape("Dark well interior",PrimitiveType.Cylinder,well.transform,new Vector3(0,.02f,0),new Vector3(1.15f,.025f,1.15f),Mat("WellDark",new Color(.035f,.065f,.066f)));
            for(int i=-1;i<=1;i+=2)Shape("Well support",PrimitiveType.Cube,well.transform,new Vector3(i*1.05f,1.05f,0),new Vector3(.12f,2.1f,.12f),wood,true);
            Shape("Well cross beam",PrimitiveType.Cube,well.transform,new Vector3(0,2.1f,0),new Vector3(2.3f,.16f,.18f),wood);
            Shape("Well rope",PrimitiveType.Cylinder,well.transform,new Vector3(0,1.3f,0),new Vector3(.025f,.8f,.025f),wood);
            Prop("Low_Wooden_Bench",Point(new Vector2(-5,-3)),Quaternion.Euler(0,40,0),generated);
        }
        private static void BuildNature()
        {
            var forest=new GameObject("Pine forest and rocky valley").transform;forest.SetParent(generated,false);
            var bark=Mat("PineBark",new Color(.19f,.135f,.08f));var needle=Mat("PineNeedles",new Color(.16f,.25f,.15f));var needleLight=Mat("PineNeedlesLight",new Color(.21f,.31f,.18f));var stone=Mat("Stone",new Color(.29f,.31f,.29f));
            var rock=RockMesh("ValleyRock",73);var crown=RockMesh("PineCrown",17);var random=new System.Random(1729);
            for(int i=0;i<110;i++)
            {
                float x=(float)random.NextDouble()*110-55,z=(float)random.NextDouble()*117-45;
                if(Mathf.Abs(x)<23 && z<17 && z> -28)continue;
                var p=new Vector2(x,z);if(MountainTrail.Zip(MountainTrail.Skip(1),(a,b)=>Distance(p,a,b)).Min()<3.3f || Vector2.Distance(p,new Vector2(10,21))<6)continue;
                var tree=new GameObject("Mountain pine "+i).transform;tree.SetParent(forest,false);tree.position=Point(p);tree.localRotation=Quaternion.Euler(0,random.Next(360),0);
                float h=4.8f+(float)random.NextDouble()*2.8f;
                Shape("Trunk",PrimitiveType.Cylinder,tree,new Vector3(0,h*.34f,0),new Vector3(.3f,h*.34f,.3f),bark,true);
                for(int c=0;c<7;c++)
                {
                    bool upper=c<3;float angle=(upper?c/3f:(c-3)/4f)*Mathf.PI*2;var canopy=MeshObject("Pine canopy",crown,c%2==0?needle:needleLight,tree);
                    canopy.transform.localPosition=new Vector3(Mathf.Cos(angle)*(upper?.65f:1.1f),h*(upper?.88f:.70f)+(c%2)*.16f,Mathf.Sin(angle)*(upper?.65f:1.1f));
                    canopy.transform.localScale=new Vector3(upper?1.45f:1.8f,.65f+(float)random.NextDouble()*.25f,upper?1.4f:1.7f);
                    canopy.transform.localRotation=Quaternion.Euler(random.Next(-12,13),random.Next(360),random.Next(-8,9));
                    var branch=Shape("Branch",PrimitiveType.Cylinder,tree,new Vector3(Mathf.Cos(angle)*.65f,h*.68f,Mathf.Sin(angle)*.65f),new Vector3(.09f,.85f,.09f),bark);
                    branch.transform.localRotation=Quaternion.FromToRotation(Vector3.up,new Vector3(Mathf.Cos(angle),.55f,Mathf.Sin(angle)));
                }
            }
            for(int i=0;i<55;i++)
            {
                float side=i%2==0?-1:1;var p=i<35?new Vector2(side*(27+(float)random.NextDouble()*5),-28+(float)random.NextDouble()*72):new Vector2(-25+(float)random.NextDouble()*50,43+(float)random.NextDouble()*8);
                var go=MeshObject("Valley edge boulder",rock,stone,forest,true);go.transform.position=Point(p)+Vector3.up*.7f;
                go.transform.rotation=Quaternion.Euler(random.Next(35),random.Next(360),random.Next(25));go.transform.localScale=new Vector3(1.7f+(float)random.NextDouble()*2,1.8f+(float)random.NextDouble()*2,1.5f+(float)random.NextDouble()*2);
            }
            // Frame the bend without blocking the 3m investigation approach.
            foreach(var p in new[]{new Vector2(14,23),new Vector2(13,26),new Vector2(5,22)})
            {var go=MeshObject("Crime clearing rock",rock,stone,forest,true);go.transform.position=Point(p)+Vector3.up*.65f;go.transform.localScale=new Vector3(1.5f,1.2f,1.3f);}
        }
        private static void BuildLighting()
        {
            var sun=new GameObject("Cool evening light",typeof(Light)).GetComponent<Light>();sun.transform.SetParent(generated,false);sun.transform.rotation=Quaternion.Euler(32,225,0);sun.type=LightType.Directional;sun.color=new Color(.68f,.78f,1);sun.intensity=1.2f;sun.shadows=LightShadows.Soft;sun.shadowStrength=.7f;RenderSettings.sun=sun;
            RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=new Color(.4f,.47f,.52f);RenderSettings.ambientEquatorColor=new Color(.29f,.34f,.33f);RenderSettings.ambientGroundColor=new Color(.16f,.19f,.15f);
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogColor=new Color(.27f,.35f,.39f);RenderSettings.fogDensity=.008f;
            var sky=AssetDatabase.LoadAssetAtPath<Material>(AssetsRoot+"/ValleySky.mat");if(sky==null){sky=new Material(Shader.Find("Skybox/Procedural"));AssetDatabase.CreateAsset(sky,AssetsRoot+"/ValleySky.mat");}
            sky.SetColor("_SkyTint",new Color(.22f,.30f,.38f));sky.SetColor("_GroundColor",new Color(.12f,.16f,.16f));sky.SetFloat("_Exposure",.85f);sky.SetFloat("_SunSize",.015f);RenderSettings.skybox=sky;EditorUtility.SetDirty(sky);
        }
        private static void BuildLamps()
        {
            var wood=Mat("WeatheredWood",new Color(.18f,.12f,.075f));var glow=Mat("LanternGlow",new Color(1,.58f,.2f));glow.EnableKeyword("_EMISSION");glow.SetColor("_EmissionColor",new Color(2.5f,1.2f,.32f));
            var points=places.Where(p=>p.key=="couple" || p.key=="chief" || p.key.StartsWith("resident")).Select(p=>p.approach+Vector3.Cross(p.approach.normalized,Vector3.up)*1.6f).Concat(new[]{Point(new Vector2(-5,2)),Point(new Vector2(3,12)),Point(new Vector2(9,18))});
            foreach(var point in points)
            {
                var lamp=new GameObject("Warm guide lantern").transform;lamp.SetParent(generated,false);lamp.position=new Vector3(point.x,Height(point.x,point.z),point.z);
                Shape("Lantern post",PrimitiveType.Cube,lamp,new Vector3(0,.8f,0),new Vector3(.09f,1.6f,.09f),wood,true);
                Shape("Lantern light",PrimitiveType.Cube,lamp,new Vector3(0,1.55f,0),new Vector3(.22f,.3f,.22f),glow);
                Shape("Lantern roof",PrimitiveType.Cube,lamp,new Vector3(0,1.74f,0),new Vector3(.33f,.07f,.33f),wood);
                var light=new GameObject("Warm pool",typeof(Light)).GetComponent<Light>();light.transform.SetParent(lamp,false);light.transform.localPosition=Vector3.up*1.6f;light.type=LightType.Point;light.color=new Color(1,.58f,.25f);light.intensity=2.3f;light.range=8;light.shadows=LightShadows.None;
            }
        }
        private static BoxCollider[] BuildBoundaries()
        {
            var root=new GameObject("Invisible playable boundary").transform;root.SetParent(generated,false);var result=new List<BoxCollider>();
            foreach(var wall in new[]{new Vector4(-30,7.5f,1,77),new Vector4(30,7.5f,1,77),new Vector4(0,-30,61,1),new Vector4(0,45,61,1)})
            {var go=new GameObject("Collision boundary");go.transform.SetParent(root,false);go.transform.position=new Vector3(wall.x,20,wall.y);var collider=go.AddComponent<BoxCollider>();collider.size=new Vector3(wall.z,60,wall.w);result.Add(collider);}
            return result.ToArray();
        }
    }
}
