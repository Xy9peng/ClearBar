// 2026/12/30 14:55:00  Xy9peng  用与开始菜单相同的四边曲线折射面板背后的实时画面。中间留空，WPF 前景不进入合成图。
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Foundation;
using Windows.Graphics.Effects;
using Windows.UI.Composition;

namespace ClearBar
{
    // 在工厂创建时固定双轴矩阵。窗口平移与背景变化均复用已编译的窄带。
    [ComVisible(true),ClassInterface(ClassInterfaceType.None)]
    sealed class PanelProjection : IGraphicsEffect, IGraphicsEffectSource, IEffectInterop
    {
        readonly CompositionEffectSourceParameter input=new CompositionEffectSourceParameter("Backdrop");
        internal Matrix3x2 Transform;
        public string Name {get;set;}

        public void GetEffectId(out Guid id){id=new Guid("6aa97485-6354-4cfc-908c-e4a74f62c96c");}
        public void GetPropertyCount(out uint count){count=4;}
        public int GetNamedPropertyMapping(string name,out uint index,out uint mapping)
        {
            index=mapping=0;
            return unchecked((int)0x80070057);
        }

        /// <summary>按 Direct2D 属性序号 index 装箱插值、边界、局部投影矩阵和锐度，返回到 value。</summary>
        public void GetProperty(uint index,out IntPtr value)
        {
            var factory=(IValues)WindowsRuntimeMarshal.GetActivationFactory(typeof(PropertyValue));
            if(index<2){factory.UInt32(1,out value);}
            else if(index==2){factory.Singles(6,new float[]{Transform.M11,0,0,Transform.M22,Transform.M31,Transform.M32},out value);}
            else{factory.Single(0,out value);}
        }
        public void GetSourceCount(out uint count){count=1;}
        public void GetSource(uint index,out IntPtr source){source=Marshal.GetComInterfaceForObject(input,typeof(IGraphicsEffectSource));}
    }

    internal sealed class PanelLens : IDisposable
    {
        readonly List<IDisposable> resources=new List<IDisposable>();
        readonly Compositor compositor;
        readonly List<CompositionEffectFactory> factories=new List<CompositionEffectFactory>();
        readonly CompositionEffectBrush scene;
        internal readonly ContainerVisual Root;


        /// <summary>保存本层创建的对象 item 并原样返回。销毁时先释放子节点，最后释放工厂。</summary>
        T Keep<T>(T item) where T:IDisposable
        {
            resources.Add(item);
            return item;
        }

        /// <summary>以物理像素计算距外沿 d 的切向展开量。r 为折射带宽。</summary>
        internal static float Bend(float r,float d)
        {
            return .165f*r*(float)Math.Pow(Math.Max(0,1-d/r),1.28);
        }

        /// <summary>返回开始菜单曲线在距外沿 d 处的法向位移。r 为带宽，中央位移降到零。</summary>
        internal static float Normal(float r,float d)
        {
            return .25f*(r-d)+.5f*Math.Max(0,(float)Math.Round(r*.5,MidpointRounding.AwayFromZero)-d);
        }

        /// <summary>按面板物理尺寸 width、height 和缩放 scale 建立 8 条边带及 4 个角块，c 的所有权仍归窗口。</summary>
        internal PanelLens(Compositor c,int width,int height,float scale)
        {
            compositor=c;
            try
            {
                float w=width,h=height;
                float r=(float)Math.Round(Math.Min(30*scale,.2f*Math.Min(w,h)),MidpointRounding.AwayFromZero);
                if(r<2){throw new ArgumentOutOfRangeException("scale");}
                Root=Keep(c.CreateContainerVisual());
                Root.Size=new Vector2(w,h);
                var shape=Keep(c.CreateRoundedRectangleGeometry());
                shape.Size=Root.Size;
                shape.CornerRadius=new Vector2(8*scale);
                Root.Clip=Keep(c.CreateGeometricClip(shape));
                var sceneFactory=Keep(c.CreateEffectFactory(GlassEffect.Scene()));
                scene=Keep(sceneFactory.CreateBrush());
                scene.SetSourceParameter("Scene",Keep(c.CreateBackdropBrush()));
                factories.Add(sceneFactory);
                // 与原生菜单的 std::round 保持一致，150% 缩放时半带宽 22.5 取 23。
                float half=(float)Math.Round(r*.5,MidpointRounding.AwayFromZero);
                for(int i=0;i<2;i++)
                {
                    float a=i==0?0:half,b=i==0?half:r;
                    float d=Bend(r,r*(i==0 ? .22f : .78f));
                    float outer=Normal(r,a),inner=Normal(r,b);
                    float rate=1+(inner-outer)/(b-a);
                    float sx=1+2*d/(w-2*r),sy=1+2*d/(h-2*r);
                    Strip(r,a,w-2*r,b-a,sx,rate,-d,outer);
                    Strip(r,h-b,w-2*r,b-a,sx,rate,-d,-inner);
                    Strip(a,r,b-a,h-2*r,rate,sy,outer,-d);
                    Strip(w-b,r,b-a,h-2*r,rate,sy,-inner,-d);
                }
                float q=Bend(r,.4f*r),edge=Normal(r,0),k=1-(edge+q)/r;
                for(int corner=0;corner<4;corner++)
                {
                    bool right=(corner&1)!=0,bottom=corner>=2;
                    Strip(right?w-r:0,bottom?h-r:0,r,r,k,k,right?q:edge,bottom?q:edge);
                }
            }
            catch{Dispose();throw;}
        }

        /// <summary>为 (x,y,w,h) 的局部采样建立图层。sx、sy 是源像素步长，dx、dy 是起点偏移。仅变换局部图层。</summary>
        void Strip(float x,float y,float w,float h,float sx,float sy,float dx,float dy)
        {
            float left=Math.Max(0,Math.Min(x,(float)Math.Floor(x+dx)-3));
            float top=Math.Max(0,Math.Min(y,(float)Math.Floor(y+dy)-3));
            float right=Math.Min(Root.Size.X,Math.Max(x+w,(float)Math.Ceiling(x+dx+w*sx)+3));
            float bottom=Math.Min(Root.Size.Y,Math.Max(y+h,(float)Math.Ceiling(y+dy+h*sy)+3));
            var transform=new Matrix3x2(1/sx,0,0,1/sy,((sx-1)*(x-left)-dx)/sx,((sy-1)*(y-top)-dy)/sy);
            var warp=Keep(compositor.CreateEffectFactory(new PanelProjection{Name="Project",Transform=transform}));
            factories.Add(warp);
            var effect=Keep(warp.CreateBrush());
            var cut=Keep(compositor.CreateContainerVisual());
            cut.Offset=new Vector3(x,y,0);
            cut.Size=new Vector2(w,h);
            cut.Clip=Keep(compositor.CreateInsetClip());
            var part=Keep(compositor.CreateLayerVisual());
            part.Offset=new Vector3(left-x,top-y,0);
            part.Size=new Vector2(right-left,bottom-top);
            part.Effect=effect;
            var source=Keep(compositor.CreateSpriteVisual());
            source.Size=part.Size;
            source.Brush=scene;
            part.Children.InsertAtTop(source);
            cut.Children.InsertAtTop(part);
            Root.Children.InsertAtTop(cut);
        }

        // 只跟踪尚未完成的工厂。编译后平移面板无需再逐个查询 WinRT 状态。
        internal bool Ready
        {
            get
            {
                for(int i=factories.Count-1;i>=0;i--)
                {
                    var status=factories[i].LoadStatus;
                    if(status==CompositionEffectFactoryLoadStatus.Success){factories.RemoveAt(i);}
                    else if(status!=CompositionEffectFactoryLoadStatus.Pending){throw new InvalidOperationException("Panel effect unavailable");}
                }
                return factories.Count==0;
            }
        }

        /// <summary>脱离合成目标后按依赖逆序释放本图。允许重复调用。</summary>
        public void Dispose()
        {
            for(int i=resources.Count-1;i>=0;i--){resources[i].Dispose();}
            resources.Clear();
            factories.Clear();
        }
    }
}
