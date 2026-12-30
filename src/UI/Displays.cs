// 2026/12/30 16:07:00  Xy9peng  切屏时同步回填输入指示器和托盘箭头的独立颜色。
// 2026/12/29 16:10:09  Xy9peng  选择屏幕时同时读回系统图标颜色，不回写其它屏幕。
// 2026/12/28 15:06:28  Xy9peng  按当前桌面源数量收起分屏入口，保留已断开屏幕的独立设置。
// 2026/12/28 13:50:42  Xy9peng  用实际桌面位置呈现可展开的图形选屏，切换配置按方向平移。
// 2026/12/28 12:52:10  Xy9peng  集中处理屏幕选择、托盘入口、热插拔和多屏状态。切换编辑目标不向任务栏发令。
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Forms=System.Windows.Forms;

namespace ClearBar
{
    internal sealed partial class App
    {
        readonly List<BarSession> screens=new List<BarSession>();
        readonly Probe desktop=new Probe();
        BarSession editing,trayTarget;
        Button displayChoice;
        Border displayPlan;
        CheckBox independent;
        bool syncDisplay,topologyDirty,reconnect,regionsReady;

        /// <summary>为 initialStyle 读取显示器身份，先确定编辑对象，稍后等主窗口就绪再绘制。</summary>
        void InitializeDisplays(int initialStyle)
        {
            Engine.Displays.Shared.Normal=initialStyle;
            ReadDisplays(desktop.Read());
        }

        /// <summary>按 bars 重建配对。保留身份、任务栏和设置均未改变的会话，失配时先撤销旧效果。</summary>
        bool ReadDisplays(List<IntPtr> bars)
        {
            var targets=DisplayTarget.Read(bars);
            if(targets.Count==0){targets.Add(new DisplayTarget{Key="",Name=""});}
            // 每轮只读一次身份，关联始终使用设备键，不把实时句柄或分辨率作为偏好索引。
            var map=Engine.Displays;
            var next=new List<BarSession>();
            foreach(var target in targets)
            {
                DisplayProfile settings=map.Resolve(target.Key);
                var retained=screens.Find(view=>view.target.Key==target.Key && view.profile==settings &&
                    view.target.Monitor==target.Monitor && view.target.Bar==target.Bar && !view.Retired);
                if(retained!=null)
                {
                    retained.target.Name=target.Name;
                    retained.target.Primary=target.Primary;
                    retained.target.Left=target.Left;
                    retained.target.Top=target.Top;
                    retained.target.Mirrored=target.Mirrored;
                    retained.target.Refresh=target.Refresh;
                    retained.target.Width=target.Width;
                    retained.target.Height=target.Height;
                    retained.Invalidate(reconnect);
                    next.Add(retained);
                }
                else{next.Add(new BarSession(this,target,settings));}
            }
            bool restored=true;
            foreach(var view in screens)
            {
                if(!next.Contains(view)){restored&=view.Release();}
            }
            if(!restored)
            {
                topologyDirty=true;
                Set(Locale.Text("Retry"),Locale.Text("Restore"),false);
                return false;
            }
            screens.Clear();
            screens.AddRange(next);
            CaptureDisplayState();
            topologyDirty=reconnect=false;
            trayTarget=null;
            var selected=map.Independent?screens.Find(view=>view.target.Key!="" && view.target.Key==map.Selected):null;
            editing=selected??screens.Find(CanEdit)??screens[0];
            Engine.Editing=editing.profile;
            Engine.PictureSelected=normalStyle==Engine.Picture;
            if(displayChoice!=null)
            {
                DisplayChoices();
                EditScreen(editing);
            }
            return true;
        }

        void CaptureDisplayState()
        {
            if(!Engine.Logging)return;
            Diagnostics.Topology(screens.Count);
            for(int i=0;i<screens.Count;i++)
            {
                var view=screens[i];
                Diagnostics.ScreenState(i,view.target,view.style,view.route,view.native.LastError);
            }
        }

        /// <summary>判断 view 是否可安全编辑。无法辨认的设备不允许覆盖已保存的独立外观。</summary>
        static bool CanEdit(BarSession view)
        {
            return !Engine.Displays.Independent || DisplayMap.ValidKey(view.target.Key);
        }

        /// <summary>返回 view 的系统源编号，优先以实际位置而非编号辨认屏幕。</summary>
        int DisplayNumber(BarSession view)
        {
            string name=view.target.Name;
            int number;
            int index=name.LastIndexOf("DISPLAY",StringComparison.OrdinalIgnoreCase);
            return index>=0 && int.TryParse(name.Substring(index+7),out number)?number:screens.IndexOf(view)+1;
        }

        /// <summary>生成 view 的本地化名称。compact 为真时省略分辨率，不暴露设备接口。</summary>
        string DisplayName(BarSession view,bool compact=false)
        {
            var target=view.target;
            string title=(target.Primary?"★ ":"")+Locale.Text(target.Mirrored?"DisplayMirror":"DisplayName")+" "+DisplayNumber(view);
            return compact?title:title+"   ·   "+target.Width+" × "+target.Height+
                (target.Refresh>0?"   ·   "+target.Refresh+" Hz":"");
        }

        /// <summary>按 Windows 实际位置重画 canvas。compact 生成常驻缩略图，展开时生成可点击、有焦点的屏幕按钮。</summary>
        void DrawDisplays(Canvas canvas,bool compact)
        {
            canvas.Children.Clear();
            var targets=screens.ConvertAll(view=>view.target);
            var slots=DisplayTarget.Layout(targets,compact?54:396,compact?21:120);
            if(!compact)
            {
                // 大小差距过大或显示器很多时整体放大并允许滚动，保持相邻位置与最小点击范围。
                double scale=1;
                foreach(var slot in slots){scale=Math.Max(scale,Math.Max(52/slot.Width,36/slot.Height));}
                canvas.Width=Math.Ceiling(396*scale);
                canvas.Height=Math.Ceiling(120*scale);
                if(scale>1){slots=DisplayTarget.Layout(targets,canvas.Width,canvas.Height);}
            }
            for(int i=0;i<screens.Count;i++)
            {
                var view=screens[i];
                var box=slots[i];
                bool active=Engine.Displays.Independent && view==editing;
                double inset=compact?1:3;
                FrameworkElement tile;
                if(compact)
                {
                    tile=new Border{CornerRadius=new CornerRadius(2),Background=new SolidColorBrush(active?
                        Color.FromRgb(9,114,218):Color.FromRgb(139,177,209))};
                }
                else
                {
                    var label=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
                    var number=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
                    number.Children.Add(new TextBlock{Text=(view.target.Primary?"★ ":"")+DisplayNumber(view),
                        FontWeight=FontWeights.SemiBold,FontSize=box.Height>=60?22:16});
                    if(box.Width>=106 && view.target.Refresh>0)
                    {
                        number.Children.Add(new TextBlock{Text=view.target.Refresh+" Hz",VerticalAlignment=VerticalAlignment.Center,
                            Opacity=.9,FontSize=12,Margin=new Thickness(7,2,0,0)});
                    }
                    label.Children.Add(number);
                    if(box.Height>=86 && box.Width>=96)
                    {
                        label.Children.Add(new TextBlock{Text=view.target.Width+" × "+view.target.Height,
                            FontSize=13,HorizontalAlignment=HorizontalAlignment.Center});
                    }
                    if(box.Height>=52 && box.Width>=72)
                    {
                        label.Children.Add(new TextBlock{Text=view.target.Mirrored?Locale.Text("DisplayMirror"):Locale.Text(Engine.Modes[view.profile.Normal]),
                            MaxWidth=box.Width-14,TextTrimming=TextTrimming.CharacterEllipsis,FontSize=13,HorizontalAlignment=HorizontalAlignment.Center});
                    }
                    var button=new Button{Content=label,Padding=new Thickness(0),IsEnabled=CanEdit(view),
                        Foreground=active?Brushes.White:new SolidColorBrush(Color.FromRgb(27,68,107)),
                        Background=active?new LinearGradientBrush(Color.FromRgb(25,143,227),Color.FromRgb(5,87,193),65):
                            new LinearGradientBrush(Color.FromRgb(214,235,253),Color.FromRgb(176,207,238),65)};
                    System.Windows.Automation.AutomationProperties.SetName(button,DisplayName(view));
                    HelpTips.Show(button,CanEdit(view)?DisplayName(view)+"\n"+Locale.Text("DisplayMap"):Locale.Text("DisplayUnknown"));
                    button.Click+=delegate{Try(delegate{SelectDisplay(view);});};
                    tile=button;
                }
                tile.Width=Math.Max(1,box.Width-2*inset);
                tile.Height=Math.Max(1,box.Height-2*inset);
                Canvas.SetLeft(tile,box.X+inset);
                Canvas.SetTop(tile,box.Y+inset);
                canvas.Children.Add(tile);
            }
        }

        /// <summary>按 open 展开或关闭选屏图。占用原预览位置，不改变窗口大小、媒体或任务栏。</summary>
        void ShowDisplayPlan(bool open)
        {
            if(displayPlan==null || open==(displayPlan.Visibility==Visibility.Visible)){return;}
            var panel=(Grid)Content;
            var board=(Canvas)panel.FindName("DisplayBoard");
            if(open){DrawDisplays(board,false);}
            displayPlan.Visibility=open?Visibility.Visible:Visibility.Collapsed;
            ((FrameworkElement)panel.FindName("PreviewFrame")).Visibility=open?Visibility.Hidden:Visibility.Visible;
            ((FrameworkElement)panel.FindName("DisplayArrow")).RenderTransform=new ScaleTransform(1,open?-1:1,6,5);
            if(open)
            {
                sequence.Reset();
                EnterPage(displayPlan,0,-9);
                var current=(Button)board.Children[screens.IndexOf(editing)];
                current.Focus();
                current.BringIntoView();
            }
            else{board.Children.Clear();}
        }

        /// <summary>切到 view 的偏好，沿两个屏幕中心连线的主方向滑入。只保存目标，不向任务栏发令。</summary>
        void SelectDisplay(BarSession view)
        {
            ShowDisplayPlan(false);
            displayChoice.Focus();
            if(view==editing || !Engine.Displays.Independent || !screens.Contains(view) || !CanEdit(view)){return;}
            var from=editing.target;
            var to=view.target;
            double x=to.Left-from.Left+(to.Width-from.Width)*.5;
            double y=to.Top-from.Top+(to.Height-from.Height)*.5;
            EditScreen(view);
            Engine.Displays.Selected=to.Key;
            DisplayChoices();
            var settings=(FrameworkElement)((Grid)Content).FindName("ScreenSettings");
            if(Math.Abs(x)>=Math.Abs(y)){EnterPage(settings,Math.Sign(x)*32,0);}
            else{EnterPage(settings,0,Math.Sign(y)*24);}
            saveTimer.Stop();
            saveTimer.Start();
        }

        /// <summary>按语言和当前拓扑刷新屏幕位置，只剩一个桌面源时恢复单屏首页。</summary>
        void DisplayChoices()
        {
            if(displayChoice==null){return;}
            ShowDisplayPlan(false);
            bool split=Engine.Displays.Independent;
            var panel=(Grid)Content;
            WindowSettings.ShowDisplaySelector(panel,screens.Count,split);
            independent.IsChecked=split;
            independent.IsEnabled=split || screens.Exists(view=>DisplayMap.ValidKey(view.target.Key));
            HelpTips.Set(independent,independent.IsEnabled?"DisplayHint":"DisplayUnknown");
            if(screens.Count<2){return;}
            string title=split?DisplayName(editing,true):Locale.Text("AllDisplays");
            ((TextBlock)panel.FindName("DisplayTitle")).Text=title;
            System.Windows.Automation.AutomationProperties.SetName(displayChoice,title);
            HelpTips.Set(displayChoice,split?"DisplayMap":"DisplayHint");
            DrawDisplays((Canvas)panel.FindName("DisplayMini"),true);
        }

        /// <summary>绑定 panel 的分屏开关和列表，只有主动切换策略时才重建会话。</summary>
        void BindDisplays(Grid panel)
        {
            displayChoice=(Button)panel.FindName("DisplayChoice");
            displayPlan=(Border)panel.FindName("DisplayPlan");
            independent=(CheckBox)panel.FindName("Independent");
            DisplayChoices();
            independent.Click+=delegate
            {
                Try(delegate
                {
                    bool split=independent.IsChecked==true;
                    if(split==Engine.Displays.Independent){return;}
                    Engine.Displays.Independent=split;
                    if(ReadDisplays(desktop.Read()))
                    {
                        DelaySave();
                        RefreshDisplays(false);
                        if(displayChoice.IsEnabled){ShowDisplayPlan(true);}
                    }
                });
            };
            displayChoice.Click+=delegate{ShowDisplayPlan(displayPlan.Visibility!=Visibility.Visible);};
            PreviewMouseDown+=delegate
            {
                if(!displayPlan.IsMouseOver && !displayChoice.IsMouseOver){ShowDisplayPlan(false);}
            };
            PreviewKeyDown+=delegate(object sender,KeyEventArgs e)
            {
                if(displayPlan.Visibility==Visibility.Visible && e.Key==Key.Escape)
                {
                    ShowDisplayPlan(false);
                    displayChoice.Focus();
                    e.Handled=true;
                }
            };
            displayPlan.LostKeyboardFocus+=delegate
            {
                if(!displayPlan.IsKeyboardFocusWithin && !displayChoice.IsKeyboardFocusWithin){ShowDisplayPlan(false);}
            };
            IsVisibleChanged+=delegate{if(!IsVisible){ShowDisplayPlan(false);}};
            EditScreen(editing);
        }

        /// <summary>只把 view 的外观读回面板。取消旧的选图和取色请求，不渲染、不修改模式或窗口规则。</summary>
        void EditScreen(BarSession view)
        {
            if(startEditor!=null){startEditor.Close();}
            if(mediaChooser!=null){mediaChooser.Close();}
            if(swatch!=null){swatch.Close();}
            if(palette!=null && palette.Visibility==Visibility.Visible){OpenPalette(false);}
            var panel=(Grid)Content;
            syncDisplay=syncMedia=true;
            try
            {
                editing=view;
                Engine.Editing=view.profile;
                Engine.PictureSelected=normalStyle==Engine.Picture;
                ((FrameworkElement)panel.FindName("ModeCard")).IsEnabled=CanEdit(view);
                ((FrameworkElement)panel.FindName("StyleCard")).IsEnabled=CanEdit(view);
                ((FrameworkElement)panel.FindName("StartSettings")).IsEnabled=CanEdit(view);
                RefreshFlyoutSettings();
                ((Slider)panel.FindName("PositionSlider")).Value=Engine.CurrentPosition;
                ((Slider)panel.FindName("SizeSlider")).Value=Engine.CurrentScale;
                ((Slider)panel.FindName("BarSlider")).Value=Engine.BarTransparency;
                ((ComboBox)panel.FindName("SplitBase")).SelectedIndex=Engine.Editing.SplitIndex;
                ((ComboBox)panel.FindName("Letters")).SelectedIndex=Engine.LetterMode;
                ((ComboBox)panel.FindName("SystemIcons")).SelectedIndex=Engine.IconMode;
                ((ComboBox)panel.FindName("InputIndicator")).SelectedIndex=Engine.Editing.InputMode;
                ((ComboBox)panel.FindName("TrayArrow")).SelectedIndex=Engine.Editing.ArrowMode;
                ((CheckBox)panel.FindName("Untinted")).IsChecked=Engine.AutoAcrylic;
                windowSettings.SelectMode(normalStyle);
                Highlight();
                RefreshRuleHint();
                UpdateAnimation();
                RenderStatus();
            }
            finally{syncDisplay=syncMedia=false;}
        }

        /// <summary>打开托盘 menu 时固定入口所在屏幕，移动到菜单项时不再重新取坐标。</summary>
        void TargetTray(Forms.ContextMenuStrip menu)
        {
            string name=Forms.Screen.FromPoint(Forms.Control.MousePosition).DeviceName;
            trayTarget=Engine.Displays.Independent?screens.Find(view=>view.target.Name==name && CanEdit(view)):editing;
            for(int i=0;i<=Engine.Modes.Length;i++)
            {
                var item=(Forms.ToolStripMenuItem)menu.Items[i+2];
                item.Enabled=trayTarget!=null;
                item.Checked=trayTarget!=null && trayTarget.profile.Normal==i;
            }
        }

        /// <summary>仅修改托盘入口屏幕，mode 为负表示重试。面板仍编辑用户选择的屏幕。</summary>
        void TrayMode(int mode)
        {
            if(trayTarget==null || !screens.Contains(trayTarget) || topologyDirty){return;}
            if(trayTarget==editing)
            {
                if(mode<0){Reapply(null,EventArgs.Empty);}else{Choose(mode);}
                return;
            }
            Diagnostics.Mark(mode<0?DesktopEvent.Reapply:DesktopEvent.ModeChange);
            if(mode>=0)
            {
                trayTarget.profile.Normal=mode;
                saveTimer.Stop();
                saveTimer.Start();
                ReadWindows();
            }
            trayTarget.Invalidate(mode<0);
            ApplyDisplays();
        }

        /// <summary>汇总每屏实际渲染路径与结果，部分失败保留提示。内容未变时不重建工具提示。</summary>
        void RenderStatus()
        {
            if(quitting || displayChoice==null){return;}
            ShowAppliedStart();
            if(normalStyle==Engine.Split || Engine.Optical(normalStyle))
            {
                var panel=(Grid)Content;
                bool split=normalStyle==Engine.Split;
                ShowUntintedPreview(panel,split && Engine.AutoAcrylic && Engine.Editing.SplitMaterial==1);
                GlassPreview.Show(panel,Engine.Material(normalStyle),split);
            }
            int count=0;
            foreach(var view in screens){if(view.ok){count++;}}
            bool complete=count==screens.Count;
            string title=editing.title==""?Locale.Text("Loading"):editing.title;
            string details=editing.detail;
            if(screens.Count>1)
            {
                if(count!=0 && !complete){title=Locale.Text("Partial");}
                var problem=screens.Find(view=>!view.ok);
                details=count+" / "+screens.Count+"   ·   "+(problem==null?editing.renderer:
                    problem==editing?editing.detail:DisplayName(problem)+" · "+problem.title);
            }
            if(!CanEdit(editing)){details=Locale.Text("DisplayUnknown");complete=false;}
            renderer.Text=editing.renderer;
            var fallback=screens.Find(view=>view.route==Diagnostics.GaussianFallback);
            if(complete && fallback!=null)
            {
                details=(screens.Count==1?"":DisplayName(fallback)+" · ")+Locale.Text("GlassFallback");
                if(screens.Count>1)title=Locale.Text("Partial");
            }
            else if(complete && screens.Exists(view=>view.Fallback))
            {
                details=Locale.Text("NativeFallback");
            }
            // 2026/12/29 10:03:07  Xy9peng  多屏的材质已就绪时，也要显示开始按钮有哪项保持了系统设置。
            var warning=editing.AppearanceWarning!=""?editing:screens.Find(view=>view.AppearanceWarning!="");
            if(complete && warning!=null)
            {
                details=(screens.Count>1?DisplayName(warning)+" · ":"")+warning.AppearanceWarning;
                title=Locale.Text("Partial");
            }
            Set(title,details,complete);
            if(screens.Count>1)
            {
                var rows=new List<string>();
                foreach(var view in screens)
                {
                    rows.Add(DisplayName(view)+"\n"+view.title+" · "+view.renderer+
                        (view.ok && !view.Fallback && view.AppearanceWarning==""?"":" · "+view.detail));
                }
                string text=string.Join("\n",rows);
                HelpTips.Show(detail,text);
                HelpTips.Show(badge,text);
            }
        }

        /// <summary>只标记当前设置关联的屏幕。全局规则触发的其他变化由 ReadWindows 单独标记。</summary>
        void InvalidateEditing()
        {
            foreach(var view in screens)
            {
                if(view.profile==Engine.Editing){view.Invalidate(false);}
            }
        }

        /// <summary>立即提交编辑目标及已标记的规则变化，保持非面板操作的响应时机。</summary>
        void Check()
        {
            InvalidateEditing();
            ApplyDisplays();
        }

        /// <summary>按 retry 判定是否重试所有连接。仅全局偏好或重新连接时执行。</summary>
        void RefreshDisplays(bool retry)
        {
            ReadWindows();
            foreach(var view in screens){view.Invalidate(retry);}
            ApplyDisplays();
        }

        /// <summary>处理登录等待与保护记录。仅提交待更新会话，不在健康屏重复打开媒体。</summary>
        void ApplyDisplays()
        {
            if(quitting || topologyDirty){return;}
            if(waitingForDesktop)
            {
                if(desktop.WaitForDesktop(launch.ElapsedMilliseconds,NativeTransport.Included && Engine.NativePreferred))
                {
                    desktopWait.Start();
                    return;
                }
                desktopWait.Stop();
                waitingForDesktop=false;
                TaskbarGuard.Log("login probe elapsedMs="+launch.ElapsedMilliseconds);
            }
            if(!regionsReady)
            {
                int failed;
                segments.Update(null,out failed);
                if(failed!=0){Set(Locale.Text("Retry"),Locale.Text("Restore"),false);return;}
                regionsReady=true;
            }
            foreach(var view in screens)
            {
                if(view.Dirty){view.Try(view.Check);}
            }
            pointerTimer.IsEnabled=segments.Applied.Count>0 && guard.Alive;
            UpdateFlyouts();
        }

        // 2026/12/29 10:46:34  Xy9peng  复用临时启动计时器，正常屏幕不跟着重新提交材质。
        /// <summary>只重试等待原生端点、折射首帧或登录桌面的屏幕。</summary>
        void RetryPending()
        {
            foreach(var view in screens){if(view.Pending || view.gaps.Pending){view.Dirty=true;}}
            ApplyDisplays();
        }

        /// <summary>由原有秒钟检查窗口和绑定。窗口句柄变化、恢复或热插拔才重新枚举设备身份。</summary>
        void TickDisplays()
        {
            if(--untilCheck<=0 || topologyDirty)
            {
                untilCheck=1;
                var bars=desktop.Read();
                int bound=0;
                foreach(var view in screens){if(view.target.Bar!=IntPtr.Zero){bound++;}}
                if(topologyDirty || bars.Count!=bound ||
                    screens.Exists(view=>view.target.Bar!=IntPtr.Zero && (!bars.Contains(view.target.Bar) ||
                    DisplayTarget.MonitorFromWindow(view.target.Bar,0)!=view.target.Monitor)))
                {
                    if(!ReadDisplays(bars)){return;}
                }
            }
            ReadWindows();
            foreach(var view in screens)
            {
                if(--view.untilCheck<=0 && !view.Pending){view.Dirty=true;}
            }
            ApplyDisplays();
        }

        /// <summary>按屏解除外观后再检查共享记录，返回是否所有窗口均已恢复。</summary>
        bool ReleaseDisplays()
        {
            bool restored=ReleaseFlyouts();
            foreach(var view in screens){restored&=view.Release();}
            int failed;
            segments.Update(null,out failed);
            return guard.Stop() && restored && failed==0;
        }
    }
}
