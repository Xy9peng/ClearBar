// 2026/12/30 10:19:16  Xy9peng  在当前桌面合成帧内折射窄边，中心直通。
using System;
using System.Collections.Generic;
using System.Numerics;
using Windows.UI.Composition;

namespace ClearBar
{
    // 每屏独立。仅已观察到全屏的屏幕在退出后有两次有限的重采样机会。
    internal sealed class GlassReturn
    {
        bool covered;
        int epoch;
        internal bool Change(bool value)
        {
            if(covered==value)return false;
            covered=value;
            epoch++;
            return !covered;
        }
        internal int Epoch {get{return epoch;}}
        internal bool Current(int ticket){return !covered && ticket==epoch;}
    }

    internal sealed class LiveEdges : IDisposable
    {
        readonly List<CompositionObject> resources=new List<CompositionObject>();
        readonly int created=Environment.TickCount;
        readonly ContainerVisual layer;
        CompositionEffectBrush scene;
        CompositionBackdropBrush backdrop;

        // 只替换共享输入，保留全部投影视觉、分段和折射参数。失败时保留原引用。
        internal bool Rebind()
        {
            if(backdrop==null || Pending || !Healthy || layer.Parent==null)return false;
            var next=scene.Compositor.CreateBackdropBrush();
            try{scene.SetSourceParameter("Scene",next);}
            catch{next.Dispose();throw;}
            var previous=backdrop;
            backdrop=next;
            previous.Dispose();
            return true;
        }
        readonly List<CompositionEffectFactory> factories=new List<CompositionEffectFactory>();

        T Keep<T>(T value) where T:CompositionObject
        {
            resources.Add(value);
            return value;
        }

        // Source 为最外行的取色位置，Rate 为每向内一行时源坐标的变化量。
        internal struct Run
        {
            internal int Start,Count,Source,Rows;
            internal float Rate;
        }

        // 把仍能精确命中原像素的相邻行合并。逐行相交斜率范围，在半像素
        // 边界内保留 .06 像素余量。只在创建或改变布局时计算，不逐帧更新。
        internal static IEnumerable<Run> Runs(int[] offsets)
        {
            for(int i=0;i<offsets.Length && offsets[i]>0;)
            {
                int first=i+offsets[i],end=i+1;
                // 高 DPI 的端部以两列为单位平移，无需翻转。
                if(end<offsets.Length && offsets[end]==offsets[i])
                {
                    yield return new Run{Start=i,Count=2,Source=first,Rows=2,Rate=1};
                    i+=2;
                    continue;
                }
                double low=0,high=3;
                while(end<offsets.Length && offsets[end]>0)
                {
                    int distance=first-(end+offsets[end]);
                    // 首两行共用源像素时，过大的反向放大会使合成器在边界少读一行。
                    // 保留首行原始平移，其余行从下一个像素中心重新起算。
                    if(distance==0)break;
                    double min=Math.Max(low,(distance-.44)/(end-i));
                    double max=Math.Min(high,(distance+.44)/(end-i));
                    if(min>=max)break;
                    low=min;high=max;
                    end++;
                }
                yield return new Run{Start=i,Count=end-i,Source=first,Rows=first-(end-1+offsets[end-1])+1,
                    Rate=end==i+1?1:-(float)((low+high)*.5)};
                i=end;
            }
        }

        // 沿短轴处理上下沿，沿长轴处理端部。镜像两侧始终锚定各自最外行的
        // 像素中心，避免用已舍入的内侧行反推另一端而产生一像素的偏差。
        struct Slice
        {
            internal int Start,Size,Output,Count,Input,Rows;
            internal bool AcrossX,Cap,Opposite;
            internal CompositionEffectBrush Brush;
        }
        Slice CreateSlice(Compositor c,Run run,bool acrossX,bool cap,bool opposite)
        {
            int anchor=run.Source-run.Start;
            int size=anchor+(run.Rate<0?1:run.Rows);
            int input=size-run.Rows;
            float scale=1/run.Rate;
            float shift=.5f-scale*(anchor+.5f);
            if(opposite)shift=size*(1-scale)-shift;
            var factory=Keep(c.CreateEffectFactory(GlassEffect.Project(acrossX,scale,shift)));
            factories.Add(factory);
            return new Slice{Start=run.Start,Size=size,Output=opposite?size-run.Count:0,Count=run.Count,
                Input=opposite?0:input,Rows=run.Rows,AcrossX=acrossX,Cap=cap,Opposite=opposite,Brush=Keep(factory.CreateBrush())};
        }

        void Project(Compositor c,ContainerVisual pane,CompositionBrush scene,Slice slice,int length,int h,int side,int depth)
        {
            int start=slice.Cap?depth:side;
            int size=slice.Size,at=slice.Start;
            if(slice.Opposite)at=(slice.Cap?length:h)-at-size;
            int span=(slice.Cap?h:length)-2*start;
            int tail=size-slice.Output-slice.Count;
            var output=Keep(c.CreateContainerVisual());
            output.Offset=slice.AcrossX?new Vector3(at,start,0):new Vector3(start,at,0);
            output.Size=slice.AcrossX?new Vector2(size,span):new Vector2(span,size);
            output.Clip=Keep(slice.AcrossX?c.CreateInsetClip(slice.Output,0,tail,0):c.CreateInsetClip(0,slice.Output,0,tail));
            var warp=Keep(c.CreateLayerVisual());
            warp.Size=output.Size;
            warp.Effect=slice.Brush;
            var sample=Keep(c.CreateSpriteVisual());
            sample.Offset=slice.AcrossX?new Vector3(slice.Input,0,0):new Vector3(0,slice.Input,0);
            sample.Size=slice.AcrossX?new Vector2(slice.Rows,span):new Vector2(span,slice.Rows);
            sample.Brush=scene;
            warp.Children.InsertAtTop(sample);
            output.Children.InsertAtTop(warp);
            pane.Children.InsertAtTop(output);
        }

        internal LiveEdges(Compositor c,ContainerVisual parent,int width,int height,Segments.Layout clip)
        {
            try
            {
                var axes=new BarAxes(width,height);
                if(clip!=null && (clip.Width!=width || clip.Height!=height || !clip.ValidGaps()))
                    throw new ArgumentException("Invalid glass layout");
                if(!axes.Valid(65536))throw new ArgumentException("Invalid glass bounds");
                layer=Keep(c.CreateContainerVisual());
                layer.Size=new Vector2(width,height);
                var sceneFactory=Keep(c.CreateEffectFactory(GlassEffect.Scene()));
                factories.Add(sceneFactory);
                scene=Keep(sceneFactory.CreateBrush());
                backdrop=c.CreateBackdropBrush();
                scene.SetSourceParameter("Scene",backdrop);
                var slices=new List<Slice>();
                int h=axes.Thickness,side=Refraction.SideWidth(h);
                int[] rows=Refraction.RowOffsets(h),columns=new int[side];
                int depth=Array.IndexOf(rows,0);
                foreach(var end in Refraction.Sides(h))
                    for(int i=0;i<end.Width;i++)columns[end.X+i]=end.DX;
                foreach(var offsets in new[]{rows,columns})
                {
                    bool cap=offsets==columns;
                    foreach(var run in Runs(offsets))
                    {
                        slices.Add(CreateSlice(c,run,axes.Vertical!=cap,cap,false));
                        slices.Add(CreateSlice(c,run,axes.Vertical!=cap,cap,true));
                    }
                }

                foreach(var pane in Refraction.Panes(width,height,clip))
                {
                    var rect=axes.Slice(pane.Left,pane.Right);
                    var piece=Keep(c.CreateContainerVisual());
                    piece.Offset=new Vector3(rect.Left,rect.Top,0);
                    piece.Size=new Vector2(rect.Width,rect.Height);
                    if(pane.Radius>0)
                    {
                        var shape=Keep(c.CreateRoundedRectangleGeometry());
                        shape.Size=piece.Size;
                        shape.CornerRadius=new Vector2(pane.Radius);
                        piece.Clip=Keep(c.CreateGeometricClip(shape));
                    }
                    // 与 EdgeRegion 同样避开两侧折射的列。分段之间不跨缝取色。
                    foreach(var slice in slices)Project(c,piece,scene,slice,pane.Right-pane.Left,h,side,depth);
                    layer.Children.InsertAtTop(piece);
                }
                parent.Children.InsertAtBottom(layer);
            }
            catch{Dispose();throw;}
        }

        // 首次建立时异步编译。只允许短暂等待，失败和超时都交给原有兼容路径。
        internal bool Pending
        {
            get{return factories.Exists(f=>f.LoadStatus==CompositionEffectFactoryLoadStatus.Pending);}
        }

        internal bool Healthy
        {
            get
            {
                bool waiting=unchecked((uint)(Environment.TickCount-created))<3000;
                foreach(var factory in factories)
                {
                    var status=factory.LoadStatus;
                    if(status!=CompositionEffectFactoryLoadStatus.Success &&
                        !(waiting && status==CompositionEffectFactoryLoadStatus.Pending))return false;
                }
                return true;
            }
        }

        public void Dispose()
        {
            if(resources.Count==0)return;
            if(layer!=null && layer.Parent!=null)layer.Parent.Children.Remove(layer);
            for(int i=resources.Count-1;i>=0;i--)resources[i].Dispose();
            if(backdrop!=null){backdrop.Dispose();backdrop=null;}
            resources.Clear();
            factories.Clear();
        }
    }
}
