using System;

namespace ViceEmporium.ViceUI
{
    // CSS media conditions exported by the compiler (Tools~/media.mjs). Node 0 is the root.
    // Width and height are CSS pixels; aspect tests compare width * den with height * value.
    [Serializable] public struct ViceMediaNode
    {
        public string op;      // or, and, not, test, const
        public int[] kids;
        public string feature; // width, height, aspect
        public string cmp;     // <, >, <=, >=, =
        public double value, den;
    }

    [Serializable] public class ViceMediaRule
    {
        public string text;
        public ViceMediaNode[] nodes;
    }

    // Pure functions shared by the editor, the game and the tests. No engine calls.
    public static class ViceMedia
    {
        const double Epsilon=1e-4;

        public static bool Evaluate(ViceMediaRule rule,double width,double height)
        {
            if(rule?.nodes==null || rule.nodes.Length==0) throw new ArgumentException("Empty media rule");
            return Evaluate(rule.nodes,0,width,height);
        }

        static bool Evaluate(ViceMediaNode[] nodes,int index,double w,double h)
        {
            var n=nodes[index];
            switch(n.op)
            {
                case "or":
                    foreach(int k in n.kids) if(Evaluate(nodes,k,w,h)) return true;
                    return false;
                case "and":
                    foreach(int k in n.kids) if(!Evaluate(nodes,k,w,h)) return false;
                    return true;
                case "not": return !Evaluate(nodes,n.kids[0],w,h);
                case "const": return n.value!=0;
                case "test":
                    if(n.feature=="aspect") return Compare(w*n.den,n.cmp,h*n.value);
                    return Compare(n.feature=="width"?w:h,n.cmp,n.value);
                default: throw new ArgumentException("Unknown media node "+n.op);
            }
        }

        static bool Compare(double a,string cmp,double b)
        {
            switch(cmp)
            {
                case "<": return a<b-Epsilon;
                case ">": return a>b+Epsilon;
                case "<=": return a<=b+Epsilon;
                case ">=": return a>=b-Epsilon;
                case "=": return Math.Abs(a-b)<=Epsilon;
                default: throw new ArgumentException("Unknown comparison "+cmp);
            }
        }

        public static string Signature(ViceMediaRule[] rules,double width,double height)
        {
            if(rules==null || rules.Length==0) return "";
            var chars=new char[rules.Length];
            for(int i=0;i<rules.Length;i++) chars[i]=Evaluate(rules[i],width,height)?'1':'0';
            return new string(chars);
        }

        // Exact signature match; otherwise the profile with the fewest differing rules,
        // then the closest representative viewport in log space. Returns -1 for no profiles.
        public static int Select(ViceMediaRule[] rules,string[] signatures,double[] viewportsW,double[] viewportsH,
            double width,double height,out bool exact)
        {
            exact=false;
            if(signatures==null || signatures.Length==0) return -1;
            string sig=Signature(rules,width,height);
            for(int i=0;i<signatures.Length;i++) if(signatures[i]==sig){ exact=true; return i; }
            int best=0; int bestDiff=int.MaxValue; double bestDistance=double.MaxValue;
            for(int i=0;i<signatures.Length;i++)
            {
                int diff=0;
                for(int k=0;k<sig.Length && k<signatures[i].Length;k++) if(sig[k]!=signatures[i][k]) diff++;
                double dw=Math.Log(Math.Max(1e-6,width)/viewportsW[i]),dh=Math.Log(Math.Max(1e-6,height)/viewportsH[i]);
                double distance=dw*dw+dh*dh;
                if(diff<bestDiff || diff==bestDiff && distance<bestDistance){ best=i; bestDiff=diff; bestDistance=distance; }
            }
            return best;
        }

        // The single scale formula used by the compiler, the editor and the game:
        //   scale = clamp(min(areaW / referenceW, areaH / referenceH), minScale, maxScale)
        //   viewport = area / scale   (CSS pixels; maxScale 0 means no upper limit)
        public static double FitScale(double areaW,double areaH,double referenceW,double referenceH,double minScale,double maxScale,double match=-1,bool linearMatch=false)
        {
            double w=areaW/referenceW,h=areaH/referenceH;
            double s=match<0?Math.Min(w,h):linearMatch?w*(1-match)+h*match:Math.Pow(w,1-match)*Math.Pow(h,match);
            if(minScale>0) s=Math.Max(s,minScale);
            if(maxScale>0) s=Math.Min(s,maxScale);
            return s;
        }

        // 0.4.x screens compiled from data-widths: nearest width to min(width, height * 16 / 9).
        public static int SelectLegacy(int[] widths,double width,double height)
        {
            if(widths==null || widths.Length==0) return -1;
            double metric=Math.Min(width,height*16.0/9.0);
            int index=0;
            for(int i=1;i<widths.Length;i++)
                if(Math.Abs(widths[i]-metric)<Math.Abs(widths[index]-metric)) index=i;
            return index;
        }
    }
}
