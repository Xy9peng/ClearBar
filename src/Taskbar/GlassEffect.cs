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
    }
    [ComVisible(true),ClassInterface(ClassInterfaceType.None)]
    sealed class GlassEffect : IGraphicsEffect, IGraphicsEffectSource, IEffectInterop
    {
        readonly Guid id;
        readonly float sigma;
        readonly CompositionEffectSourceParameter source;
        public string Name {get;set;}
        internal GlassEffect(float radius)
        {
            id=new Guid("1feb6d69-2fe6-4ac9-8c58-1d7f93e7a6a5");
            sigma=radius;
            source=new CompositionEffectSourceParameter("Scene");
            Name="ClearBarBlur";
        }
        public void GetEffectId(out Guid effect){effect=id;}
        public int GetNamedPropertyMapping(string name,out uint index,out uint mapping)
        {
            index=mapping=0;
            return unchecked((int)0x80070057);
        }
        public void GetPropertyCount(out uint count){count=3;}
        public void GetProperty(uint index,out IntPtr value)
        {
            var factory=(IValues)WindowsRuntimeMarshal.GetActivationFactory(typeof(PropertyValue));
            // 标准差、均衡优化、硬边界。仅模糊真实背景，不混入图标、预设颜色或壁纸。
            if(index==0)factory.Single(sigma,out value);
            else if(index<=2) factory.UInt32(1,out value);
            else throw new ArgumentOutOfRangeException("index");
        }
        public void GetSource(uint index,out IntPtr source)
        {
            if(index!=0)throw new ArgumentOutOfRangeException("index");
            source=Marshal.GetComInterfaceForObject(this.source,typeof(IGraphicsEffectSource));
        }
        public void GetSourceCount(out uint count){count=1;}
        // 2026/12/29 09:48:51  Xy9peng  实测原高斯与无色亚克力的扩散宽度接近，单独加宽无色高斯。
        /// <summary>根据任务栏物理高度 height 返回高斯标准差。桌面和预览共享比例，高缩放时限制合成开销。</summary>
        internal static float Sigma(int height)
        {
            return Math.Min(88f,height*1.2f);
        }
        internal static CompositionEffectBrush Blur(Compositor owner,CompositionBackdropBrush scene,float sigma)
        {
            using(var factory=owner.CreateEffectFactory(new GlassEffect(sigma)))
            {
                var brush=factory.CreateBrush();
                try{brush.SetSourceParameter("Scene",scene);return brush;}
                catch{brush.Dispose();throw;}
            }
        }
    }
}
