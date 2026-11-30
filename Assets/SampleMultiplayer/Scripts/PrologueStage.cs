using UnityEngine;

namespace Mumi.SampleMultiplayer
{
    // Scene-authored markers can be moved with the crime scene without changing the script.
    public sealed class PrologueStage : MonoBehaviour
    {
        public GameObject chiefPrefab;
        public GameObject villageChief;
        public AnimationClip chiefRun;
        public GameObject escortPrefab;
        public AnimationClip escortWalk;
        public Transform chiefStart,chiefEnd,discoveryCamera,gatherCamera,lookAt;
        public Transform[] playerMarks=new Transform[4];
    }
}
