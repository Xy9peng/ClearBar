using System;
using System.Windows;
using System.Windows.Controls;

namespace ClearBar
{
    // 下拉框只决定正在编辑哪条规则。窗口事件只更新任务栏，不改用户选择。
    internal sealed class StateSettings
    {
        static readonly string[] sceneKeys={"OnDesktop","WithWindow","Maximized","StartOpen","SearchOpen","TaskView"};
        readonly CheckBox enabled;
        readonly ComboBox selector;
        readonly TextBlock global;
        readonly RadioButton[] modes=new RadioButton[Engine.Modes.Length];
        readonly RadioButton inherit;
        readonly Action<bool> changed;
        bool syncing;
        internal int DesktopStyle {get;private set;}
        internal Scene Editing {get{return Engine.Rules.Enabled && selector.SelectedIndex>=0?(Scene)selector.SelectedIndex:Scene.Desktop;}}
        internal int EditStyle {get{return ModeFor(Editing);}}

        internal StateSettings(Grid panel,int desktop,Action<bool> onChange)
        {
            changed=onChange;
            DesktopStyle=desktop;
            enabled=(CheckBox)panel.FindName("EnableStates");
            selector=(ComboBox)panel.FindName("EditScene");
            global=(TextBlock)panel.FindName("GlobalStyle");
            inherit=(RadioButton)panel.FindName("InheritStyle");
            foreach(string key in sceneKeys)
            {
                var item=new ComboBoxItem();
                item.SetResourceReference(ContentControl.ContentProperty,"CB"+key);
                selector.Items.Add(item);
            }
            selector.SelectedIndex=0;
            selector.SelectionChanged+=delegate
            {
                if(syncing || selector.SelectedIndex<0) return;
                Refresh();
                changed(false);
            };
            enabled.Click+=delegate
            {
                Engine.Rules.Enabled=enabled.IsChecked==true;
                Refresh();
                changed(true);
            };
            for(int i=0;i<modes.Length;i++)
            {
                int index=i;
                modes[i]=(RadioButton)panel.FindName("Style"+i);
                modes[i].Checked+=delegate{if(!syncing) SetRule(Editing,index);};
            }
            inherit.Checked+=delegate{if(!syncing && Editing!=Scene.Desktop) SetRule(Editing,-1);};
            Refresh();
        }

        internal void SelectInitial(Scene scene)
        {
            if(Engine.Rules.Enabled) selector.SelectedIndex=(int)scene;
        }

        internal int ModeFor(Scene scene)
        {
            return scene==Scene.Desktop?DesktopStyle:Engine.Rules.Overrides[(int)scene-1];
        }

        internal void SetRule(Scene scene,int mode)
        {
            if(!Engine.Rules.Enabled) scene=Scene.Desktop;
            if(mode< (scene==Scene.Desktop?0:-1) || mode>=Engine.Modes.Length) return;
            if(scene==Scene.Desktop) DesktopStyle=mode;
            else Engine.Rules.Overrides[(int)scene-1]=mode;
            Refresh();
            changed(true);
        }

        void Refresh()
        {
            syncing=true;
            try
            {
                enabled.IsChecked=Engine.Rules.Enabled;
                selector.Visibility=Engine.Rules.Enabled?Visibility.Visible:Visibility.Collapsed;
                global.Visibility=Engine.Rules.Enabled?Visibility.Collapsed:Visibility.Visible;
                inherit.Visibility=Editing==Scene.Desktop?Visibility.Collapsed:Visibility.Visible;
                int selected=EditStyle;
                inherit.IsChecked=selected==-1;
                for(int i=0;i<modes.Length;i++) modes[i].IsChecked=i==selected;
                for(int i=0;i<sceneKeys.Length;i++)
                {
                    int mode=ModeFor((Scene)i);
                    ((ComboBoxItem)selector.Items[i]).SetResourceReference(FrameworkElement.TagProperty,
                        mode<0?"CBInherit":"CB"+Engine.Modes[mode]);
                }
            }
            finally {syncing=false;}
        }
    }
}
