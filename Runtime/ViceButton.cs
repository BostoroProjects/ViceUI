using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.EventSystems;

namespace ViceEmporium.ViceUI
{
    public sealed class ViceButton : Button
    {
        [System.Serializable] public struct Look
        {
            public Rect uv;
            public Color bg, ink;
            public float alpha, sx, sy;
            public ViceTransform.Pose pose;
        }

        [System.Serializable] public class Channel
        {
            public float seconds,delay;
            public bool steps;
            public float[] samples;
            public float At(float elapsed){
                if(elapsed<delay) return 0;
                if(seconds<=0 || elapsed>=seconds+delay) return 1;
                float x=(elapsed-delay)/seconds*(samples.Length-1);
                int i=Mathf.Min((int)x,samples.Length-2);
                return steps?samples[i]:Mathf.Lerp(samples[i],samples[i+1],x-i);
            }
        }
        public Channel[] channels;
        [SerializeField] Look[] looks;
        [SerializeField] ViceTransform affine;
        ViceTransform.Pose fromPose;
        [SerializeField] float seconds,delay;
        [SerializeField] bool latched;
        public bool Latched=>latched;
        public float TransitionDelay=>delay;
        public void SetLatched(bool value)
        {
            if(looks==null||looks.Length<6)return;
            latched=value;
            DoStateTransition(currentSelectionState,false);
        }
        public void ToggleLatched()=>SetLatched(!latched);
        [SerializeField] CanvasGroup group;
        [SerializeField] TMP_Text label;
        Coroutine tween;
        [SerializeField] Rect[] hoverFrames;
        float hoverProgress;
        public void ConfigureHover(Rect[] frames) => hoverFrames=frames;
        public void ApplySkin(Look[] variants,Rect[] frames)
        {
            looks=variants;
            hoverFrames=frames;
            DoStateTransition(currentSelectionState,true);
        }
        public void SampleTransition(float progress)
        {
            SampleHover(progress);
            if(label) label.color=Color.Lerp(looks[0].ink,looks[1].ink,Mathf.SmoothStep(0,1,progress));
        }
        public void SampleHover(float progress)
        {
            if(hoverFrames==null || hoverFrames.Length<2 || !(targetGraphic is RawImage raw)) return;
            hoverProgress=Mathf.Clamp01(progress);
            raw.uvRect=hoverFrames[Mathf.RoundToInt(hoverProgress*(hoverFrames.Length-1))];
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            ViceSrgbSurface.RegisterLegacy(this);
        }

        public override void OnSelect(BaseEventData eventData)
        {
            base.OnSelect(eventData);
            var list=GetComponentInParent<ScrollRect>();
            if (list && list.content && list.viewport && list.vertical)
            {
                var cell=(RectTransform)transform;
                float top=-cell.anchoredPosition.y-cell.rect.height*(1-cell.pivot.y);
                float bottom=top+cell.rect.height;
                float height=list.viewport.rect.height;
                float offset=list.content.anchoredPosition.y;
                float range=list.content.rect.height-height;
                if (range>0 && (top<offset || bottom>offset+height))
                {
                    list.StopMovement();
                    list.verticalNormalizedPosition=1-Mathf.Clamp01((top<offset?top:bottom-height)/range);
                }
            }
        }

        public void Configure(Look[] states,float duration,CanvasGroup opacity,TMP_Text caption,float wait=0,bool selected=false)
        {
            looks=states;
            affine=GetComponent<ViceTransform>();
            seconds=duration;
            delay=wait;
            latched=selected;
            group=opacity;
            label=caption;
            transition=Transition.None;
            DoStateTransition(currentSelectionState,true);
        }

        protected override void DoStateTransition(SelectionState state,bool instant)
        {
            if (looks==null || looks.Length<5 || !group || !targetGraphic) return;
            if (tween!=null) { StopCoroutine(tween); tween=null; }
            bool held=latched && looks.Length>=6 && state!=SelectionState.Disabled && state!=SelectionState.Pressed;
            var target=looks[held?5:(int)state];
            if(affine) fromPose=affine.Current;
            bool fade=!held && hoverFrames!=null && hoverFrames.Length>1 &&
                (state==SelectionState.Normal || state==SelectionState.Highlighted);
            float end=state==SelectionState.Highlighted?1:0;
            if(!fade) hoverProgress=0;
            if (ViceMotion.ReducedMotion || instant || !Application.isPlaying || !isActiveAndEnabled || (seconds<=0 && delay<=0))
            {
                if(fade) SampleHover(end);
                else if(targetGraphic is RawImage raw)raw.uvRect=target.uv;
                Apply(target,1,transform.localScale,group.alpha,targetGraphic.color);
            }
            else tween=StartCoroutine(channels?.Length==4?BlendChannels(target,fade,end):Blend(target,fade,end));
        }

        System.Collections.IEnumerator BlendChannels(Look target,bool fade,float end)
        {
            float duration=0;
            foreach(var channel in channels) duration=Mathf.Max(duration,channel.seconds+channel.delay);
            var scale=transform.localScale;
            var alpha=group.alpha;
            var color=targetGraphic.color;
            var ink=label?label.color:Color.white;
            float start=hoverProgress;
            for(float t=0;;t+=Time.unscaledDeltaTime){
                float move=channels[0].At(t),bg=channels[2].At(t);
                if(affine) affine.Apply(ViceTransform.Pose.Lerp(fromPose,target.pose,move));
                else transform.localScale=Vector3.Lerp(scale,new Vector3(target.sx,target.sy,1),move);
                group.alpha=Mathf.Lerp(alpha,target.alpha,channels[1].At(t));
                if(fade) SampleHover(Mathf.Lerp(start,end,bg));
                else if(targetGraphic is RawImage raw){ if(t>=channels[2].delay) raw.uvRect=target.uv; }
                else targetGraphic.color=Color.Lerp(color,target.bg,bg);
                if(label) label.color=Color.Lerp(ink,target.ink,channels[3].At(t));
                if(t>=duration) break;
                yield return null;
            }
            tween=null;
        }

        System.Collections.IEnumerator Blend(Look target,bool fade,float end)
        {
            for(float wait=delay;wait>0;wait-=Time.unscaledDeltaTime) yield return null;
            if(!fade && targetGraphic is RawImage raw)raw.uvRect=target.uv;
            var scale=transform.localScale;
            var alpha=group.alpha;
            var color=targetGraphic.color;
            var ink=label?label.color:Color.white;
            float start=hoverProgress;
            for (float t=0;t<seconds;t+=Time.unscaledDeltaTime)
            {
                float k=Mathf.SmoothStep(0,1,t/seconds);
                if(fade) SampleHover(Mathf.Lerp(start,end,t/seconds));
                Apply(target,k,scale,alpha,color);
                if(label) label.color=Color.Lerp(ink,target.ink,k);
                yield return null;
            }
            if(fade) SampleHover(end);
            Apply(target,1,scale,alpha,color);
            tween=null;
        }

        void Apply(Look target,float t,Vector3 scale,float alpha,Color color)
        {
            if(affine) affine.Apply(ViceTransform.Pose.Lerp(fromPose,target.pose,t));
            else transform.localScale=Vector3.Lerp(scale,new Vector3(target.sx,target.sy,1),t);
            group.alpha=Mathf.Lerp(alpha,target.alpha,t);
            if (!(targetGraphic is RawImage)) targetGraphic.color=Color.Lerp(color,target.bg,t);
            if (label) label.color=target.ink;
        }

        protected override void OnDisable()
        {
            if (tween!=null) { StopCoroutine(tween); tween=null; }
            base.OnDisable();
        }
    }
}
