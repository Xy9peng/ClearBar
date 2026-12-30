using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace ClearBar
{
    // 相邻任务栏可共用一扇隐藏的分层源窗口。所有折射带引用同一张系统表面，
    // 裁剪和偏移在一次 DirectComposition 提交中生效，不逐行显示控件。
    internal sealed class EdgeProjection : IDisposable
    {
        // dcomp.h 的 x64 COM 布局。重载的动画/对象参数在常量参数之前。
        [ComImport,Guid("C37EA93A-E7AA-450D-B16F-9746CB0407F3"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Device
        {
            void Commit();
            void WaitForCommitCompletion();
            void GetFrameStatistics();
            void CreateTargetForHwnd(IntPtr hwnd,[MarshalAs(UnmanagedType.Bool)]bool topmost,out Target target);
            void CreateVisual(out Visual visual);
            void CreateSurface();
            void CreateVirtualSurface();
            void CreateSurfaceFromHandle();
            void CreateSurfaceFromHwnd(IntPtr source,out IntPtr surface);
        }
        [ComImport,Guid("EACDD04C-117E-4E17-88F4-D1B12B0E3D89"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Target
        {
            void SetRoot(Visual root);
        }
        [ComImport,Guid("4D93059D-097B-4651-9A60-F0F25116E2F3"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Visual
        {
            void AnimateX();
            void SetOffsetX(float x);
            void AnimateY();
            void SetOffsetY(float y);
            void SetTransform();
            void SetMatrix();
            void SetTransformParent();
            void SetEffect();
            void SetBitmapInterpolationMode();
            void SetBorderMode();
            void SetClipObject();
            void SetClip(ref SourceRect rect);
            void SetContent(IntPtr content);
            void AddVisual(Visual child,[MarshalAs(UnmanagedType.Bool)]bool above,Visual reference);
        }
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport("dcomp.dll")]
        static extern int DCompositionCreateDevice2(IntPtr renderingDevice,ref Guid iid,out Device device);

        [StructLayout(LayoutKind.Sequential)]
        internal struct SourceRect
        {
            internal float Left,Top,Right,Bottom;
            internal SourceRect(Refraction.Band band)
            {
                Left=band.X+band.DX;
                Top=band.Y+band.DY;
                Right=Left+band.Width;
                Bottom=Top+band.Height;
            }
        }

        // 2026/12/29 09:50:27  Xy9peng  同一窗口更换卡片布局时复用背景表面。
        Device device;
        Target target;
        IntPtr surface;

        internal void Attach(IntPtr output,IntPtr source,List<Refraction.Band> bands)
        {
            Guid iid=typeof(Device).GUID;
            Marshal.ThrowExceptionForHR(DCompositionCreateDevice2(IntPtr.Zero,ref iid,out device));
            device.CreateTargetForHwnd(output,false,out target);
            device.CreateSurfaceFromHwnd(source,out surface);
            Draw(bands);
        }

        /// <summary>从 bands 一次提交全部折射带，替换旧布局，不会重新创建系统背景。</summary>
        internal void Draw(List<Refraction.Band> bands)
        {
            Visual root=null;
            try
            {
                device.CreateVisual(out root);
                foreach(var band in bands)
                {
                    Visual slice;
                    device.CreateVisual(out slice);
                    try
                    {
                        // 裁剪框随视觉对象一起平移，所以先裁源坐标，再移回目标。
                        var rect=new SourceRect(band);
                        slice.SetClip(ref rect);
                        slice.SetOffsetX(-band.DX);
                        slice.SetOffsetY(-band.DY);
                        slice.SetContent(surface);
                        root.AddVisual(slice,true,null);
                    }
                    finally{Marshal.ReleaseComObject(slice);}
                }
                target.SetRoot(root);
                device.Commit();
                device.WaitForCommitCompletion();
            }
            finally
            {
                if(root!=null)Marshal.ReleaseComObject(root);
            }
        }

        public void Dispose()
        {
            if(target!=null){Marshal.ReleaseComObject(target);target=null;}
            if(surface!=IntPtr.Zero){Marshal.Release(surface);surface=IntPtr.Zero;}
            if(device!=null){Marshal.ReleaseComObject(device);device=null;}
        }
    }
}
