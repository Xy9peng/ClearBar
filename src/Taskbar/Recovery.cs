// 2026/12/28 12:52:10  Xy9peng  按目标屏幕读取窗口颜色和恢复原值。
// 2026/12/23 10:16:45  Xy9peng  按窗口代际核实还原结果，保留可重试的原值。
// 2026/12/23 09:53:15  Xy9peng  独立窗口外观管理。先核实可还原性，再按屏幕保存和恢复原值。
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace ClearBar
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct Accent
    {
        public int Mode,Flags;
        public uint Color;
        public int Animation;

        /// <summary>由 style 生成对应的窗口属性，返回透明、亚克力或纯色策略，无副作用。</summary>
        internal static Accent ForStyle(int style,DisplayProfile profile=null)
        {
            // 传统窗口的亚克力策略在 alpha 全零时会禁用模糊，使用最小非零值。
            profile=profile??Engine.Editing;
            uint color=style==1 && profile.AutoAcrylic ? 0x01000000u : profile.ColorValue(style);
            return new Accent{Mode=style==0?2:style==1?4:1,Flags=2,Color=color};
        }
    }

    internal sealed class Recovery
    {
        sealed class Snapshot
        {
            public uint Owner;
            public Accent Original,Last;
        }
        readonly Dictionary<IntPtr,Snapshot> changed=new Dictionary<IntPtr,Snapshot>();
        readonly Probe probe;

        /// <summary>使用 windows 访问本次会话的任务栏。构造时不读写桌面，无返回值。</summary>
        internal Recovery(Probe windows)
        {
            probe=windows;
        }

        /// <summary>向系统任务栏请求 style。返回可读回新值的窗口数，total 返回总数，xaml 返回独立背景窗口数。</summary>
        internal int Apply(int style,out int total,out int xaml,DisplayProfile profile=null)
        {
            List<IntPtr> windows=probe.Read();
            total=windows.Count;
            xaml=0;
            int accepted=0;
            foreach(IntPtr window in new List<IntPtr>(changed.Keys))
            {
                if(probe.Owner(window)!=changed[window].Owner)
                {
                    changed.Remove(window);
                }
            }
            foreach(IntPtr window in windows)
            {
                // 独立绘制的 XAML 背景会遮挡窗口级效果，不能将窗口调用成功当作画面已生效。
                if(probe.HasXaml(window))
                {
                    xaml++;
                    continue;
                }
                // 窗口级策略只能覆盖整条任务栏，无法表示分段区域。
                if(style==Engine.Split || Engine.Optical(style)) continue;
                uint owner=probe.Owner(window);
                var current=new Accent{Mode=-1};
                if(owner==0 || !probe.Access(window,ref current,false))
                {
                    continue;
                }
                Snapshot saved;
                if(!changed.TryGetValue(window,out saved) || saved.Owner!=owner || !saved.Last.Equals(current))
                {
                    saved=new Snapshot{Owner=owner,Original=current};
                }
                Accent requested=Accent.ForStyle(style,profile);
                if(!requested.Equals(current))
                {
                    if(probe.Owner(window)!=owner || !probe.Access(window,ref requested,true))
                    {
                        continue;
                    }
                    saved.Last=requested;
                    changed[window]=saved;
                    if(probe.Owner(window)!=owner || !probe.Access(window,ref current,false) || !current.Equals(requested))
                    {
                        continue;
                    }
                }
                accepted++;
            }
            return accepted;
        }

        /// <summary>仅还原仍属于原进程且仍为澄栏所设值的窗口，返回未成功恢复的数量。无参数。</summary>
        internal int Restore()
        {
            if(changed.Count==0)
            {
                return 0;
            }
            var windows=probe.Read();
            foreach(IntPtr window in new List<IntPtr>(changed.Keys))
            {
                var state=changed[window];
                if(probe.Owner(window)!=state.Owner)
                {
                    changed.Remove(window);
                    continue;
                }
                var current=new Accent{Mode=-1};
                if(!windows.Contains(window) || !probe.Access(window,ref current,false))
                {
                    continue;
                }
                // 桌面或其他工具已切换颜色时保留新值。仅当仍持有最后一次写入时恢复原值。
                if(current.Equals(state.Last))
                {
                    if(probe.Owner(window)!=state.Owner || !probe.Access(window,ref state.Original,true))
                    {
                        continue;
                    }
                    if(probe.Owner(window)==state.Owner && (!probe.Access(window,ref current,false) || !current.Equals(state.Original)))
                    {
                        continue;
                    }
                }
                changed.Remove(window);
            }
            return changed.Count;
        }
    }
}
