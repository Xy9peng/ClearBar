using System;
using System.Collections.Generic;
using System.Numerics;
using Windows.UI;
using Windows.UI.Composition;

namespace ClearBar
{
    // 整条和分段都由自有材质窗口合成。窗口移动、游戏换帧和全屏切换时，
    // 背景与光学效果由系统一并绘制，不在另一个进程定时抓取或重放边带。
    internal sealed class EdgeProjection : IDisposable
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

        CompositionEffectBrush Effect(Compositor c,GlassEffect effect)
        {
            var factory=Keep(c.CreateEffectFactory(effect));
            factories.Add(factory);
            return Keep(factory.CreateBrush());
        }

        CompositionEffectBrush Finish(Compositor c,bool vertical)
        {
            var light=Keep(c.CreateLinearGradientBrush());
            light.StartPoint=Vector2.Zero;
            light.EndPoint=vertical?Vector2.UnitX:Vector2.UnitY;
            light.InterpolationSpace=CompositionColorSpace.Rgb;
            foreach(var key in Refraction.Sheen)
            {
                uint v=key.Color;
                var color=Color.FromArgb((byte)(v>>24),(byte)(v>>16),(byte)(v>>8),(byte)v);
                light.ColorStops.Add(Keep(c.CreateColorGradientStop(key.Position,color)));
            }
            var finish=Effect(c,GlassEffect.Finish());
            finish.SetSourceParameter("Light",light);
            return finish;
        }

        void Project(Compositor c,LayerVisual pane,CompositionBrush scene,BarAxes axes,Refraction.Band band)
        {
            // 只向系统请求这一片需要的背景。裁剪放在变换外面，避免丢失位移后的取样行。
            var output=Keep(c.CreateContainerVisual());
            output.Size=pane.Size;
            int first=band.First,last=axes.Thickness-band.End,source=first+band.Delta;
            output.Clip=Keep(axes.Vertical?c.CreateInsetClip(first,0,last,0):c.CreateInsetClip(0,first,0,last));
            var warp=Keep(c.CreateLayerVisual());
            warp.Size=pane.Size;
            warp.Effect=Effect(c,GlassEffect.Warp(band,axes.Vertical));
            var paint=Keep(c.CreateSpriteVisual());
            int count=band.End-first;
            paint.Size=axes.Vertical?new Vector2(count,pane.Size.Y):new Vector2(pane.Size.X,count);
            paint.Offset=axes.Vertical?new Vector3(source,0,0):new Vector3(0,source,0);
            paint.Brush=scene;
            warp.Children.InsertAtTop(paint);
            output.Children.InsertAtTop(warp);
            pane.Children.InsertAtTop(output);
        }

        internal EdgeProjection(Compositor c,ContainerVisual parent,int width,int height,Segments.Layout clip)
        {
            try
            {
                var axes=new BarAxes(width,height);
                layer=Keep(c.CreateContainerVisual());
                layer.Size=new Vector2(width,height);
                // 自有材质窗无重定向位图。这里直接读取其下方正在合成的图层。
                // HostBackdrop 在变换前已把细线模糊，无法通过后续放大恢复。
                var source=Effect(c,GlassEffect.Scene());
                source.SetSourceParameter("Scene",Keep(c.CreateBackdropBrush()));
                var finish=Finish(c,axes.Vertical);
                foreach(var pane in Refraction.Panes(width,height,clip))
                {
                    var rect=axes.Slice(pane.Left,pane.Right);
                    var piece=Keep(c.CreateLayerVisual());
                    piece.Effect=finish;
                    piece.Size=new Vector2(rect.Width,rect.Height);
                    piece.Offset=new Vector3(rect.Left,rect.Top,0);
                    if(pane.Radius>0)
                    {
                        var shape=Keep(c.CreateRoundedRectangleGeometry());
                        shape.Size=piece.Size;
                        shape.CornerRadius=new Vector2(pane.Radius);
                        piece.Clip=Keep(c.CreateGeometricClip(shape));
                    }
                    foreach(var band in Refraction.Bands(pane.Right-pane.Left,axes.Thickness))
                        Project(c,piece,source,axes,band);
                    layer.Children.InsertAtTop(piece);
                }
                if(layer.Children.Count==0)throw new ArgumentException("Invalid glass bounds");
                parent.Children.InsertAtBottom(layer);
            }
            catch{Dispose();throw;}
        }

        // 工厂异步编译。只有所有变换均完成才报告就绪，任何一个失败或超时都统一回退。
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
        }
    }
}
