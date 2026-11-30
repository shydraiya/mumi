using System.Collections.Generic;
using UnityEngine;

namespace Mumi.SampleMultiplayer
{
    [DefaultExecutionOrder(1001)]
    public sealed class EpilogueDirector : MonoBehaviour
    {
        private RoundSession session;
        private PrologueStage stage;
        private GameObject root;
        private Camera camera;
        private bool active;
        private static readonly Vector3 ExitDirection=new Vector3(-7,0,-4);
        private readonly GameObject[] actors=new GameObject[4],escorts=new GameObject[2];
        private readonly List<AnimatorOverrideController> overrides=new List<AnimatorOverrideController>();
        private readonly Dictionary<Camera,bool> cameras=new Dictionary<Camera,bool>();
        private readonly Dictionary<AudioListener,bool> listeners=new Dictionary<AudioListener,bool>();
        private readonly Dictionary<Renderer,bool> chiefRenderers=new Dictionary<Renderer,bool>();
#if UNITY_EDITOR
        private RoundSnapshot preview;
        public void Preview(RoundSnapshot snapshot){preview=snapshot;}
        public void EndPreview(){preview=null;Cleanup();}
#endif
        private float Elapsed
        {
            get
            {
#if UNITY_EDITOR
                if(preview!=null)return preview.epilogueElapsed;
#endif
                return session.EpilogueLineElapsed;
            }
        }
        private void Awake()=>session=GetComponent<RoundSession>();
        private void LateUpdate()
        {
            var view=session.View;
#if UNITY_EDITOR
            if(preview!=null)view=preview;
#endif
            if(view?.phase!=RoundPhase.Epilogue || view.epilogue==null || view.loading || session.IsSceneLoading){Cleanup();return;}
            if(stage==null)stage=FindFirstObjectByType<PrologueStage>();if(stage==null)return;
            if(!active)Begin();
            foreach(var other in FindObjectsByType<Camera>(FindObjectsSortMode.None))if(other!=camera)
            {if(!cameras.ContainsKey(other))cameras[other]=other.enabled;other.enabled=false;}
            foreach(var listener in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))if(listener.gameObject!=camera.gameObject)
            {if(!listeners.ContainsKey(listener))listeners[listener]=listener.enabled;listener.enabled=false;}
            camera.transform.SetPositionAndRotation(stage.gatherCamera.position,stage.gatherCamera.rotation);
            camera.fieldOfView=58;
            for(int role=0;role<4;role++)
            {
                int departure=-1;for(int i=0;i<=view.epilogueStep && i<view.epilogue.lines.Length;i++)if(view.epilogue.lines[i].escortRole==role)departure=i;
                float progress=departure<0?0:departure<view.epilogueStep?1:Mathf.Clamp01(Elapsed/Mathf.Max(.1f,view.epilogue.lines[departure].minimumSeconds));
                var actor=actors[role];if(actor==null)continue;
                var start=stage.playerMarks[role].position;var direction=ExitDirection;var position=start+direction*progress;
                actor.transform.position=Ground(position);actor.transform.rotation=progress>0?Quaternion.LookRotation(direction):stage.playerMarks[role].rotation;
                actor.SetActive(progress<.99f);SetMotion(actor,progress>0 && progress<1,view.paused);
            }
            var current=view.epilogue.At(view.epilogueStep);bool walking=current!=null && current.escortRole>=0;
            float time=walking?Mathf.Clamp01(Elapsed/Mathf.Max(.1f,current.minimumSeconds)):0;
            for(int i=0;i<escorts.Length;i++)
            {
                if(escorts[i]==null)continue;escorts[i].SetActive(walking && time<.99f);
                if(!walking)continue;
                var actor=actors[current.escortRole];var side=Vector3.Cross(Vector3.up,ExitDirection.normalized)*(i==0?-.65f:.65f);
                escorts[i].transform.position=Ground(actor.transform.position+side);
                escorts[i].transform.rotation=actor.transform.rotation;SetMotion(escorts[i],true,view.paused);
            }
            if(walking && time<.99f)
            {
                var actor=actors[current.escortRole];
                var target=actor.transform.position+Vector3.up*.55f;
                var position=actor.transform.position+ExitDirection.normalized*5+Vector3.up*2.5f;
                float blend=Mathf.SmoothStep(0,1,Elapsed/.55f);
                camera.transform.position=Vector3.Lerp(stage.gatherCamera.position,position,blend);
                camera.transform.rotation=Quaternion.Slerp(stage.gatherCamera.rotation,Quaternion.LookRotation(target-position),blend);
                camera.fieldOfView=Mathf.Lerp(58,52,blend);
            }
        }
        private Vector3 Ground(Vector3 position)
        {if(Terrain.activeTerrain!=null)position.y=Terrain.activeTerrain.SampleHeight(position)+Terrain.activeTerrain.transform.position.y;return position;}
        private static void SetMotion(GameObject go,bool walking,bool paused)
        {
            foreach(var animator in go.GetComponentsInChildren<Animator>())
            {
                animator.speed=paused?0:1;
                foreach(var parameter in animator.parameters)
                {
                    if(parameter.name=="Speed" && parameter.type==AnimatorControllerParameterType.Float)animator.SetFloat("Speed",walking?.45f:0);
                    if(parameter.name=="Grounded" && parameter.type==AnimatorControllerParameterType.Bool)animator.SetBool("Grounded",true);
                }
            }
        }
        private void Begin()
        {
            active=true;root=new GameObject("Epilogue Cast");
            var cameraObject=new GameObject("Epilogue Camera");cameraObject.transform.SetParent(root.transform);camera=cameraObject.AddComponent<Camera>();
            if(Camera.main!=null)camera.CopyFrom(Camera.main);camera.targetTexture=null;camera.fieldOfView=58;camera.depth=100;cameraObject.AddComponent<AudioListener>();
            for(int role=0;role<4;role++)
            {
                var source=session.settings.roles[role].playerPrefab.GetComponentInChildren<Animator>();
                actors[role]=Instantiate(source.gameObject,root.transform);actors[role].name="Epilogue Role "+role;
                foreach(var collider in actors[role].GetComponentsInChildren<Collider>())collider.enabled=false;
            }
            var facing=stage.lookAt.position-stage.chiefEnd.position;facing.y=0;
            var chief=Instantiate(stage.chiefPrefab,stage.chiefEnd.position,Quaternion.LookRotation(facing),root.transform);
            foreach(var collider in chief.GetComponentsInChildren<Collider>())collider.enabled=false;
            if(stage.villageChief!=null)foreach(var renderer in stage.villageChief.GetComponentsInChildren<Renderer>())
            {chiefRenderers[renderer]=renderer.enabled;renderer.enabled=false;}
            for(int i=0;i<2;i++)
            {
                if(stage.escortPrefab==null)continue;
                escorts[i]=Instantiate(stage.escortPrefab,root.transform);escorts[i].name="Epilogue Escort "+i;
                foreach(var collider in escorts[i].GetComponentsInChildren<Collider>())collider.enabled=false;
                var animator=escorts[i].GetComponentInChildren<Animator>();
                if(animator!=null && animator.runtimeAnimatorController!=null && stage.escortWalk!=null)
                {
                    var controller=new AnimatorOverrideController(animator.runtimeAnimatorController);var pairs=new List<KeyValuePair<AnimationClip,AnimationClip>>();controller.GetOverrides(pairs);
                    for(int p=0;p<pairs.Count;p++)pairs[p]=new KeyValuePair<AnimationClip,AnimationClip>(pairs[p].Key,stage.escortWalk);
                    controller.ApplyOverrides(pairs);animator.runtimeAnimatorController=controller;overrides.Add(controller);
                }
            }
        }
        private void Cleanup()
        {
            if(!active)return;
            foreach(var pair in cameras)if(pair.Key!=null)pair.Key.enabled=pair.Value;cameras.Clear();
            foreach(var pair in listeners)if(pair.Key!=null)pair.Key.enabled=pair.Value;listeners.Clear();
            foreach(var pair in chiefRenderers)if(pair.Key!=null)pair.Key.enabled=pair.Value;chiefRenderers.Clear();
            foreach(var controller in overrides)if(controller!=null)Destroy(controller);overrides.Clear();
            if(root!=null){root.SetActive(false);Destroy(root);}root=null;camera=null;stage=null;active=false;
        }
        private void OnDisable()=>Cleanup();
    }
}
