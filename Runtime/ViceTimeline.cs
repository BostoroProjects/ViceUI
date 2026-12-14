using UnityEngine;

namespace ViceEmporium.ViceUI
{
    // CSS delays define offsets on a common, unscaled clock.
    public sealed class ViceTimeline : MonoBehaviour
    {
        [SerializeField] ViceMotion[] clips;
        [SerializeField] bool paused;
        [SerializeField] float duration;
        Coroutine runner;
        public float Duration=>duration;
        public float Position {get;private set;}
        public bool Playing {get;private set;}
        public float Speed {get;set;}=1;

        public void Configure(ViceMotion[] motions,bool startPaused)
        {
            clips=motions;
            paused=startPaused;
            duration=0;
            foreach(var motion in clips)
            {
                motion.Manage();
                duration=Mathf.Max(duration,motion.Duration);
            }
        }
        void OnEnable()
        {
            if(!Application.isPlaying || clips==null)return;
            if(paused)Seek(0);else Play();
        }
        void OnDisable()=>Pause();
        public void Play()
        {
            Pause();
            Seek(Speed<0?duration:0);
            Resume();
        }
        public void Seek(float seconds)
        {
            Position=Mathf.Clamp(seconds,0,duration);
            foreach(var motion in clips)motion.Seek(Position);
        }
        public void Stop(){Pause();Seek(0);}
        public void Pause()
        {
            Playing=false;
            if(runner!=null)StopCoroutine(runner);
            runner=null;
        }
        public void Resume()
        {
            if(Playing||!isActiveAndEnabled)return;
            Playing=true;
            if(Application.isPlaying)runner=StartCoroutine(Run());
        }
        public void Advance(float delta)
        {
            if(!Playing)return;
            Seek(Position+delta*Speed);
            if((Speed>0&&Position>=duration)||(Speed<0&&Position<=0))Playing=false;
        }
        System.Collections.IEnumerator Run()
        {
            while(Playing)
            {
                yield return null;
                Advance(Time.unscaledDeltaTime);
            }
            runner=null;
        }
    }
}
