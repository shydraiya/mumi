using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Mumi.SampleMultiplayer
{
    [DefaultExecutionOrder(1000)]
    public sealed class PrologueDirector : MonoBehaviour
    {
        private RoundSession session;
        private PrologueStage stage;
        private Camera cinematicCamera;
        private GameObject chief;
        private Animator chiefAnimator;
        private RuntimeAnimatorController idleController;
        private AnimatorOverrideController runController;
        private readonly Dictionary<Renderer,bool> hiddenChief=new Dictionary<Renderer,bool>();
        private readonly Dictionary<Camera,bool> hiddenCameras=new Dictionary<Camera,bool>();
        private readonly Dictionary<AudioListener,bool> hiddenListeners=new Dictionary<AudioListener,bool>();
        private readonly List<GameObject> companions=new List<GameObject>();
        private SampleNetworkPlayer placedPlayer;
        private bool gathered;
        private void Awake()=>session=GetComponent<RoundSession>();

        private void LateUpdate()
        {
            var view=session.View;
            if(view?.phase!=RoundPhase.Prologue || view.loading || session.IsSceneLoading){Cleanup();return;}
            if(stage==null)stage=FindFirstObjectByType<PrologueStage>();
            if(stage==null)return;
            if(cinematicCamera==null)Begin();
            var local=session.Manager.LocalClient?.PlayerObject?.GetComponent<SampleNetworkPlayer>();
            if(local!=null)local.SetPrologueCamera(true);
            foreach(var camera in FindObjectsByType<Camera>(FindObjectsSortMode.None))
                if(camera!=cinematicCamera)
                {
                    if(!hiddenCameras.ContainsKey(camera))hiddenCameras[camera]=camera.enabled;
                    camera.enabled=false;
                }
            foreach(var listener in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
                if(listener.gameObject!=cinematicCamera.gameObject)
                {
                    if(!hiddenListeners.ContainsKey(listener))hiddenListeners[listener]=listener.enabled;
                    listener.enabled=false;
                }
            float elapsed=session.PrologueLineElapsed;
            bool assembly=view.prologueStep>=PrologueScript.GatherStep;
            if(assembly && (view.prologueStep>PrologueScript.GatherStep || elapsed>=.65f))
            {
                if(local!=null && placedPlayer!=local && view.slot>=0)
                {
                    int role=view.players[view.slot].role;
                    if(role>=0 && role<stage.playerMarks.Length && stage.playerMarks[role]!=null)
                    {var mark=stage.playerMarks[role];local.PlaceForPrologue(mark.position,mark.rotation);placedPlayer=local;}
                }
                if(!gathered){gathered=true;if(view.solo)CreateCompanions(view);}
            }
            float run=view.prologueStep==0?Mathf.Clamp01(elapsed/5f):1;
            chief.transform.position=Vector3.Lerp(stage.chiefStart.position,stage.chiefEnd.position,run);
            var terrain=Terrain.activeTerrain;
            if(terrain!=null){var p=chief.transform.position;p.y=terrain.SampleHeight(p)+terrain.transform.position.y;chief.transform.position=p;}
            Vector3 direction=run<1?stage.chiefEnd.position-chief.transform.position:stage.lookAt.position-chief.transform.position;
            direction.y=0;if(direction.sqrMagnitude>.001f)chief.transform.rotation=Quaternion.LookRotation(direction);
            if(chiefAnimator!=null)
            {
                var controller=run<1 && runController!=null?(RuntimeAnimatorController)runController:idleController;
                if(chiefAnimator.runtimeAnimatorController!=controller)chiefAnimator.runtimeAnimatorController=controller;
                chiefAnimator.speed=view.paused?0:1;
            }
            var cameraMark=assembly?stage.gatherCamera:stage.discoveryCamera;
            cinematicCamera.transform.SetPositionAndRotation(cameraMark.position,cameraMark.rotation);
            if(view.prologueStep==0)
                cinematicCamera.transform.rotation=Quaternion.LookRotation(Vector3.Lerp(chief.transform.position+Vector3.up*.35f,stage.lookAt.position,run*.65f)-cinematicCamera.transform.position);
        }

        private void Begin()
        {
            var cameraObject=new GameObject("Prologue Camera");cinematicCamera=cameraObject.AddComponent<Camera>();
            var reference=Camera.main;if(reference!=null)cinematicCamera.CopyFrom(reference);
            cinematicCamera.targetTexture=null;cinematicCamera.fieldOfView=58;cinematicCamera.depth=100;
            cameraObject.AddComponent<AudioListener>();
            chief=Instantiate(stage.chiefPrefab);chief.name="Prologue Chief";
            foreach(var collider in chief.GetComponentsInChildren<Collider>())collider.enabled=false;
            chiefAnimator=chief.GetComponentInChildren<Animator>();
            if(chiefAnimator!=null)
            {
                idleController=chiefAnimator.runtimeAnimatorController;chiefAnimator.applyRootMotion=false;
                chiefAnimator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                if(idleController!=null && stage.chiefRun!=null)
                {
                    runController=new AnimatorOverrideController(idleController);
                    var overrides=new List<KeyValuePair<AnimationClip,AnimationClip>>();runController.GetOverrides(overrides);
                    for(int i=0;i<overrides.Count;i++)overrides[i]=new KeyValuePair<AnimationClip,AnimationClip>(overrides[i].Key,stage.chiefRun);
                    runController.ApplyOverrides(overrides);
                }
            }
            if(stage.villageChief!=null)
                foreach(var renderer in stage.villageChief.GetComponentsInChildren<Renderer>())
                {hiddenChief[renderer]=renderer.enabled;renderer.enabled=false;}
        }

        private void CreateCompanions(RoundSnapshot view)
        {
            int localRole=view.players[view.slot].role;
            for(int role=0;role<4;role++)
            {
                if(role==localRole || stage.playerMarks[role]==null)continue;
                var animator=session.settings.roles[role].playerPrefab.GetComponentInChildren<Animator>();
                if(animator==null)continue;
                var visual=Instantiate(animator.gameObject,stage.playerMarks[role].position,stage.playerMarks[role].rotation);
                visual.name="Prologue Solo Companion "+role;companions.Add(visual);
            }
        }

        private void Cleanup()
        {
            if(cinematicCamera==null)return;
            foreach(var pair in hiddenCameras)if(pair.Key!=null)pair.Key.enabled=pair.Value;
            hiddenCameras.Clear();
            foreach(var pair in hiddenListeners)if(pair.Key!=null)pair.Key.enabled=pair.Value;
            hiddenListeners.Clear();
            session.Manager.LocalClient?.PlayerObject?.GetComponent<SampleNetworkPlayer>()?.SetPrologueCamera(false);
            foreach(var pair in hiddenChief)if(pair.Key!=null)pair.Key.enabled=pair.Value;
            hiddenChief.Clear();
            Destroy(cinematicCamera.gameObject);Destroy(chief);if(runController!=null)Destroy(runController);
            foreach(var companion in companions)if(companion!=null)Destroy(companion);
            companions.Clear();cinematicCamera=null;chief=null;placedPlayer=null;gathered=false;stage=null;
        }
        private void OnDisable()=>Cleanup();
    }
}
