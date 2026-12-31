using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Shell;

namespace ClearBar
{
    // .NET Framework 的 WindowChrome 在收到桌面合成变化时会重新扩展边框。
    // 仅处理可确认的 WPF 玻璃边框失败，其他 UI 异常继续走原有恢复和报告流程。
    internal sealed class PanelComposition
    {
        internal const int Disabled=unchecked((int)0x80263001);
        int delay,remaining;
        long showing=-1;
        bool rendered;

        // 仅检查首次可见的面板。登录时隐藏、最小化及休眠期间均不累计等待时间。
        internal void VisibilityChanged(bool visible,long now)
        {
            showing=visible && !rendered?now:-1;
        }

        internal void Painted()
        {
            rendered=true;
            showing=-1;
        }

        internal bool MissingFirstFrame(long now)
        {
            if(showing<0 || rendered || now-showing<3000)return false;
            showing=-1;
            return true;
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmIsCompositionEnabled(out bool enabled);

        // 初次创建 WindowChrome 之前判定系统合成能力，避免在桌面未就绪时扩展整窗玻璃。
        internal static bool Available()
        {
            bool enabled;
            return DwmIsCompositionEnabled(out enabled)==0 && enabled;
        }
        internal bool Pending {get{return delay!=0;}}

        [StructLayout(LayoutKind.Sequential)]
        struct Margins {internal int Left,Right,Top,Bottom;}
        [DllImport("dwmapi.dll")]
        static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd,ref Margins margins);

        internal static bool ChromeFrame(MethodBase method)
        {
            Type type=method==null?null:method.DeclaringType;
            return type!=null && type.Assembly==typeof(WindowChrome).Assembly &&
                type.FullName=="System.Windows.Shell.WindowChromeWorker" &&
                (method.Name=="_ExtendGlassFrame" || method.Name=="_RestoreGlassFrame" || method.Name=="_UpdateFrameState");
        }

        internal static bool IsFrameLoss(Exception error,StackTrace trace=null)
        {
            if(!(error is COMException) || error.HResult!=Disabled)return false;
            try
            {
                var stack=trace??new StackTrace(error,false);
                for(int i=0;i<Math.Min(stack.FrameCount,8);i++)
                    if(ChromeFrame(stack.GetFrame(i).GetMethod()))return true;
            }
            catch(Exception){return false;}
            return false;
        }

        internal bool Lost()
        {
            if(Pending)return false;
            delay=remaining=1;
            return true;
        }

        // 复用现有秒表节拍。稳定期不探测，故障期 1、2、4、8、16、30 秒退避。
        internal bool Due()
        {
            if(!Pending || --remaining>0)return false;
            delay=remaining=Math.Min(30,delay*2);
            return true;
        }
        internal void Wake(){if(Pending)remaining=1;}

        internal static int Extend(IntPtr hwnd)
        {
            var margins=new Margins{Left=-1,Right=-1,Top=-1,Bottom=-1};
            return DwmExtendFrameIntoClientArea(hwnd,ref margins);
        }

        internal bool Recovered(int result)
        {
            if(!Pending || result!=0)return false;
            delay=remaining=0;
            return true;
        }
    }
}
