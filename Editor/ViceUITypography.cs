using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ViceEmporium.ViceUI.Editor
{
    public static partial class ViceUIPrefabBuilder
    {
#pragma warning disable CS0649
        [Serializable] class TextStyle
        {
            public float line,word,left,right,top,bottom;
            public string overflow,space,decoration,transform;
            public int lines;
            public bool italic;
        }
#pragma warning restore CS0649

        static void ApplyTypography(Node node,TextMeshProUGUI label,RectTransform box)
        {
            var css=node.typeStyle;
            label.enableAutoSizing=false;
            label.parseCtrlCharacters=false;
            var face=label.font.faceInfo;
            float scale=node.size*face.scale/face.pointSize;
            float natural=face.lineHeight*scale;
            float height=css.line>0?css.line:natural;
            label.lineSpacing=(height-natural)*100/node.size;
            label.wordSpacing=css.word*100/node.size;
            label.verticalAlignment=VerticalAlignmentOptions.Top;
            float inset=(height-(face.ascentLine-face.descentLine)*scale)*.5f;
            label.margin=new Vector4(css.left,css.top+inset,css.right,css.bottom);
            if(css.space=="pre") label.textWrappingMode=TextWrappingModes.PreserveWhitespaceNoWrap;
            if(css.space=="pre-wrap") label.textWrappingMode=TextWrappingModes.PreserveWhitespace;
            if(css.italic) label.fontStyle|=FontStyles.Italic;
            if(css.decoration.Contains("underline")) label.fontStyle|=FontStyles.Underline;
            if(css.decoration.Contains("line-through")) label.fontStyle|=FontStyles.Strikethrough;
            if(css.transform=="uppercase") label.fontStyle|=FontStyles.UpperCase;
            if(css.transform=="lowercase") label.fontStyle|=FontStyles.LowerCase;
            if(css.lines>0)
            {
                var t=label.rectTransform;
                t.anchorMin=Vector2.up;
                t.anchorMax=Vector2.one;
                t.pivot=Vector2.up;
                t.anchoredPosition=Vector2.zero;
                t.sizeDelta=new Vector2(0,css.top+height*css.lines+css.bottom);
            }
            if(css.overflow=="ellipsis") label.overflowMode=TextOverflowModes.Ellipsis;
            if(css.overflow=="clip" && !box.GetComponent<RectMask2D>()) box.gameObject.AddComponent<RectMask2D>();
        }

    }
}
