using UnityEngine;

namespace Mumi.SampleMultiplayer
{
    public sealed class RoundSceneEntry : MonoBehaviour
    {
        public GameObject sessionPrefab;
        public Camera preview;
        private void Awake(){if(RoundSession.Instance==null && sessionPrefab!=null)Instantiate(sessionPrefab);}
        private void LateUpdate()
        {
            if(preview==null)return;
            var session=RoundSession.Instance;
            bool player=session!=null && session.Manager.IsConnectedClient && session.Manager.LocalClient?.PlayerObject!=null;
            preview.enabled=!player;
            var listener=preview.GetComponent<AudioListener>();if(listener!=null)listener.enabled=!player;
        }
    }
}
