// 2026/12/30 16:07:00  Xy9peng  分段仅调输入法或箭头时也启用原生前景。
// 2026/12/29 17:47:09  Xy9peng  本屏原生与合成都失效时，允许在桌面真正就绪后重新交接。
// 2026/12/29 16:15:15  Xy9peng  普通分段也可单用系统图标，首页报告实际未应用的前景项。
// 2026/12/28 12:52:10  Xy9peng  按实际任务栏调度原生、分段和实时合成。所有异步续体只持有本屏状态。
using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace ClearBar
{
    internal sealed partial class App
    {
        sealed class BarSession
        {
            readonly App app;
            readonly Segments scanner,segments;
            readonly TaskbarGuard guard;
            readonly Recovery recovery;
            readonly TaskbarLayer whole;
            readonly RenderTrace trace=new RenderTrace();
            internal readonly NativeTaskbar native;
            internal readonly GapMaterial gaps;
            internal readonly DisplayProfile profile;
            internal readonly DisplayTarget target;
            internal int style,route;
            internal bool overrideActive;
            internal FullscreenAction fullscreenAction;
            internal bool Suspended {get{return fullscreenAction!=FullscreenAction.Keep;}}
            internal string renderer="",title="",detail="";
            string reportedRenderer;
            int reportedMode=-1,reportedError;
            // 2026/12/29 10:03:07  Xy9peng  把仅图标成功、待登录和未应用区分开，分段重新测量不重复移动。
            StartOptions reportedStart;
            internal string AppearanceWarning="";
            internal bool ok;
            internal int RouteError{get{return RenderTrace.RouteError(ok,native.Active,native.LastError);}}
            internal bool Dirty=true;
            internal bool Retired {get{return retired;}}
            internal bool Fallback {get{return usingFallback;}}
            internal bool Pending {get{return native.PollSoon && !usingFallback && !Suspended && Engine.NativePreferred;}}
            bool retired,scanning,preparing,renderingParked,usingFallback,allXaml;
            bool refreshLayout=true;
            int generation,frameDelay;
            FrameIssue frameIssue;
            internal int untilCheck=1;
            bool quitting {get{return app.quitting || retired;}}
            IntPtr Controller {get{return app.Controller;}}

            /// <summary>将 owner 的共享保护和逐屏 display、settings 绑定，只分配惰性渲染器，不改动桌面。</summary>
            internal BarSession(App owner,DisplayTarget display,DisplayProfile settings)
            {
                app=owner;
                target=display;
                profile=settings;
                style=profile.Normal;
                var probe=new DisplayProbe(display);
                scanner=new Segments(probe);
                segments=app.segments;
                guard=app.guard;
                recovery=new Recovery(probe);
                native=new NativeTaskbar(new NativeTransport(probe){Log=trace});
                gaps=new GapMaterial(probe,settings);
                gaps.MediaChanged+=delegate
                {
                    if(quitting){return;}
                    if(app.editing==this && app.mediaChooser!=null){app.ShowMediaSettings();}
                    untilCheck=1;
                };
                whole=new TaskbarLayer(guard,OnFrameLost,probe,settings){Trace=trace};
            }

            /// <summary>按本屏 condition 计算临时效果，返回是否需要重新提交。只更改本屏规则状态。</summary>
            internal bool Decide(WindowCondition condition)
            {
                var decision=WindowDecision.Resolve(condition,profile.Normal,profile.Targets[profile.Normal],
                    Engine.Fullscreen,overrideActive);
                bool changed=style!=decision.Style || fullscreenAction!=decision.Action || overrideActive!=decision.Override;
                if(changed)
                {
                    if(style!=decision.Style && Engine.IsMedia(style)){gaps.StopMedia();}
                    style=decision.Style;
                    fullscreenAction=decision.Action;
                    overrideActive=decision.Override;
                    renderingParked=false;
                    Invalidate(false);
                }
                return changed;
            }

            /// <summary>废弃该屏尚未提交的布局，retry 为真时重试原生连接和失败媒体。</summary>
            internal void Invalidate(bool retry)
            {
                generation++;
                frameDelay=0;
                Dirty=refreshLayout=true;
                if(retry)
                {
                    if(gaps.Degraded)gaps.Dispose();
                    native.Retry();
                    usingFallback=false;
                    if(gaps.MediaFailed){gaps.StopMedia();}
                }
            }

            GlassTransition glassTransition;
            GlassReturn glassReturn;
            internal bool HasGlassObservation {get{return glassReturn!=null;}}
            internal void ObserveGlass(bool active,IntPtr? full)
            {
                if(!active || quitting || style!=Engine.Liquid || Engine.Fullscreen!=FullscreenAction.Keep ||
                    target.Bar==IntPtr.Zero || target.Monitor==IntPtr.Zero)
                {glassTransition=null;glassReturn=null;return;}
                if(!full.HasValue)return;
                if(glassReturn==null)glassReturn=new GlassReturn();
                bool covered=full.Value==target.Monitor;
                if(!Engine.Logging)glassTransition=null;
                else if(glassTransition==null)glassTransition=new GlassTransition();
                bool report=glassTransition!=null && glassTransition.Record(covered,Environment.TickCount);
                if(glassReturn.Change(covered))
                {
                    var live=gaps.ActiveGlass(target.Bar);
                    if(live!=null)ResumeGlass(glassReturn,glassReturn.Epoch,live,target.Bar,target.Monitor,report);
                }
                if(report)
                {
                    try{trace.Write("Glass "+(covered?"Enter ":"Leave ")+gaps.GlassPath(target.Bar));}
                    catch(Exception){}
                }
            }

            async void ResumeGlass(GlassReturn state,int ticket,LiveEdges live,IntPtr bar,IntPtr monitor,bool report)
            {
                // 等待桌面重新参与合成，再覆盖一次迟到的约 700ms 交接。无逐帧轮询。
                foreach(int delay in new[]{48,752})
                {
                    try
                    {
                        await Task.Delay(delay);
                        if(quitting || app.topologyDirty || state!=glassReturn || !state.Current(ticket) ||
                            target.Bar!=bar || target.Monitor!=monitor || style!=Engine.Liquid ||
                            Engine.Fullscreen!=FullscreenAction.Keep || gaps.ActiveGlass(bar)!=live)return;
                        var full=app.windows.CurrentCoverage();
                        if(!full.HasValue)continue;
                        if(full.Value==monitor){state.Change(true);return;}
                        bool applied=live.Rebind();
                        if(report)trace.Write("Glass "+(delay==48?"Early ":"Late ")+(applied?"Bound":"Skipped"));
                    }
                    catch(Exception)
                    {
                        if(report)try{trace.Write("Glass "+(delay==48?"Early ":"Late ")+"Failed");}catch(Exception){}
                    }
                }
            }

            // 桌面重新可用时丢弃未提交的旧取帧。健康的屏幕、休眠策略和主动禁用 XAML 的选择不变。
            internal void DesktopReturned()
            {
                if(quitting || Suspended || ok || target.Bar==IntPtr.Zero)return;
                Invalidate(usingFallback && Engine.NativePreferred && native.CanRediscover);
                untilCheck=1;
            }

            string MissingForeground()
            {
                if(!usingFallback || native.LastError==0)return Locale.Text("FrameWait");
                return "XAML 0x"+native.LastError.ToString("X8")+" · "+Locale.Text("FrameWait");
            }

            /// <summary>登记本屏 text、more 和成功状态 passed，刷新总提示及实际渲染路径。</summary>
            void Set(string text,string more,bool passed)
            {
                if(quitting){return;}
                if(passed && !Suspended)
                {
                    frameDelay=0;
                    frameIssue=FrameIssue.None;
                    trace.Recovered();
                }
                bool liquid=passed && !Suspended && profile.Material(style)==Engine.Liquid;
                bool loadingGlass=liquid && gaps.Pending;
                bool glassFallback=liquid && gaps.Degraded && !loadingGlass;
                if(loadingGlass)
                {
                    // 2026/12/29 10:46:34  Xy9peng  与原生连接共用短期复查。等折射就绪后停止，避免多等一次秒钟轮询。
                    app.desktopWait.Start();
                    untilCheck=1;
                    text=Locale.Text("Loading");
                    more=Locale.Text("Liquid")+" · "+text;
                    passed=false;
                }
                if(glassFallback)
                {
                    text=Locale.Text(style==Engine.Split?"Split":"Gaussian");
                    string suffix=" · "+Locale.Text("Gaussian");
                    if(!renderer.EndsWith(suffix,StringComparison.Ordinal))renderer+=suffix;
                    more=Locale.Text("GlassFallback")+" · "+more;
                }
                AppearanceWarning="";
                if(passed && !Suspended && native.Compatibility)
                    AppearanceWarning=Locale.Text("OldMaterial");
                else if(passed && !Suspended && NativeTransport.Included && profile.Start.Requested)
                {
                    if(native.AppliedStart!=profile.Start)
                    {
                        AppearanceWarning=Locale.Text(native.LegacyStart && Engine.NativePreferred?"StartPending":"StartFallback");
                    }
                    else if(profile.Start.Left && !native.StartMoved)
                    {
                        AppearanceWarning=Locale.Text("StartIconOnly");
                    }
                }
                if(passed && !Suspended && profile.IconMode!=0 && native.Active && !SystemParameters.HighContrast &&
                    (native.LegacyIcons || native.MissingIcons))
                {
                    if(AppearanceWarning!=""){AppearanceWarning+=" · ";}
                    AppearanceWarning+=Locale.Text(native.LegacyIcons?"SystemIconsPending":"SystemIconsFallback");
                }
                if(AppearanceWarning!=""){more=AppearanceWarning+" · "+more;}
                int next=glassFallback?Diagnostics.GaussianFallback:!passed?(loadingGlass || text==Locale.Text("Wait")?4:5):
                    Suspended?(fullscreenAction==FullscreenAction.Pause?7:8):style==Engine.Split?3:native.Active?1:allXaml?2:6;
                bool changed=title!=text || detail!=more || ok!=passed || route!=next || renderer!=reportedRenderer;
                changed|=reportedStart!=native.AppliedStart;
                reportedStart=native.AppliedStart;
                reportedRenderer=renderer;
                title=text;
                detail=more;
                ok=passed;
                route=next;
                if((changed || reportedMode!=style || reportedError!=native.LastError) && Engine.Logging)
                {
                    reportedMode=style;
                    reportedError=native.LastError;
                    int routeError=RouteError;
                    if(Engine.IsMedia(style) && !Suspended)
                    {
                        if(gaps.MediaFailed)trace.Write("Media Failed");
                        else if(profile.MediaFile(style).Length==0)trace.Write("Media Empty");
                        else if(passed)trace.Write("Media Ready");
                    }
                    Diagnostics.RenderState(app.screens.IndexOf(this),style,route,routeError);
                    Diagnostics.Record(style,route,routeError);
                    trace.Write(string.Format(System.Globalization.CultureInfo.InvariantCulture,"Route {0} {1} {2}{3} 0x{4:X8}",
                        style,route,usingFallback?1:0,passed?1:0,routeError));
                }
                app.pointerTimer.IsEnabled=segments.Applied.Count>0 && guard.Alive;
                if(changed || app.status.Text==Locale.Text("Loading") || app.status.Text==Locale.Text("Error"))
                {
                    app.RenderStatus();
                }
            }

            /// <summary>释放本屏的渲染目标并取消异步提交。返回是否已确认恢复，失败可重试。</summary>
            internal bool Release()
            {
                retired=true;
                generation++;
                gaps.Dispose();
                int failed=0;
                if(target.Bar!=IntPtr.Zero){segments.Update(null,out failed,target.Bar);}
                bool restored=native.Restore(Controller);
                bool layer=whole.Stop(),safe=recovery.Restore()==0;
                trace.Write("Release "+(restored?"1":"0")+(layer?"1":"0")+(safe && failed==0?"1":"0"));
                return restored && layer && safe && failed==0;
            }

            /// <summary>在本屏隔离渲染异常。operation 失败时恢复该屏并安排重试。</summary>
            internal void Try(Action operation)
            {
                if(quitting){return;}
                try{operation();}
                catch(Exception error)
                {
                    TaskbarGuard.Log("display render",error);
                    untilCheck=5;
                    gaps.Dispose();
                    int failed;
                    if(target.Bar!=IntPtr.Zero){segments.Update(null,out failed,target.Bar);}
                    whole.Stop();
                    native.Restore(Controller);
                    recovery.Restore();
                    Set(Locale.Text("Retry"),Locale.Text("Restore"),false);
                }
            }

            /// <summary>暂停时保留本屏播放进度，停止时归还媒体资源。两种状态都先恢复系统任务栏。</summary>
            void SuspendRendering()
            {
                // 还给系统的是真实、可交互的任务栏，不能将旧时钟或电量留成冻结的图像。
                bool park=fullscreenAction==FullscreenAction.Pause;
                if(!renderingParked)
                {
                    int failed;
                    segments.Update(null,out failed,target.Bar);
                    bool restored=native.Restore(Controller);
                    restored&=whole.Stop(park);
                    restored&=recovery.Restore()==0;
                    if(park) gaps.Park(); else gaps.Dispose();
                    if(!restored || failed!=0)
                    {
                        untilCheck=1;
                        Set(Locale.Text("Retry"),Locale.Text("Restore"),false);
                        return;
                    }
                    renderingParked=true;
                }
                untilCheck=20;
                renderer=Locale.Text("System");
                Set(Locale.Text(park?"PauseDraw":"StopDraw"),Locale.Text("FullWindow"),true);
            }
            /// <summary>前景帧中断时撤销材质，并通知用户系统外观已接管。无参数和返回值。</summary>
            void OnFrameLost()
            {
                gaps.Dispose();
                untilCheck=5;
                Set(Locale.Text("Retry"),Locale.Text("Restore"),false);
            }

            /// <summary>后台读取按钮位置，回到界面线程复核模式后更新分段，丢弃切换前的结果。无参数和返回值。</summary>
            async void CheckSegments()
            {
                if(scanning)
                {
                    return;
                }
                scanning=true;
                int version=generation;
                try
                {
                    bool refresh=refreshLayout;
                    refreshLayout=false;
                    // 先移除自有材质，让 Windows 在读取布局期间按真实背景刷新自身的磨砂采样。
                    // 延后到裁剪时才隐藏会使静止桌面缓存上一种模式的颜色。
                    gaps.Hide();
                    bool separate=native.StartMoved;
                    var layouts=await Task.Run(()=>scanner.Scan(refresh || separate,separate));
                    if(quitting || generation!=version)
                    {
                        return;
                    }
                    int failed;
                    int count=segments.Update(layouts,out failed,target.Bar);
                    if(separate && count==0 && failed==0)
                    {
                        native.DeclineLayout(profile.Start);
                        if(native.Restore(Controller)){refreshLayout=Dirty=true;return;}
                        failed++;
                    }
                    bool foregroundRestored=whole.Stop(true);
                    if(!foregroundRestored) failed++;
                    // 其他屏幕仍可继续跟踪分段区域。
                    if(failed!=0)
                    {
                        Set(Locale.Text("Retry"),Locale.Text("Restore"),false);
                    }
                    else if(count==0)
                    {
                        Set(Locale.Text("Wait"),Locale.Text("NoSpace"),false);
                    }
                    else
                    {
                        bool all=count==layouts.Count;
                        Set(all?Locale.Text("Split"):Locale.Text("Partial"),count+" / "+layouts.Count+" "+Locale.Text("SplitInfo"),all);
                    }
                }
                catch(Exception ex)
                {
                    RenderTrace.Settings("ScanFail",ex.HResult);
                    if(!quitting && generation==version)
                    {
                        gaps.Dispose();
                        whole.Stop();
                        int failed;
                        segments.Update(null,out failed,target.Bar);
                        Set(Locale.Text("Retry"),Locale.Text("Restore"),false);
                    }
                }
                finally
                {
                    scanning=false;
                    if(!quitting && (version!=generation || Dirty))
                    {
                        Try(Check);
                    }
                }
            }

            bool splitPrepared;

            /// <summary>撤回本屏失效的分段布局与透明背景，显示 reason 指定的提示。</summary>
            void RestoreSplit(string reason)
            {
                untilCheck=1;
                int failed;
                segments.Update(null,out failed,target.Bar);
                bool restored=whole.Stop();
                restored&=native.Restore(Controller);
                restored&=recovery.Restore()==0;
                gaps.Dispose();
                if(failed!=0 || !restored)
                    Set(Locale.Text("Retry"),Locale.Text("Restore"),false);
                else
                    Set(Locale.Text("Wait"),Locale.Text(reason),false);
            }

            /// <summary>核对 total 个目标的磨砂分段，nativeSplit 指示原生路径。布局不完整时恢复或报告并返回真。</summary>
            bool IncompleteSplit(int total,bool nativeSplit=false)
            {
                if(style!=Engine.Split || !profile.SplitGlass) return false;
                total=Math.Max(total,gaps.SplitTotal);
                int count=gaps.SplitApplied;
                if(nativeSplit && count>0)
                {
                    if(!native.Restore(Controller,gaps.HasSplit))
                    {
                        untilCheck=1;
                        Set(Locale.Text("Retry"),Locale.Text("Restore"),false);
                        return true;
                    }
                    count=Math.Min(count,native.Count);
                }
                if(count==0){RestoreSplit("NoSpace");return true;}
                if(count==total) return false;
                untilCheck=1;
                Set(Locale.Text("Partial"),count+" / "+total+" "+Locale.Text("SplitInfo"),false);
                return true;
            }

            /// <summary>后台读取分段边界后再交给当前渲染器。无参数和返回值，切换期间丢弃过期结果。</summary>
            async void CheckGlassSplit()
            {
                if(scanning){return;}
                scanning=true;
                int version=generation;
                try
                {
                    bool refresh=refreshLayout;
                    refreshLayout=false;
                    bool separate=native.StartMoved;
                    var layouts=await Task.Run(()=>scanner.Scan(refresh || separate,separate));
                    if(quitting || version!=generation){return;}
                    if(!System.Linq.Enumerable.Any(layouts.Values,layout=>layout!=null))
                    {
                        if(separate){native.DeclineLayout(profile.Start);refreshLayout=true;}
                        RestoreSplit(layouts.Count==0?"NoBar":"NoSpace");
                        return;
                    }
                    gaps.SplitAreas=layouts;
                    splitPrepared=true;
                    Check();
                }
                catch(Exception error)
                {
                    TaskbarGuard.Log("split material",error);
                    if(!quitting && version==generation) Try(delegate{RestoreSplit("Blur");});
                }
                finally
                {
                    scanning=false;
                    splitPrepared=false;
                    if(!quitting && (version!=generation || Dirty)){Try(Check);}
                }
            }

            /// <summary>为 total 个任务栏异步准备新前景。等待期间仍显示原有分段，只在本次选择仍有效时提交。无返回值。</summary>
            async void CheckWhole(int total)
            {
                preparing=true;
                int version=generation;
                try
                {
                    var frames=whole.Prepare(segments.Applied,()=>!quitting && generation==version && !app.topologyDirty);
                    if(frames!=null)
                    {
                        // 让合成器与取帧并行准备目标色。系统暂时不响应时保留可操作的面板。
                        gaps.Prepare(style);
                        var completed=await Task.WhenAny(frames,Task.Delay(1400));
                        if(quitting || generation!=version)
                        {
                            return;
                        }
                        if(completed!=frames || Array.IndexOf(await frames,false)>=0)
                        {
                            WaitForFrame(completed!=frames?FrameIssue.Deadline:whole.Issue);
                            return;
                        }
                    }
                    if(!whole.Apply(gaps,style))
                    {
                        WaitForFrame(FrameIssue.Apply);
                        return;
                    }
                    int failed;
                    segments.Update(null,out failed,target.Bar);
                    if(failed!=0)
                    {
                        WaitForFrame(FrameIssue.Apply);
                        return;
                    }
                    if(IncompleteSplit(total)) return;
                    if(Engine.IsMedia(style) && (profile.MediaFile(style).Length==0 || gaps.MediaFailed))
                    {
                        Set(Locale.Text(Engine.Modes[style]),Locale.Text(gaps.MediaFailed?"MediaError":style==Engine.Picture?"MissingImage":"Missing"),false);
                        return;
                    }
                    Set(Locale.Text(Engine.Modes[style]),total+" / "+total+" "+
                        (usingFallback?Locale.Text("NativeFallback")+" 0x"+native.LastError.ToString("X8"):Locale.Text("FullInfo")),true);
                }
                catch(Exception ex)
                {
                    if(!quitting && version==generation)
                    {
                        TaskbarGuard.Log("taskbar",ex);
                        WaitForFrame(FrameIssue.Prepare);
                    }
                }
                finally
                {
                    preparing=false;
                    if(!quitting && (version!=generation || Dirty))
                    {
                        // 等待期间的连续选择只执行最后一次。
                        Try(Check);
                    }
                }
            }

            // 预期的取帧失败不通过异常循环重试。还原未完成时保持快速复查，绝不延迟归还任务栏。
            void WaitForFrame(FrameIssue issue)
            {
                int failed;
                segments.Update(null,out failed,target.Bar);
                bool restored=whole.Stop() && failed==0;
                gaps.Dispose();
                frameDelay=restored?TaskbarLayer.RetrySeconds(frameDelay):0;
                untilCheck=restored?frameDelay:1;
                if(Engine.Logging)
                {
                    string loss=trace.Loss(issue,untilCheck,restored,Environment.TickCount,trace.Frame);
                    if(loss!=null)Diagnostics.RenderBatch(loss);
                }
                if(frameIssue!=issue)
                {
                    frameIssue=issue;
                    Diagnostics.CaptureIssue(issue);
                }
                Set(Locale.Text("Retry"),restored?MissingForeground():Locale.Text("Restore"),false);
            }

            /// <summary>检查本屏端点及实际提交结果，返回是否已处理。恢复成功后才允许切到合成路径。</summary>
            bool CheckNative()
            {
                bool glassSplit=style==Engine.Split && profile.SplitGlass;
                bool media=Engine.IsMedia(style);
                bool textOnly=style==Engine.Split && !glassSplit &&
                    (profile.HasForeground || profile.Start.Requested) &&
                    !SystemParameters.HighContrast;
                // 2026/12/29 12:00:05  Xy9peng  多屏亚克力沿用相同的自有着色层，副屏可独立刷新，图标仍由系统绘制。
                bool sharedAcrylic=style==1 && app.screens.Count>1 && NativeTransport.Included && Engine.NativePreferred &&
                    (profile.AutoAcrylic || profile.Tint==Engine.DefaultTint) && GapMaterial.BlurAvailable;
                bool custom=Engine.Optical(style) || glassSplit || media || (style==2 && profile.DarkTint!=Engine.DefaultDark) ||
                    sharedAcrylic || (style==1 && !profile.AutoAcrylic && profile.Tint!=Engine.DefaultTint);
                bool wanted=NativeTransport.Included && Engine.NativePreferred && (NativeTaskbar.Supports(style) || custom || textOnly);
                trace.Select(app.screens.IndexOf(this)+1,app.screens.Count,target,style,fullscreenAction,wanted,custom,textOnly);
                if(!wanted || (usingFallback && native.LateReady((route==4 || route==5) && whole.Areas.Count==0))) usingFallback=false;
                if(!wanted || usingFallback)
                {
                    if(native.Restore(Controller))
                    {
                        renderer=Locale.Text(style==Engine.Split?"Split":"Composite");
                        return false;
                    }
                    renderer=Locale.Text("Retry");
                    Set(Locale.Text("Retry"),Locale.Text("Restore"),false);
                    return true;
                }
                // 系统分段保留背景与输入区域，只在已有分段流程内叠加文字样式。
                if(textOnly)
                {
                    if(profile.Start.Requested && !guard.EnsureMonitor())
                    {
                        native.Restore(Controller);
                        Set(Locale.Text("Retry"),Locale.Text("Restore"),false);
                        return true;
                    }
                    var ink=native.Apply(Controller,Engine.Split,0,null,profile);
                    renderer=ink==NativeResult.Active?"XAML":Locale.Text("Split");
                    usingFallback=ink==NativeResult.Fallback;
                    return ink==NativeResult.Restoring;
                }
                if(whole.Areas.Count!=0 || !custom)
                {
                    // 从合成切回原生时，沿用同一媒体的解码器和时间轴。
                    if(media) gaps.Park(); else gaps.Hide();
                }
                int failed;
                segments.Update(null,out failed,target.Bar);
                if(!whole.Stop() || failed!=0 || recovery.Restore()!=0 || !guard.EnsureMonitor())
                {
                    native.Restore(Controller);
                    renderer=Locale.Text("Retry");
                    Set(Locale.Text("Retry"),Locale.Text("Restore"),false);
                    return true;
                }
                bool before=native.StartMoved;
                var result=native.Apply(Controller,custom?0:style,profile.BarTransparency,
                    glassSplit?gaps.SplitAreas:null,profile);
                if(glassSplit && native.StartMoved!=before)
                {
                    // 旧布局可能把开始按钮当成空白。丢弃该次测量，待原生变换完成后再取各组边界。
                    gaps.Hide();
                    gaps.SplitAreas=null;
                    refreshLayout=Dirty=true;
                    return true;
                }
                if(result==NativeResult.Active)
                {
                    if(custom && !gaps.BehindNative(style))
                    {
                        gaps.Hide();
                        // 可选材质不可用时，默认色和无着色仍可沿用原生亚克力。
                        if(sharedAcrylic && native.Apply(Controller,style,profile.BarTransparency,null,profile)==NativeResult.Active)
                        {
                            renderer="XAML";
                            Set(Locale.Text(Engine.Modes[style]),native.Count+" / "+native.Count+" "+Locale.Text("NativeActive"),true);
                            return true;
                        }
                        native.Restore(Controller);
                        gaps.Dispose();
                        Set(Locale.Text("Retry"),Locale.Text("Blur"),false);
                        return true;
                    }
                    renderer="XAML";
                    if(glassSplit && IncompleteSplit(native.Count,true)) return true;
                    if(media && (profile.MediaFile(style).Length==0 || gaps.MediaFailed))
                    {
                        Set(Locale.Text(Engine.Modes[style]),Locale.Text(gaps.MediaFailed?"MediaError":style==Engine.Picture?"MissingImage":"Missing"),false);
                        return true;
                    }
                    Set(Locale.Text(Engine.Modes[style]),native.Count+" / "+native.Count+" "+Locale.Text("NativeActive"),true);
                    return true;
                }
                if(result==NativeResult.Fallback)
                {
                    renderer=Locale.Text("Composite");
                    usingFallback=true;
                    return false;
                }
                if(result==NativeResult.Waiting && native.PollSoon) app.desktopWait.Start();
                renderer=Locale.Text(result==NativeResult.Waiting?"NativePending":"Retry");
                Set(Locale.Text("Wait"),Locale.Text(result==NativeResult.Waiting?"NativePending":"Restore"),false);
                return true;
            }

            /// <summary>提交本屏最新规则。桌面变更期间等待重新配对，避免旧回调向已移动的任务栏发令。</summary>
            internal void Check()
            {
                if(quitting || app.topologyDirty){return;}
                if(preparing || (scanning && !splitPrepared)){Dirty=true;return;}
                Dirty=false;
                untilCheck=1;
                if(target.Bar==IntPtr.Zero)
                {
                    trace.Select(app.screens.IndexOf(this)+1,app.screens.Count,target,style,fullscreenAction,false,false,false);
                    trace.Empty(false);
                    renderer=Locale.Text("System");
                    Set(Locale.Text("Wait"),Locale.Text("NoBar"),false);
                    return;
                }
                if(Suspended)
                {
                    trace.Select(app.screens.IndexOf(this)+1,app.screens.Count,target,style,fullscreenAction,false,false,false);
                    SuspendRendering();
                    return;
                }
                // 两端磨砂只改变澄栏自有材质的区域。标准分段仍走原有系统背景流程。
                if(style==Engine.Split && profile.SplitGlass && !splitPrepared)
                {
                    CheckGlassSplit();
                    return;
                }
                bool wasMoved=native.StartMoved;
                bool moving=NativeTransport.Included && Engine.NativePreferred && native.CanMoveStart(profile.Start);
                if((moving!=wasMoved || (wasMoved && refreshLayout)) && segments.Applied.ContainsKey(target.Bar))
                {
                    int pending;
                    segments.Update(null,out pending,target.Bar);
                    if(pending!=0){Set(Locale.Text("Retry"),Locale.Text("Restore"),false);return;}
                }
                if(CheckNative()) return;
                if(wasMoved!=native.StartMoved)
                {
                    refreshLayout=true;
                    // 撤销过期分段，禁止在旧孔洞上直接显示恢复后的系统按钮。
                    int pending;
                    segments.Update(null,out pending,target.Bar);
                    if(pending!=0){Set(Locale.Text("Retry"),Locale.Text("Restore"),false);return;}
                    if(style==Engine.Split && profile.SplitGlass){gaps.Hide();Dirty=true;return;}
                }
                if(style==Engine.Split && !profile.SplitGlass)
                {
                    if(recovery.Restore()!=0)
                    {
                        Set(Locale.Text("Retry"),Locale.Text("Restore"),false);
                        return;
                    }
                    // 首次以分段启动时也必须先有退出保护。保护丢失时先恢复区域，再重新接管。
                    if(!guard.Alive)
                    {
                        int pending;
                        segments.Update(null,out pending,target.Bar);
                        if(!whole.Stop() || pending!=0 || !guard.EnsureMonitor())
                        {
                            gaps.Dispose();
                            Set(Locale.Text("Retry"),Locale.Text("Restore"),false);
                            return;
                        }
                    }
                    CheckSegments();
                    return;
                }
                int total,xaml;
                int applied=recovery.Apply(style,out total,out xaml,profile);
                allXaml=total>0 && xaml==total;
                int failed;
                if(!allXaml || !segments.Applied.ContainsKey(target.Bar))
                {
                    // 只在初次读取旧记录或切回传统任务栏时先恢复区域。
                    segments.Update(null,out failed,target.Bar);
                    if(failed!=0)
                    {
                        Set(Locale.Text("Retry"),Locale.Text("Restore"),false);
                        return;
                    }
                }
                if(allXaml)
                {
                    CheckWhole(total);
                    return;
                }
                gaps.Dispose();
                if(!whole.Stop())
                {
                    Set(Locale.Text("Retry"),Locale.Text("Restore"),false);
                    return;
                }
                untilCheck=total==0?3:20;
                if(style==Engine.Split)
                {
                    // 传统任务栏的整条颜色回读不能证明已绘出两端分段。
                    untilCheck=3;
                    if(recovery.Restore()!=0) Set(Locale.Text("Retry"),Locale.Text("Restore"),false);
                    else Set(Locale.Text("Wait"),Locale.Text(total==0?"NoBar":"Blur"),false);
                }
                else if(total==0 || Engine.IsMedia(style) || Engine.Optical(style))
                {
                    if(Engine.Optical(style)) recovery.Restore();
                    Set(Locale.Text("Wait"),Locale.Text("NoBar"),false);
                }
                else if(applied==0)
                {
                    Set(Locale.Text("Wait"),Locale.Text("NoBar"),false);
                }
                else
                {
                    Set(applied==total?Locale.Text(Engine.Modes[style]):Locale.Text("Partial"),applied+" / "+total+" "+Locale.Text("Readback"),applied==total);
                }
            }
        }
    }
}
