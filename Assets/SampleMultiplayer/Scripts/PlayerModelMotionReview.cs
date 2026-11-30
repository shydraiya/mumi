using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Mumi.SampleMultiplayer
{
    // Review-scene component only; not attached to playable prefabs.
    [RequireComponent(typeof(Animator))]
    public sealed class PlayerModelMotionReview:MonoBehaviour
    {
        private static readonly string[] Names={"Idle","Walk","Run","Jump","Fall","Land"};
        private Animator animator;
        private Vector3 anchor;
        private float started;
        private int selected=-1;
        public string Motion=>Names[Mathf.Max(0,selected)];
        private void OnEnable(){animator=GetComponent<Animator>();anchor=transform.localPosition;Select(0);}
        public void Select(int index){selected=Mathf.Clamp(index,0,5);started=Time.time;animator.Play(Names[selected],0,0);}
        private void Update()
        {
#if ENABLE_INPUT_SYSTEM
            if(Keyboard.current!=null){var keys=new[]{Key.Digit1,Key.Digit2,Key.Digit3,Key.Digit4,Key.Digit5,Key.Digit6};for(int i=0;i<keys.Length;i++)if(Keyboard.current[keys[i]].wasPressedThisFrame)Select(i);}
#endif
            if(Time.time-started>3)Select((selected+1)%6);
        }
        private void LateUpdate(){float t=Mathf.Clamp01((Time.time-started)/.4f);float y=selected==3?Mathf.Sin(t*Mathf.PI*.5f)*.7f:selected==4?Mathf.Cos(t*Mathf.PI*.5f)*.7f:0;transform.localPosition=anchor+Vector3.up*y;}
        private void OnGUI(){if(transform.position.x<0){GUI.color=Color.white;GUI.Label(new Rect(20,20,700,30),"Meshy character motion review   1 Idle / 2 Walk / 3 Run / 4 Jump / 5 Fall / 6 Land");GUI.Label(new Rect(20,48,700,30),"Current: "+Motion+"   (automatic cycle every 3 seconds)");}}
    }
}
