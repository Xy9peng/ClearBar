using System;
using System.Collections.Generic;

namespace ClearBar
{
    // 任务栏和面板样张共用物理尺寸与光学曲线。这里只保存几何和颜色，不保存背景帧。
    internal static class Refraction
    {
        internal struct Pane
        {
            internal int Left,Right,Radius;
            internal Pane(int left,int right,int radius){Left=left;Right=right;Radius=radius;}
        }
        // 无底色。暗部只在边沿内侧，反光仅落在左上、右下两小段，宽屏不拉伸光斑。
        internal struct Stop
        {
            internal readonly float Position;
            internal readonly uint Color;
            internal Stop(float position,uint color){Position=position;Color=color;}
        }
        internal static readonly Stop[] Shadow={
            new Stop(0,0x0908111C),new Stop(.42f,0x0308111C),new Stop(1,0x1B08111C)
        };
        internal const float LightSlope=1.4f;
        internal static Stop[] Reflections(float width,float height)
        {
            float range=Math.Min(width*.43f,height*1.85f)/(width+LightSlope*height);
            return new[]{
                new Stop(0,0x13EFFAFF),new Stop(.22f*range,0x39EFFAFF),
                new Stop(.52f*range,0x16EFFAFF),new Stop(range,0x00EFFAFF),
                new Stop(1-range,0x00F6FBFF),new Stop(1-.46f*range,0x11F6FBFF),
                new Stop(1-.18f*range,0x26F6FBFF),new Stop(1,0x0CF6FBFF)
            };
        }
        internal static float StrokeUnit(int height){return Math.Max(1,Math.Min(2,height/48f));}
        internal const float ShadowWidth=2.8f,LightWidth=.95f;
        internal static int Radius(int h,bool split){return split?h/4:(int)Math.Round(.355*h);}
        internal static IEnumerable<Pane> Panes(int w,int h,Segments.Layout clip)
        {
            var axes=new BarAxes(w,h);
            if(!axes.Valid(65536) || (clip!=null && (clip.Width!=w || clip.Height!=h || !clip.ValidGaps())))yield break;
            if(clip==null){yield return new Pane(0,axes.Length,Radius(axes.Thickness,false));yield break;}
            int r=clip.Square?0:Radius(axes.Thickness,true);
            yield return new Pane(0,clip.Start,r);
            if(clip.SecondStart>0)yield return new Pane(clip.End,clip.SecondStart,r);
            yield return new Pane(clip.SecondStart>0?clip.SecondEnd:clip.End,axes.Length,r);
        }

        // 法线方向向内取景，沿栏方向略放大。越靠两边，放大和偏折越强。
        // 轻微明暗只用来交代弧度，亮部位于弧面内侧，避免沿整条边画白线。
        internal static readonly Stop[] Sheen={
            new Stop(0,0x0D96BED0),new Stop(.085f,0x21D9F4FF),
            new Stop(.23f,0x10BCDFF3),new Stop(.44f,0x0493ABC3),
            new Stop(.73f,0x13081A30),new Stop(.885f,0x1B031027),new Stop(1,0x12BCDCF5)
        };
        internal const float Antialias=.74f;

        // 在各自的分段内，以像素中心为坐标。目标 (u,v) 对应背景
        // (Scale*u + Offset, v + Delta)。竖栏只交换坐标轴，不旋转背景。
        internal struct Band
        {
            internal readonly int First,End,Delta;
            internal readonly float Scale,Offset;
            internal Band(int first,int end,int delta,int length,int depth)
            {
                First=first;End=end;Delta=delta;
                // 短分段限制放大率，同时缩小偏心量，保持两端的取色都在段内。
                float inset=.046f*depth+.91f*Math.Abs(delta);
                float limit=Math.Min(1,.14f*length/inset);
                Scale=1-2*inset*limit/length;
                Offset=(inset+.49f*delta)*limit;
            }
        }

        static int Bend(int at,int depth)
        {
            // 相邻行的位移差不超过 1 像素，取色不会反向。厚栏也限制效果层总数。
            double p=1-(2*at+1)/(double)depth;
            return (int)Math.Round(Math.Min(20,.223*depth)*Math.Pow(p,1.89));
        }

        internal static IEnumerable<Band> Bands(int length,int depth)
        {
            // 合并取景相同的相邻行。从外向内排布，最后一个区间覆盖中轴两侧。
            for(int at=0;at<(depth+1)/2;)
            {
                int delta=Bend(at,depth);
                if(delta==0)
                {
                    yield return new Band(at,depth-at,0,length,depth);
                    yield break;
                }
                int end=at+1;
                while(end<(depth+1)/2 && Bend(end,depth)==delta)end++;
                yield return new Band(at,end,delta,length,depth);
                yield return new Band(depth-end,depth-at,-delta,length,depth);
                at=end;
            }
        }
    }
}
