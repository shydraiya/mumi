using System.Linq;
using UnityEngine;

namespace Mumi.SampleMultiplayer
{
    [DefaultExecutionOrder(1010)]
    public sealed class SoloInvestigationActors : MonoBehaviour
    {
        private RoundSession session;
        private GameObject root;
        private void Awake()=>session=GetComponent<RoundSession>();
        private void LateUpdate()
        {
            var view=session.View;
            bool available=session.SoloMode && view!=null && (view.phase==RoundPhase.Investigation1 || view.phase==RoundPhase.Discussion1 || view.phase==RoundPhase.SuspicionVote) && !view.loading && !session.IsSceneLoading;
            if(!available){if(root!=null){root.SetActive(false);Destroy(root);}root=null;return;}
            if(root!=null)return;
            var stage=FindFirstObjectByType<PrologueStage>();if(stage==null)return;
            root=new GameObject("Solo Investigation · 사또 아내 기생");
            foreach(var dialogue in session.settings.soloRoleDialogues)
            {
                if(dialogue==null || dialogue.soloRole<0 || dialogue.soloRole>=4)continue;
                int role=dialogue.soloRole;var mark=stage.playerMarks[role];
                var actor=new GameObject("Solo NPC · "+dialogue.displayName);actor.transform.SetParent(root.transform,false);actor.transform.SetPositionAndRotation(mark.position,mark.rotation);
                var source=session.settings.roles[role].playerPrefab.GetComponentInChildren<Animator>();
                var visual=Instantiate(source.gameObject,actor.transform);visual.transform.localPosition=Vector3.zero;visual.transform.localRotation=Quaternion.identity;
                foreach(var collider in visual.GetComponentsInChildren<Collider>())collider.enabled=false;
                foreach(var pickup in visual.GetComponentsInChildren<RoundEvidencePickup>())pickup.ApplyCollected(view.collected);
                foreach(var animator in visual.GetComponentsInChildren<Animator>()){animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;foreach(var parameter in animator.parameters)if(parameter.name=="Grounded"&&parameter.type==AnimatorControllerParameterType.Bool)animator.SetBool("Grounded",true);}
                var zone=actor.AddComponent<CapsuleCollider>();zone.isTrigger=true;zone.height=1.75f;zone.center=Vector3.up*.875f;zone.radius=.32f;
                actor.AddComponent<NpcDialogueActor>().dialogue=dialogue;
                if(role==0)
                {
                    var blood=session.settings.FindEvidence("ST_MAGISTRATE_BLOOD",false)?.item;
                    if(blood!=null){var hem=new GameObject("Magistrate clothing blood");hem.transform.SetParent(actor.transform,false);hem.transform.localPosition=Vector3.up*.45f;var box=hem.AddComponent<BoxCollider>();box.isTrigger=true;box.size=new Vector3(1,.6f,1);hem.AddComponent<InspectableObject>().Configure(blood,box);}
                }
            }
            var reply=session.settings.FindEvidence("VL_INSPECTOR_REPLY",false)?.item;
            if(reply!=null && session.settings.soloReplyPrefab!=null)
            {
                var clue=new GameObject("Solo · 기생 곁의 어사 답신");clue.transform.SetParent(root.transform,false);
                var position=stage.playerMarks[3].position+new Vector3(1,0,-1.2f);position.y=Terrain.activeTerrain.SampleHeight(position)+Terrain.activeTerrain.transform.position.y+.08f;clue.transform.position=position;
                var visual=Instantiate(session.settings.soloReplyPrefab,clue.transform);visual.transform.localPosition=Vector3.zero;
                foreach(var c in visual.GetComponentsInChildren<Collider>())c.enabled=false;
                foreach(var i in visual.GetComponentsInChildren<InspectableObject>())i.enabled=false;
                foreach(var p in visual.GetComponentsInChildren<RoundEvidencePickup>())Destroy(p);
                var bounds=visual.GetComponentsInChildren<Renderer>().Select(r=>r.bounds).Aggregate((a,b)=>{a.Encapsulate(b);return a;});visual.transform.localScale*=.4f/Mathf.Max(bounds.size.x,bounds.size.z);
                bounds=visual.GetComponentsInChildren<Renderer>().Select(r=>r.bounds).Aggregate((a,b)=>{a.Encapsulate(b);return a;});visual.transform.position+=new Vector3(position.x-bounds.center.x,position.y-bounds.min.y,position.z-bounds.center.z);
                var box=clue.AddComponent<BoxCollider>();box.isTrigger=true;box.center=Vector3.up*.08f;box.size=new Vector3(.55f,.24f,.55f);clue.AddComponent<InspectableObject>().Configure(reply,box);clue.AddComponent<RoundEvidencePickup>().itemId=reply.Id;
                clue.GetComponent<RoundEvidencePickup>().ApplyCollected(view.collected);
            }
            Physics.SyncTransforms();
        }
    }
}
