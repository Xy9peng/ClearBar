// 2026/12/30 10:19:16  Xy9peng  在当前桌面合成帧内折射窄边，中心直通。
using System;
using System.Collections.Generic;
using System.Numerics;
using Windows.UI.Composition;

namespace ClearBar
{
    internal sealed class LiveEdges : IDisposable
    {
        readonly List<CompositionObject> resources=new List<CompositionObject>();
        readonly int created=Environment.TickCount;
        readonly ContainerVisual layer;
        readonly List<CompositionEffectFactory> factories=new List<CompositionEffectFactory>();

        T Keep<T>(T value) where T:CompositionObject
        {
            resources.Add(value);
            return value;
        }

        // 画刷只覆盖源行，裁剪放在位移外面。源和目标都在这一个窄矩形内。
        void Project(Compositor c,ContainerVisual pane,CompositionBrush scene,
            CompositionEffectBrush shift,Refraction.Band band)
        {
            int x=Math.Max(0,-band.DX),y=Math.Max(0,-band.DY);
            var output=Keep(c.CreateContainerVisual());
            output.Offset=new Vector3(band.X-x,band.Y-y,0);
            output.Size=new Vector2(band.Width+Math.Abs(band.DX),band.Height+Math.Abs(band.DY));
            output.Clip=Keep(c.CreateInsetClip(x,y,x+band.DX,y+band.DY));
            var warp=Keep(c.CreateLayerVisual());
            warp.Size=output.Size;
            warp.Effect=shift;
            var sample=Keep(c.CreateSpriteVisual());
            sample.Offset=new Vector3(x+band.DX,y+band.DY,0);
            sample.Size=new Vector2(band.Width,band.Height);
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
                var bands=Refraction.Bands(axes.Length,axes.Thickness,null);
                if(bands.Count==0)throw new ArgumentException("Invalid glass bounds");
                layer=Keep(c.CreateContainerVisual());
                layer.Size=new Vector2(width,height);
                var sceneFactory=Keep(c.CreateEffectFactory(GlassEffect.Scene()));
                factories.Add(sceneFactory);
                var scene=Keep(sceneFactory.CreateBrush());
                scene.SetSourceParameter("Scene",Keep(c.CreateBackdropBrush()));
                var shifts=new List<CompositionEffectBrush>();
                foreach(var band in bands)
                {
                    var physical=axes.Vertical?band.Transposed():band;
                    var factory=Keep(c.CreateEffectFactory(GlassEffect.Shift(-physical.DX,-physical.DY)));
                    factories.Add(factory);
                    shifts.Add(Keep(factory.CreateBrush()));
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
                    int length=pane.Right-pane.Left,side=Refraction.SideWidth(axes.Thickness);
                    for(int i=0;i<bands.Count;i++)
                    {
                        var band=bands[i];
                        if(band.DX==0){band.X=side;band.Width=length-2*side;}
                        else if(band.DX<0)band.X-=axes.Length-length;
                        Project(c,piece,scene,shifts[i],axes.Vertical?band.Transposed():band);
                    }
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
            resources.Clear();
            factories.Clear();
        }
    }
}
