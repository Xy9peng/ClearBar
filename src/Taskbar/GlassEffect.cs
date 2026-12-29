using System;
using System.Runtime.InteropServices;
using Windows.Foundation;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.Effects;
using Windows.UI.Composition;

namespace ClearBar
{
    [ComImport,Guid("2FC57384-A068-44D7-A331-30982FCF7177"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IEffectInterop
    {
        void GetEffectId(out Guid id);
        [PreserveSig] int GetNamedPropertyMapping([MarshalAs(UnmanagedType.LPWStr)]string name,out uint index,out uint mapping);
        void GetPropertyCount(out uint count);
        void GetProperty(uint index,out IntPtr value);
        void GetSource(uint index,out IntPtr source);
        void GetSourceCount(out uint count);
    }

    // Windows.Foundation.IPropertyValueStatics 的 ABI 顺序。直接创建装箱值，避免 .NET 自动解包。
    [ComImport,Guid("629bdbc8-d932-4ff4-96b9-8d96c5c1e858"),InterfaceType(ComInterfaceType.InterfaceIsIInspectable)]
    interface IValues
    {
        void Empty();void U8();void I16();void U16();void I32();
        void UInt32(uint v,out IntPtr value);
        void I64();void U64();
        void Single(float v,out IntPtr value);
        void Double();void Char16();void Boolean(byte v,out IntPtr value);
        void String();void Inspectable();void Guid();void DateTime();void TimeSpan();void Point();void Size();void Rect();
        void U8s();void I16s();void U16s();void I32s();void U32s();void I64s();void U64s();
        void Singles(uint count,[In,MarshalAs(UnmanagedType.LPArray,SizeParamIndex=0)]float[] data,out IntPtr value);
    }
    [ComVisible(true),ClassInterface(ClassInterfaceType.None)]
    sealed class GlassEffect : IGraphicsEffect, IGraphicsEffectSource, IEffectInterop
    {
        static readonly Guid Gaussian=new Guid("1feb6d69-2fe6-4ac9-8c58-1d7f93e7a6a5");
        static readonly Guid Composite=new Guid("48fc9f51-f6ac-48f1-8b58-3b28ac46f76d");
        static readonly Guid ColorMatrix=new Guid("921f03d6-641c-47df-852d-b4bb6153ae11");
        static readonly Guid Affine=new Guid("6aa97485-6354-4cfc-908c-e4a74f62c96c");

        readonly Guid id;
        readonly IGraphicsEffectSource[] sources;
        readonly object[] values;
        public string Name {get;set;}
        GlassEffect(Guid type,string name,IGraphicsEffectSource[] inputs,params object[] properties)
        {
            id=type;
            Name=name;
            sources=inputs;
            values=properties;
        }
        public void GetEffectId(out Guid effect){effect=id;}
        public int GetNamedPropertyMapping(string name,out uint index,out uint mapping)
        {
            index=mapping=0;
            return unchecked((int)0x80070057);
        }
        public void GetPropertyCount(out uint count){count=(uint)values.Length;}
        public void GetProperty(uint index,out IntPtr value)
        {
            var factory=(IValues)WindowsRuntimeMarshal.GetActivationFactory(typeof(PropertyValue));
            var item=values[index];
            if(item is float)factory.Single((float)item,out value);
            else if(item is uint)factory.UInt32((uint)item,out value);
            else if(item is bool)factory.Boolean((byte)((bool)item?1:0),out value);
            else
            {
                var array=(float[])item;
                factory.Singles((uint)array.Length,array,out value);
            }
        }
        public void GetSource(uint index,out IntPtr source)
        {
            source=Marshal.GetComInterfaceForObject(sources[index],typeof(IGraphicsEffectSource));
        }
        public void GetSourceCount(out uint count){count=(uint)sources.Length;}

        static IGraphicsEffectSource Input(string name){return new CompositionEffectSourceParameter(name);}
        static GlassEffect Diffuse(IGraphicsEffectSource source,float sigma)
        {
            // 标准差、均衡优化、硬边界。每段独立计算，避免在端点混入透明黑色。
            return new GlassEffect(Gaussian,"ClearBarBlur",new[]{source},sigma,1u,1u);
        }

        // Windows 不接受直接变换背景画刷。先在原坐标采样，再让 LayerVisual
        // 将子内容作为 Backdrop 输入，变换只作用于已经合成的这一小片。
        internal static GlassEffect Scene()
        {
            return new GlassEffect(ColorMatrix,"SceneColor",new[]{Input("Scene")},
                new float[]{1,0,0,0, 0,1,0,0, 0,0,1,0, 0,0,0,1, 0,0,0,0},1u,false);
        }

        internal static GlassEffect Warp(Refraction.Band band,bool vertical)
        {
            // Direct2D 需要从源到目标的逆向矩阵。只在长轴缩放，短轴整像素平移。
            float scale=1/band.Scale,shift=-band.Offset*scale;
            float[] transform=vertical?new float[]{1,0,0,scale,-band.Delta,shift}:
                new float[]{scale,0,0,1,shift,-band.Delta};
            return new GlassEffect(Affine,"Warp",new[]{Input("Backdrop")},1u,1u,transform,0f);
        }

        internal static GlassEffect Finish()
        {
            // 先拼好所有行再做亚像素抗锯齿。SourceAtop 保持原 alpha，
            // 全屏切换中若系统暂时没有背景，不留下有色的空条。
            var surface=Diffuse(Input("Backdrop"),Refraction.Antialias);
            return new GlassEffect(Composite,"Surface",new IGraphicsEffectSource[]{surface,Input("Light")},6u);
        }

        // 2026/12/29 09:48:51  Xy9peng  实测原高斯与无色亚克力的扩散宽度接近，单独加宽无色高斯。
        /// <summary>根据任务栏物理高度 height 返回高斯标准差。桌面和预览共享比例，高缩放时限制合成开销。</summary>
        internal static float Sigma(int height)
        {
            return Math.Min(88f,height*1.2f);
        }
        internal static CompositionEffectBrush Blur(Compositor owner,CompositionBackdropBrush scene,float sigma)
        {
            using(var factory=owner.CreateEffectFactory(Diffuse(Input("Scene"),sigma)))
            {
                var brush=factory.CreateBrush();
                try{brush.SetSourceParameter("Scene",scene);return brush;}
                catch{brush.Dispose();throw;}
            }
        }
    }
}
