using UnityEngine;

namespace ViceEmporium.ViceUI
{
    public sealed class ViceMotion : MonoBehaviour
    {
        [System.Serializable] public struct Frame { public float x,y,sx,sy,alpha; public ViceTransform.Pose pose; }
        [SerializeField] ViceTransform affine;
        [System.Serializable] public class Track { public Frame[] frames; public float seconds,delay; public bool loop,reverse,alternate,backwards,forwards,paused; public int repeats; }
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
        public float Duration=>track.loop?float.PositiveInfinity:Mathf.Max(0,track.delay+track.seconds*Mathf.Max(1,track.repeats));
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
            if(ReducedMotion){ Sample(track.reverse?0:1); return; }
            int repeats=Mathf.Max(1,track.repeats);
            float local=seconds-track.delay;
            bool ended=!track.loop && seconds>=Duration;
            if((local<0&&!track.backwards)||(ended&&!track.forwards&&track.repeats>0))
            {
                Restore();
                return;
            }
            float cycle=Mathf.Max(0,local)/track.seconds;
            int index=ended?repeats-1:Mathf.FloorToInt(cycle);
            float t=ended?1:cycle-index;
            if(track.reverse^(track.alternate&&(index&1)!=0))t=1-t;
            Sample(t);
        }

        public void Sample(float progress)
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
                group.alpha=Mathf.Lerp(a.alpha,b.alpha,t);
                return;
            }
            ((RectTransform)transform).anchoredPosition=origin+new Vector2(Mathf.Lerp(a.x,b.x,t),Mathf.Lerp(a.y,b.y,t));
            transform.localScale=new Vector3(Mathf.Lerp(a.sx,b.sx,t),Mathf.Lerp(a.sy,b.sy,t),1);
            group.alpha=Mathf.Lerp(a.alpha,b.alpha,t);
        }
    }
}
