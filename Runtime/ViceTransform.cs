using UnityEngine;

namespace ViceEmporium.ViceUI
{
    // Two rotations around a signed scale represent any CSS 2D linear map,
    // including shear. Graphics, children and raycasts share the same hierarchy.
    public sealed class ViceTransform : MonoBehaviour
    {
        [System.Serializable] public struct Pose
        {
            public float a,b,c,d,tx,ty,px,py;
            public static Pose Lerp(Pose from,Pose to,float t)
            {
                if(t<=0) return from;
                if(t>=1) return to;
                // Interpolate rotation separately. Direct matrix interpolation
                // collapses the whole element halfway through a half turn.
                float start=Mathf.Atan2(from.b,from.a);
                float finish=Mathf.Atan2(to.b,to.a);
                float angle=Mathf.LerpAngle(start*Mathf.Rad2Deg,finish*Mathf.Rad2Deg,t)*Mathf.Deg2Rad;
                float cs=Mathf.Cos(angle),sn=Mathf.Sin(angle);
                float x=Mathf.Lerp(Mathf.Sqrt(from.a*from.a+from.b*from.b),Mathf.Sqrt(to.a*to.a+to.b*to.b),t);
                float shear=Mathf.Lerp(from.c*Mathf.Cos(start)+from.d*Mathf.Sin(start),
                    to.c*Mathf.Cos(finish)+to.d*Mathf.Sin(finish),t);
                float y=Mathf.Lerp(from.d*Mathf.Cos(start)-from.c*Mathf.Sin(start),
                    to.d*Mathf.Cos(finish)-to.c*Mathf.Sin(finish),t);
                return new Pose {
                    a=x*cs, b=x*sn, c=shear*cs-y*sn, d=shear*sn+y*cs,
                    tx=Mathf.Lerp(from.tx,to.tx,t), ty=Mathf.Lerp(from.ty,to.ty,t),
                    px=Mathf.Lerp(from.px,to.px,t), py=Mathf.Lerp(from.py,to.py,t)
                };
            }
        }
        [SerializeField] RectTransform axis,face;
        [SerializeField] Pose current;
        public Pose Current=>current;

        public void Configure(RectTransform outer,Pose initial)
        {
            axis=outer;
            face=(RectTransform)transform;
            Apply(initial);
        }

        public void Apply(Pose p)
        {
            current=p;
            float u=p.a+p.d,v=p.b-p.c,w=p.a-p.d,z=p.b+p.c;
            float sum=Mathf.Atan2(v,u),diff=Mathf.Atan2(z,w);
            float large=Mathf.Sqrt(u*u+v*v),small=Mathf.Sqrt(w*w+z*z);
            // Unity's Y axis points up. Both pivots refer to the same CSS origin.
            var pivot=new Vector2(p.px,1-p.py);
            if(axis.pivot!=pivot) axis.pivot=pivot;
            if(face.pivot!=pivot) face.pivot=pivot;
            axis.anchoredPosition=new Vector2(p.tx,-p.ty);
            axis.localRotation=Quaternion.AngleAxis(-.5f*(sum+diff)*Mathf.Rad2Deg,Vector3.forward);
            axis.localScale=new Vector3(.5f*(large+small),.5f*(large-small),1);
            face.localRotation=Quaternion.AngleAxis(-.5f*(sum-diff)*Mathf.Rad2Deg,Vector3.forward);
        }
    }
}
