using System;
using UnityEngine;

namespace Mumi.SampleMultiplayer
{
    [RequireComponent(typeof(RoundSession))]
    public sealed class RoundSoundPlayer : MonoBehaviour
    {
        private RoundSession session;
        private AudioSource localSource;
        private float nextInspection;
        private void Awake()
        {
            session=GetComponent<RoundSession>();
            localSource=gameObject.AddComponent<AudioSource>();
            localSource.playOnAwake=false;localSource.spatialBlend=0;
        }

        public AudioClip InspectionClip(string id)
        {
            var settings=session.settings;
            if(settings==null || string.IsNullOrEmpty(id))return null;
            switch(id)
            {
                case "ST_MAGISTRATE_LETTERS": case "VL_FAMILY_RECORD": case "VL_INSPECTOR_REPLY":
                case "SC_OFFICE_BRIBERY": case "SC_ILLEGAL_TAX": case "SC_PAST_MURDER":
                    return settings.paperInspectSound;
                case "ST_MAGISTRATE_BLOOD": case "VL_WRAPPED_OBJECT":
                    return settings.clothInspectSound;
                case "VL_RETURN_TRAIL": case "VL_PURSUIT_TRACES":
                    return settings.traceInspectSound;
                default:return settings.objectInspectSound;
            }
        }

        public void PlayInspection(string id)
        {
            if(Time.unscaledTime<nextInspection)return;
            var clip=InspectionClip(id);if(clip==null)return;
            nextInspection=Time.unscaledTime+.2f;
            localSource.PlayOneShot(clip,session.settings.effectsVolume);
        }

        public void ObserveSnapshot(RoundSnapshot before,RoundSnapshot after)
        {
            // Suppress starting items, reconnect snapshots and other players' discoveries.
            if(before==null || after==null || before.slot!=after.slot || after.slot<0 ||
                before.epoch!=after.epoch || (after.phase!=RoundPhase.InvestigationDiscussion2 && !(after.solo && after.phase==RoundPhase.Investigation1)))return;
            foreach(var entry in after.found??Array.Empty<RoundEvidenceView>())
            {
                if(!entry.owned || Array.Exists(before.found??Array.Empty<RoundEvidenceView>(),e=>e.id==entry.id&&e.owned))continue;
                var clip=session.settings.evidencePickupSound;
                if(clip!=null)localSource.PlayOneShot(clip,session.settings.effectsVolume*.65f);
                break;
            }
        }

        public void PlayDoor(bool open,Vector3 position)
        {
            var settings=session.settings;if(settings==null)return;
            var clip=open?settings.doorOpenSound:settings.doorCloseSound;if(clip==null)return;
            var emitter=new GameObject("Door sound");emitter.transform.position=position;
            var source=emitter.AddComponent<AudioSource>();source.playOnAwake=false;
            source.spatialBlend=1;source.rolloffMode=AudioRolloffMode.Linear;
            source.minDistance=1.2f;source.maxDistance=12;source.dopplerLevel=0;
            source.volume=settings.effectsVolume;source.clip=clip;source.Play();
            Destroy(emitter,clip.length+.1f);
        }

        private void OnDestroy(){if(localSource!=null)Destroy(localSource);}
    }
}
