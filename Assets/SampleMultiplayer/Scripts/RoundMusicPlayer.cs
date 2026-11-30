using UnityEngine;

namespace Mumi.SampleMultiplayer
{
    // Lives with the persistent session so scene loads do not restart the playlist.
    [RequireComponent(typeof(RoundSession))]
    public sealed class RoundMusicPlayer : MonoBehaviour
    {
        private AudioSource source;
        private RoundSession session;
        private int currentGroup=-1, nextTrack;
        private bool applicationPaused;

        public static int MusicGroup(RoundPhase phase)
        {
            switch(phase)
            {
                case RoundPhase.SuspicionVote:
                case RoundPhase.FinalVote: return 1;
                case RoundPhase.Epilogue:
                case RoundPhase.Reveal: return 2;
                default: return 0;
            }
        }

        private void Awake()
        {
            session=GetComponent<RoundSession>();
            source=gameObject.AddComponent<AudioSource>();
            source.playOnAwake=false;
            source.spatialBlend=0;
            source.ignoreListenerPause=false;
        }

        private void Update()=>Refresh(session.settings,session.View);

        public void Refresh(RoundSettings settings,RoundSnapshot snapshot)
        {
            int group=snapshot==null || settings==null ? -1 : MusicGroup(snapshot.phase);
            if(group!=currentGroup)
            {
                source.Stop();source.clip=null;source.loop=false;
                currentGroup=group;
                // Reserved tracks remain silent until assigned in RoundSettings.
                if(group==1 || group==2)
                {
                    source.clip=group==1?settings.votingMusic:settings.epilogueMusic;
                    source.loop=true;
                    if(source.clip!=null)source.Play();
                }
                if(group==-1)nextTrack=0;
            }
            if(settings!=null)source.volume=settings.musicVolume;
            if(group!=0 || applicationPaused || AudioListener.pause || source.isPlaying)return;
            var tracks=settings.investigationMusic;
            if(tracks==null || tracks.Length==0)return;
            for(int attempt=0;attempt<tracks.Length;attempt++)
            {
                var clip=tracks[nextTrack%tracks.Length];
                nextTrack=(nextTrack+1)%tracks.Length;
                if(clip==null)continue;
                source.clip=clip;source.Play();break;
            }
        }

        private void OnApplicationPause(bool paused)=>applicationPaused=paused;
        private void OnDestroy(){if(source!=null)Destroy(source);}
    }
}
