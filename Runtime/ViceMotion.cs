using UnityEngine;

namespace ViceEmporium.ViceUI
{
    public sealed class ViceMotion : MonoBehaviour
    {
        [System.Serializable] public struct Frame { public float x,y,sx,sy,alpha; public ViceTransform.Pose pose; }
        [SerializeField] ViceTransform affine;
        [System.Serializable] public class Track : Clock { public Frame[] frames; public Clock opacityClock; }
        [System.Serializable] public class Clock { public float seconds,delay; public bool loop,reverse,alternate,backwards,forwards,paused; public int repeats; public float lastCycle; }
        [SerializeField] Track track;
        [SerializeField] CanvasGroup group;
        [SerializeField] Vector2 origin;
        [SerializeField] UnityEngine.UI.RawImage paint;
        [SerializeField] Rect[] samples;
        [SerializeField] bool managed;
        [SerializeField] float initialAlpha;
        [SerializeField] Rect initialUV;
        [SerializeField] ViceTransform.Pose initialPose;
        bool restored;
        public static bool ReducedMotion {get;set;}
        public float Position {get;private set;}
        public bool Paused {get;private set;}
        public void Pause()=>Paused=true;
        public void Resume()=>Paused=false;
        public void Restart(){
            StopAllCoroutines();
            Paused=false;
            Seek(0);
            if(isActiveAndEnabled && !managed && Application.isPlaying) StartCoroutine(Play());
        }
        // Old prefabs and integer counts use a complete final cycle.
        static float FinalProgress(Clock c)=>c.lastCycle>0?c.lastCycle:1;
        static float Length(Clock c)=>c.loop?float.PositiveInfinity:
            Mathf.Max(0,c.delay+c.seconds*(Mathf.Max(1,c.repeats)-1+FinalProgress(c)));
        bool Independent=>track.opacityClock!=null && track.opacityClock.seconds>0;
        public float Duration=>Independent?Mathf.Max(Length(track),Length(track.opacityClock)):Length(track);
        public void ChangeTrack(Track value){
            if(value?.frames==null || value.frames.Length<2)return;
            track=value;
            restored=false;
            Seek(Position);
            if(isActiveAndEnabled && !managed && Application.isPlaying){
                StopAllCoroutines();
                StartCoroutine(Play());
            }
        }
        public void Manage()=>managed=true;

        public void ConfigurePaint(UnityEngine.UI.RawImage image,Rect[] tiles)
        {
            paint=image;
            initialUV=image.uvRect;
            samples=tiles;
            Sample(0);
        }
        public void Configure(Track animation,CanvasGroup opacity)
        {
            track=animation;
            affine=GetComponent<ViceTransform>();
            group=opacity;
            initialAlpha=group.alpha;
            if(affine) initialPose=affine.Current;
            origin=((RectTransform)transform).anchoredPosition;
        }
        void OnEnable()
        {
            if(!Application.isPlaying||managed||track==null)return;
            Paused=track.paused;
            Seek(0);
            StartCoroutine(Play());
        }
        void OnDisable()=>StopAllCoroutines();
        System.Collections.IEnumerator Play()
        {
            while(Position<Duration){
                yield return null;
                if(!Paused) Seek(Mathf.Min(Duration,Position+Time.unscaledDeltaTime));
            }
        }

        void Restore()
        {
            if(restored)return;
            restored=true;
            if(paint)paint.uvRect=initialUV;
            if(affine) affine.Apply(initialPose);
            else
            {
                ((RectTransform)transform).anchoredPosition=origin;
                transform.localScale=Vector3.one;
            }
            group.alpha=initialAlpha;
        }

        public void Seek(float seconds)
        {
            Position=seconds;
            float t=Progress(track,seconds);
            if(t<0) Restore(); else Sample(t,!Independent);
            if(!Independent)return;
            float fade=Progress(track.opacityClock,seconds);
            var frames=track.frames;
            float pos=Mathf.Clamp01(fade)*(frames.Length-1);
            int i=Mathf.Min((int)pos,frames.Length-2);
            group.alpha=fade<0?initialAlpha:Mathf.Lerp(frames[i].alpha,frames[i+1].alpha,pos-i);
        }

        static float Progress(Clock c,float seconds)
        {
            int repeats=Mathf.Max(1,c.repeats);
            float local=seconds-c.delay;
            bool ended=ReducedMotion || !c.loop && seconds>=Length(c);
            if(!ReducedMotion && (local<0&&!c.backwards || ended&&!c.forwards&&c.repeats>0)) return -1;
            float cycle=Mathf.Max(0,local)/c.seconds;
            int index=ended?repeats-1:Mathf.FloorToInt(cycle);
            float t=ended?FinalProgress(c):cycle-index;
            return c.reverse^(c.alternate&&(index&1)!=0)?1-t:t;
        }

        public void Sample(float progress)=>Sample(progress,true);
        void Sample(float progress,bool applyAlpha)
        {
            restored=false;
            if(paint && samples!=null && samples.Length>0)
                paint.uvRect=samples[Mathf.RoundToInt(Mathf.Clamp01(progress)*(samples.Length-1))];
            var frames=track.frames;
            float pos=Mathf.Clamp01(progress)*(frames.Length-1);
            int i=Mathf.Min((int)pos,frames.Length-2);
            var a=frames[i];
            var b=frames[i+1];
            float t=pos-i;
            if(affine)
            {
                affine.Apply(ViceTransform.Pose.Lerp(a.pose,b.pose,t));
                if(applyAlpha) group.alpha=Mathf.Lerp(a.alpha,b.alpha,t);
                return;
            }
            ((RectTransform)transform).anchoredPosition=origin+new Vector2(Mathf.Lerp(a.x,b.x,t),Mathf.Lerp(a.y,b.y,t));
            transform.localScale=new Vector3(Mathf.Lerp(a.sx,b.sx,t),Mathf.Lerp(a.sy,b.sy,t),1);
            if(applyAlpha) group.alpha=Mathf.Lerp(a.alpha,b.alpha,t);
        }
    }
}
