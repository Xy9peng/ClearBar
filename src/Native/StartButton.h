// 2026/12/29 18:16:08  Xy9peng  纯应用行共用位移，让新按钮在系统排版的第一帧就紧邻已有应用。
// 2026/12/29 18:01:42  Xy9peng  按钮增减只在一轮排版中替换位移，保留当前图标与命中校验。
// 2026/12/29 17:36:42  Xy9peng  按横栏或侧栏的长轴布局，以系统排版事件检测按钮增减，撤销时解除订阅。
// 2026/12/29 16:51:42  Xy9peng  心跳一并核对先前隐藏的槽位，复用任务按钮后重新计算居中位置。
// 2026/12/29 16:42:31  Xy9peng  同量反向调整原生按钮两侧边距，让显示、布局与输入使用同一坐标。
// 2026/12/29 16:36:45  Xy9peng  优先检查搜索逻辑内容，覆盖混合缩放下的遮挡和回收项。
// 2026/12/29 16:13:26  Xy9peng  识别搜索扩展，区分布局拒绝原因，按物理像素居中并保留原生点击保护。
// 2026/12/29 10:10:43  Xy9peng  按任务栏根窗口的实际中线定位，排除回收项与固定托盘，对新增图像独立核验。
// 2026/12/28 19:30:00  Xy9peng  只对唯一可验证的开始按钮及其原生行布局应用可撤销的实验样式。
#pragma once
#include "Brushes.h"
#include <winrt/Windows.UI.Xaml.Automation.h>
#include <winrt/Windows.UI.Xaml.Automation.Peers.h>
#include <winrt/Windows.UI.Xaml.Media.Imaging.h>
#include <winrt/Windows.Storage.Streams.h>
#include <algorithm>
#include <cmath>
#include <cstring>
#include <string_view>

namespace clearbar {
// 固定长度的预乘 BGRA。宿主不解析路径、图像文件或来自外部的 XAML。
struct StartPacket {
    static constexpr ULONG_PTR tag = 0x43425331;
    static constexpr int size = 48;
    unsigned command, flags;
    unsigned char pixels[size * size * 4];
    bool valid() const {
        if (flags == 1) return true;
        if (flags != 2 && flags != 3) return false;
        int visible = 0;
        for (int i = 0; i < sizeof pixels; i += 4) {
            auto a = pixels[i+3];
            if (pixels[i] > a || pixels[i+1] > a || pixels[i+2] > a) return false;
            if (a >= 64) ++visible;
        }
        return visible >= 32;
    }
};

class StartButton {
    using Element = xaml::FrameworkElement;
    using Tree = media::VisualTreeHelper;
    using Rect = winrt::Windows::Foundation::Rect;
    using Panel = xaml::Controls::Panel;
    using Image = xaml::Controls::Image;
    struct Part {
        Element node;
        Rect original;
        double shift{};
    };
    Element frame{nullptr}, button{nullptr}, icon{nullptr};
    Panel parent{nullptr};
    Image image{nullptr};
    anim::Storyboard group{nullptr};
    std::vector<Part> parts;
    StartPacket active{};
    Element::LayoutUpdated_revoker observer;
    bool vertical{};
    double rowShift{};
    int budget{};
    bool ambiguous{};
    // 回执只包含阶段、成功标志和搜索容器类型，不包含窗口、标题、路径或屏幕坐标。
    enum class Check : unsigned
    {
        Ok, Locate, Original, Row, Frame, Child, Input, Bounds, Transform, Alignment,
        Space, Spacing, Occupied, Applying, Position, Hit, Obstacle,
        Extension, SystemItem, Decoration, Widget, Search, OtherControl,
        Unmoved, StartPosition, Size, StartHit, LeadingHit
    };
    Check check{Check::Ok};
    bool extendedSearch{};

    static bool isStart(Element const& e) {
        auto type = winrt::get_class_name(e);
#if defined(CLEARBAR_TEST) || defined(CLEARBAR_FIXTURE)
        if (e.Name() == L"FixtureStart") return xaml::Automation::AutomationProperties::GetAutomationId(e)==L"StartButton";
#endif
        if (type != L"Taskbar.ExperienceToggleButton" || e.Name() != L"LaunchListButton") return false;
        auto id = xaml::Automation::AutomationProperties::GetAutomationId(e);
        if (id.empty()) {
            if (auto peer = xaml::Automation::Peers::FrameworkElementAutomationPeer::CreatePeerForElement(e))
                id = peer.GetAutomationId();
        }
        return id == L"StartButton";
    }
    /// @brief 只认系统搜索控件的类型或对应的辅助功能标识，不读取搜索内容。
    /// @param e 搜索控件候选项
    /// @return 表示此元素能否随应用整体移动，不写入属性
    static bool isSearch(Element const& e)
    {
        if (!e || e.Visibility() != xaml::Visibility::Visible) { return false; }
        auto type = winrt::get_class_name(e);
#if defined(CLEARBAR_TEST) || defined(CLEARBAR_FIXTURE)
        if (e.Name() == L"FixtureSearch") { return true; }
#endif
        if (type == L"SearchUx.SearchUI.SearchButtonControl" || type == L"SearchUx.SearchUI.SearchBoxButton" ||
            type == L"ComposerTaskbarUX.SystemComposerEntryButton" || type == L"Taskbar.SearchBoxButton")
        {
            return true;
        }
        // 只有系统声明的按钮才允许通过语义匹配，普通容器和第三方内容不能冒充搜索框。
        if (!std::wstring_view(type).starts_with(L"Taskbar.") && !std::wstring_view(type).starts_with(L"SearchUx."))
        {
            return false;
        }
        auto peer = xaml::Automation::Peers::FrameworkElementAutomationPeer::CreatePeerForElement(e);
        return peer && peer.GetClassName() == L"ToggleButton" && peer.GetAutomationId() == L"SearchButton";
    }

    /// @brief 先检查系统扩展的逻辑内容，兼容带附加装饰层的搜索模板。视觉树只接受单一路径。
    /// @param e 与开始按钮同级的行元素
    /// @return 明确为任务按钮或搜索框时返回真，不改变布局
    static bool isApp(Element const& e)
    {
        auto type = winrt::get_class_name(e);
        bool extension = type == L"Taskbar.TaskbarExtensionElement";
#if defined(CLEARBAR_TEST) || defined(CLEARBAR_FIXTURE)
        if (e.Name() == L"FixtureApp") { return true; }
        extension = extension || e.Name() == L"FixtureExtension";
#endif
        if (!extension)
        {
            if (type == L"Taskbar.TaskListButton" || type == L"Taskbar.ExperienceToggleButton" ||
                type == L"Taskbar.TaskListButtonContainer" || isSearch(e)) { return true; }
            if (!std::wstring_view(type).starts_with(L"Taskbar.")) { return false; }
            auto peer = xaml::Automation::Peers::FrameworkElementAutomationPeer::CreatePeerForElement(e);
            return peer && peer.GetClassName() == L"Taskbar.TaskListButtonAutomationPeer";
        }
        if (auto slot = e.try_as<xaml::Controls::ContentControl>())
        {
            // 托盘也可能共用同一种外壳。已有内容时只按内容本身判断，不穿过任意子树猜测。
            if (auto content = slot.Content()) { return isSearch(content.try_as<Element>()); }
        }
        auto current = e;
        for (int i = 0; i < 4 && Tree::GetChildrenCount(current) == 1; ++i)
        {
            auto child = Tree::GetChild(current, 0).try_as<Element>();
            if (!child || child.Visibility() != xaml::Visibility::Visible) { return false; }
            if (isSearch(child)) { return true; }
            if (!child.try_as<xaml::Controls::ContentPresenter>() &&
                !child.try_as<xaml::Controls::Grid>() && !child.try_as<xaml::Controls::Border>()) { return false; }
            current = child;
        }
        return false;
    }
    void find(xaml::DependencyObject const& node, Element scope, bool inside, int depth) {
        if (--budget < 0 || depth > 48 || ambiguous) { ambiguous = true; return; }
        if (auto e = node.try_as<Element>()) {
            if (e.Visibility() != xaml::Visibility::Visible) return;
            auto name = e.Name();
            if (name == L"TaskbarFrame" || winrt::get_class_name(e) == L"Taskbar.TaskbarFrame") scope = e;
            if (scope && isStart(e)) {
                if (button) { ambiguous = true; return; }
                button = e;
                frame = scope;
                inside = true;
            }
            if (inside && (name == L"Icon" || name == L"StartIcon")) {
                if (icon) { ambiguous = true; return; }
                icon = e;
            }
        }
        int n = Tree::GetChildrenCount(node);
        for (int i = 0; i < n && !ambiguous; ++i) find(Tree::GetChild(node, i), scope, inside, depth+1);
    }
    // 布局内部统一使用「沿任务栏、跨任务栏」的坐标，仅在读取和写回 XAML 时换轴。
    double length() const { return vertical ? frame.ActualHeight() : frame.ActualWidth(); }
    double thickness() const { return vertical ? frame.ActualWidth() : frame.ActualHeight(); }
    Rect bounds(Element const& e) const {
        auto r=e.TransformToVisual(frame).TransformBounds({0,0,static_cast<float>(e.ActualWidth()),static_cast<float>(e.ActualHeight())});
        return vertical ? Rect{r.Y,r.X,r.Height,r.Width} : r;
    }
    /// @brief 以系统任务栏根窗口的中线为准，扣除任务栏框架自身的横向偏移。部分系统把托盘留在框架之外。
    /// @param
    /// @return 当前框架坐标中的中心点，没有可用根窗口时返回负值
    double center() const
    {
        auto root=frame.XamlRoot();
        if (!root)
        {
            return -1;
        }
        auto origin=frame.TransformToVisual(nullptr).TransformPoint({0,0});
        return vertical ? root.Size().Height*.5-origin.Y : root.Size().Width*.5-origin.X;
    }

    // 只处理原本左对齐或居中的连续原生行。按实际宽度计算分组中心，保留不等宽标签。
    bool plan(std::vector<Part> const& previous,bool share,double& offset) {
        check=Check::Row;
        extendedSearch=false;
        auto row = Tree::GetParent(button);
        if (!row) return false;
        auto name = winrt::get_class_name(row);
#if defined(CLEARBAR_TEST) || defined(CLEARBAR_FIXTURE)
        if (!row.try_as<xaml::Controls::Canvas>())
#endif
        if (name != L"Taskbar.TaskbarFrameRepeater" && name != L"Microsoft.UI.Xaml.Controls.ItemsRepeater") return false;
        check=Check::Frame;
        double width = length(), height = thickness();
        if (width < 8*height || height < 28 || height > 120 || frame.FlowDirection() != xaml::FlowDirection::LeftToRight)
            return false;
        frameCenter=center();
        if (!std::isfinite(frameCenter) || frameCenter<height || frameCenter>width-height) return false;
        double limit=width;
        auto container=row.try_as<Element>();
        auto panel=row.try_as<Panel>();
        share=share && container && !container.Clip() && (!panel || !panel.Background());
        int n = Tree::GetChildrenCount(row);
        if (n < 2 || n > 128) return false;
        for (int i=0; i<n; ++i) {
            auto e = Tree::GetChild(row,i).try_as<Element>();
            if (!e || e.Visibility() != xaml::Visibility::Visible || e.ActualWidth() <= 0 || e.ActualHeight() <= 0)
            {
                // 已确认的回收槽可继承行位移。未知占位、托盘和屏外项沿用独立边距，避免越界。
                if (share && (!e || !isApp(e))) { share=false; }
                continue;
            }
            check=Check::Bounds;
            auto r = bounds(e);
            // 新排版仍带着上轮的等量反向边距。按元素身份还原位置，不能按可能已重排的序号扣减。
            auto old=std::find_if(previous.begin(),previous.end(),[&](Part const& p){return p.node==e;});
            r.X-=static_cast<float>(old!=previous.end()?old->shift:rowShift);
            if (!std::isfinite(r.X) || !std::isfinite(r.Y) || !std::isfinite(r.Width) || !std::isfinite(r.Height)) { return false; }
            // 回收项可以沿任一轴离开任务栏。只检查真正处在当前行中的内容。
            if (e!=button && (r.X+r.Width<=0 || r.X>=width || r.Y+r.Height<=0 || r.Y>=height)) { share=false; continue; }
            check=Check::Child;
            if (e!=button && !isApp(e))
            {
                // 固定的右侧扩展只占用空间。其余未知控件均不挪动，回执区分模板类别以便诊断。
                auto type=winrt::get_class_name(e);
                if (type!=L"Taskbar.TaskbarExtensionElement" || r.X<=frameCenter || r.X+r.Width<width-2*height)
                {
                    if (type==L"Taskbar.TaskbarExtensionElement") { check=Check::Extension; }
                    else if (type==L"Taskbar.AugmentedEntryPointButton") { check=Check::Widget; }
                    else if (std::wstring_view(type).starts_with(L"Taskbar.")) { check=Check::SystemItem; }
                    else if (std::wstring_view(type).starts_with(L"SearchUx.")) { check=Check::Search; }
                    else if (e.try_as<xaml::Controls::Control>()) { check=Check::OtherControl; }
                    else { check=Check::Decoration; }
                    return false;
                }
                share=false;
                limit=(std::min)(limit,static_cast<double>(r.X));
                continue;
            }
            if (e!=button && winrt::get_class_name(e)==L"Taskbar.TaskbarExtensionElement") { extendedSearch=true; }
            check=Check::Input;
            if (!e.IsHitTestVisible() || e.Opacity() < .9) { return false; }
            check=Check::Bounds;
            if (r.Width < 16 || r.Height < height*.5 || r.Height > height+2 || r.X < -1 || r.X+r.Width > width+1) { return false; }
            check=Check::Transform;
            if (auto t = e.RenderTransform()) {
                // 容许系统布局的浮点舍入，不接管缩放、旋转或未结束的位移。
                auto m=t.TransformPoint({0,0}), u=t.TransformPoint({1,0}), v=t.TransformPoint({0,1});
                if (std::abs(m.X)>.01 || std::abs(m.Y)>.01 || std::abs(u.X-1)>.01 ||
                    std::abs(u.Y)>.01 || std::abs(v.X)>.01 || std::abs(v.Y-1)>.01) { return false; }
            }
            parts.push_back({e,r});
        }
        check=Check::Alignment;
        if (parts.size()<2) return false;
        std::sort(parts.begin(),parts.end(),[](auto const& a,auto const& b){return a.original.X < b.original.X;});
        auto start=parts.front().original, first=parts[1].original, last=parts.back().original;
        bool alreadyLeft=start.X<=12;
        if (parts.front().node != button || start.Width > 2*height ||
            (!alreadyLeft && (start.X < 2*height || std::abs(start.X + last.X + last.Width - 2*frameCenter) > 12))) return false;
        check=Check::Space;
        auto scale=frame.XamlRoot().RasterizationScale();
        if (!std::isfinite(scale) || scale<=0) { return false; }
        offset=std::round((frameCenter-(first.X+last.X+last.Width)/2)*scale)/scale;
        if ((!alreadyLeft && (offset>=0 || -offset>height)) || first.X+offset < start.Width+height ||
            last.X+last.Width+offset > (std::min)(width-2*height,limit)) return false;
        check=Check::Spacing;
        double end = start.X;
        for (auto& p : parts) {
            if (p.original.X < end-1 || p.original.X-end > height*.5) return false;
            p.shift = p.node == button ? (alreadyLeft ? 0 : 4-start.X) : offset;
            end=p.original.X+p.original.Width;
        }
        // 只有系统沿前端排列的纯按钮行才共享位移。原本居中的行沿用系统自身的组动画。
        if (!share || !alreadyLeft) { offset=0; }
        return true;
    }
    // 命中测试只查询现有视觉树。用户点击、右键与键盘操作均由原系统按钮处理。
    bool hit(double x,double y,Element const& expected) const {
        if (vertical) { std::swap(x,y); }
        auto point = winrt::Windows::Foundation::Point{static_cast<float>(x),static_cast<float>(y)};
        auto list=Tree::FindElementsInHostCoordinates(frame.TransformToVisual(nullptr).TransformPoint(point),frame);
        for (auto const& e : list) {
            bool control=false;
            for (auto p=e.try_as<xaml::DependencyObject>(); p && p!=frame; p=Tree::GetParent(p)) {
                if (expected && p==expected) return true;
                // 更新前沿占位时忽略本次已经移动的开始按钮，仍须检查它后面的其他控件。
                if (!expected && p==button && (active.flags&1)) { control=false; break; }
                if (p==button || p.try_as<xaml::Controls::Control>()) control=true;
            }
            if (control) return false;
        }
        return !expected;
    }
    /// @brief 检查回收池中是否有新按钮入行，或右侧固定托盘侵入应用区域。只读取当前任务栏的一行。
    /// @param row 开始按钮所属的原生按钮行
    /// @return 所有可见的可移动项均已参加当前布局时为真，不改变显示或输入
    bool membersUnchanged(xaml::DependencyObject const& row) const
    {
        // 没有额外槽位时，由后续逐项核对父级和坐标，无需扫描视觉树。
        if (rowSize==static_cast<int>(parts.size())) { return true; }
        auto const& last=parts.back();
        double end=last.original.X+last.original.Width+last.shift;
        double height=thickness();
        for (int i=0; i<rowSize; ++i)
        {
            auto e=Tree::GetChild(row,i).try_as<Element>();
            if (!e) { continue; }
            // 比较同一任务栏中的元素身份，已核验的按钮不再读尺寸或遍历其内容。
            if (std::any_of(parts.begin(),parts.end(),[&](Part const& part)
            {
                return e==part.node;
            })) { continue; }
            if (e.Visibility()!=xaml::Visibility::Visible || e.ActualWidth()<=0 || e.ActualHeight()<=0) { continue; }
            if (rowShift!=0) { return false; }
            auto r=bounds(e);
            if (r.X+r.Width<=0 || r.X>=frameWidth || r.Y+r.Height<=0 || r.Y>=height) { continue; }
            // 未登记的可见项只有已避开的右侧托盘能保留。其余一律回到完整布局检查。
            if (r.X<end || r.X<=frameCenter || r.X+r.Width<frameWidth-2*height ||
                winrt::get_class_name(e)!=L"Taskbar.TaskbarExtensionElement" || isApp(e)) { return false; }
        }
        return true;
    }
    bool healthy(bool moved) {
        if (!button || !frame || !button.IsLoaded() || !frame.IsLoaded() || !isStart(button) || !button.IsHitTestVisible() ||
            button.Visibility()!=xaml::Visibility::Visible || button.Opacity()<.9) return false;
        auto b=bounds(button);
        if (b.Width < 16 || b.Height < 16 || b.X < 0 || b.X+b.Width>length()+1) return false;
        if (image) {
            if (!icon || Tree::GetParent(image)!=parent || Tree::GetParent(icon)!=parent || icon.Opacity()>.01) return false;
            auto r=bounds(image), s=bounds(icon);
            if (r.Width<8 || r.Height<8 || std::abs(r.X-s.X)>2 || std::abs(r.Y-s.Y)>2 ||
                std::abs(r.Width-s.Width)>2 || std::abs(r.Height-s.Height)>2) return false;
        }
        if (!moved) return hit(b.X+b.Width/2,b.Y+b.Height/2,button);
        auto row=Tree::GetParent(button);
        if (!row || Tree::GetChildrenCount(row)!=rowSize || std::abs(length()-frameWidth)>1 ||
            std::abs(center()-frameCenter)>1 || !membersUnchanged(row)) { return false; }
        for (auto const& part:parts) {
            if ((part.node!=button && (!isApp(part.node) || isStart(part.node))) ||
                Tree::GetParent(part.node)!=row || part.node.Visibility()!=xaml::Visibility::Visible) return false;
            auto r=bounds(part.node);
            // 分开报告布局未更新、尺寸变化和命中失败，任何一项不符都撤回本轮效果。
            if (std::abs(r.Width-part.original.Width)>1 || std::abs(r.Y-part.original.Y)>1 ||
                std::abs(r.Height-part.original.Height)>1)
            {
                check=Check::Size;
                return false;
            }
            if (std::abs(r.X-part.original.X-part.shift)>1)
            {
                check=part.node==button ? Check::StartPosition :
                    (std::abs(r.X-part.original.X)<=1 ? Check::Unmoved : Check::Position);
                return false;
            }
            if (!hit(r.X+r.Width/2,r.Y+r.Height/2,part.node))
            {
                check=part.node==button ? Check::StartHit : (&part==&parts[1] ? Check::LeadingHit : Check::Hit);
                return false;
            }
        }
        check=Check::StartHit;
        for (double f : {.15,.85}) if (!hit(b.X+b.Width*f,b.Y+b.Height/2,button)) return false;
        check=Check::Ok;
        return true;
    }
    int rowSize{};
    double frameWidth{},frameCenter{};
    void hold(Element const& e, wchar_t const* property,winrt::Windows::Foundation::IInspectable const& value) {
        anim::ObjectAnimationUsingKeyFrames change;
        change.EnableDependentAnimation(true);
        anim::DiscreteObjectKeyFrame key;
        key.KeyTime(anim::KeyTime{});
        key.Value(value);
        change.KeyFrames().Append(key);
        anim::Storyboard::SetTarget(change,e);
        anim::Storyboard::SetTargetProperty(change,property);
        group.Children().Append(change);
    }
    // 正反边距的和不变，不改变系统测量宽度、按钮尺寸或原始变换。
    void move(Element const& node,double distance)
    {
        if (distance==0) { return; }
        auto spacing=node.Margin();
        if (vertical) { spacing.Top+=distance; spacing.Bottom-=distance; }
        else { spacing.Left+=distance; spacing.Right-=distance; }
        hold(node,L"Margin",winrt::box_value(spacing));
    }
    bool install(StartPacket const& packet,bool share) {
        vertical=frame.ActualHeight()>frame.ActualWidth();
        bool moved = (packet.flags & 1)!=0;
        check=Check::Original;
        std::vector<Part> previous;
        double offset{};
        if (active.flags&1) { parts.swap(previous); }
        else if (!healthy(false)) { return false; }
        if (moved) {
            if (!plan(previous,share,offset)) return false;
            rowSize=Tree::GetChildrenCount(Tree::GetParent(button));
            frameWidth=length();
            auto b=parts.front().original;
            check=Check::Occupied;
            if (parts.front().shift!=0)
                for (double f : {.15,.5,.85}) if (!hit(4+b.Width*f,b.Y+b.Height/2,nullptr)) return false;
        }
        // 不在 Stop 和 Begin 之间调用 UpdateLayout，避免把系统原位排进中间帧。
        if (group) { group.Stop(); }
        group=anim::Storyboard();
        rowShift=offset;
        if (moved)
        {
            if (rowShift!=0) { move(Tree::GetParent(button).as<Element>(),rowShift); }
            for (auto const& p:parts) { move(p.node,p.shift-rowShift); }
        }
        check=Check::Applying;
        if (image) { hold(icon,L"Opacity",winrt::box_value(0.0)); }
        else if (packet.flags & 2) {
            if (!icon || icon.Opacity()<.9 || icon.ActualWidth()<8 || icon.ActualWidth()>48 ||
                icon.ActualHeight()<8 || icon.ActualHeight()>48) return false;
            auto type=winrt::get_class_name(icon);
            if (!icon.try_as<Image>() && type!=L"Microsoft.UI.Xaml.Controls.AnimatedVisualPlayer" &&
                type!=L"Windows.UI.Xaml.Controls.AnimatedVisualPlayer" && type!=L"Taskbar.AnimatedVisualPlayer") return false;
            parent=Tree::GetParent(icon).try_as<Panel>();
            if (!parent) return false;
            media::Imaging::WriteableBitmap bitmap(StartPacket::size,StartPacket::size);
            auto buffer=bitmap.PixelBuffer();
            if (buffer.Capacity()!=sizeof packet.pixels) return false;
            std::memcpy(buffer.data(),packet.pixels,sizeof packet.pixels);
            bitmap.Invalidate();
            image=Image();
            image.IsHitTestVisible(false);
            xaml::Automation::AutomationProperties::SetAccessibilityView(image,xaml::Automation::Peers::AccessibilityView::Raw);
            image.Width(icon.ActualWidth());
            image.Height(icon.ActualHeight());
            image.Margin(icon.Margin());
            image.VerticalAlignment(icon.VerticalAlignment());
            image.HorizontalAlignment(icon.HorizontalAlignment());
            xaml::Controls::Grid::SetColumn(image,xaml::Controls::Grid::GetColumn(icon));
            xaml::Controls::Grid::SetRow(image,xaml::Controls::Grid::GetRow(icon));
            xaml::Controls::Grid::SetColumnSpan(image,xaml::Controls::Grid::GetColumnSpan(icon));
            xaml::Controls::Grid::SetRowSpan(image,xaml::Controls::Grid::GetRowSpan(icon));
            image.Source(bitmap);
            hold(icon,L"Opacity",winrt::box_value(0.0));
            parent.Children().Append(image);
            parent.UpdateLayout();
            // 部分原生按钮面板只编排模板内的控件。只能安排新图像，不能移动原图标或改变点击范围。
            if (!parent.try_as<xaml::Controls::Grid>() && (image.ActualWidth()<8 || image.ActualHeight()<8))
            {
                auto slot=icon.TransformToVisual(parent).TransformBounds({0,0,static_cast<float>(icon.ActualWidth()),
                    static_cast<float>(icon.ActualHeight())});
                image.Margin(xaml::Thickness{});
                image.Measure({slot.Width,slot.Height});
                image.Arrange(slot);
            }
        }
        group.Begin();
        group.SkipToFill();
        if (moved) { frame.UpdateLayout(); }
        if (!healthy(moved)) { return false; }
        active=packet;
        check=Check::Ok;
        return true;
    }
public:
    /// @brief 报告最近一次布局核验的阶段，不触发新检查或读取界面内容。
    /// @param
    /// @return 低七位为核验阶段，最高位表示包含系统搜索扩展
    unsigned result() const noexcept
    {
        return static_cast<unsigned>(check) | (extendedSearch ? 128u : 0u);
    }

    // XAML 命中测试看不到独立子窗口。若电量条等原生窗口占据新位置，也要撤销整次布局。
    bool unobstructed(HWND bar, HWND bridge) noexcept {
        if (!(active.flags & 1)) return true;
        check=Check::Obstacle;
        try {
            RECT host{};
            if (!GetWindowRect(bridge,&host) || !frame.XamlRoot()) return false;
            auto scale=frame.XamlRoot().RasterizationScale();
            if (scale<=0) return false;
            auto origin=frame.TransformToVisual(nullptr).TransformPoint({0,0});
            int budgetLeft=128;
            for (HWND child=GetWindow(bar,GW_CHILD);child;child=GetWindow(child,GW_HWNDNEXT)) {
                if (--budgetLeft<0) return false;
                if (child==bridge || !IsWindowVisible(child)) continue;
                RECT area{};
                if (!GetWindowRect(child,&area)) return false;
                if (IsRectEmpty(&area)) continue;
                for (auto const& part:parts) {
                    if (part.shift==0) continue;
                    double along=part.original.X+part.shift, across=part.original.Y;
                    double x=host.left+(origin.X+(vertical?across:along))*scale;
                    double y=host.top+(origin.Y+(vertical?along:across))*scale;
                    if (x<area.right && x+(vertical?part.original.Height:part.original.Width)*scale>area.left &&
                        y<area.bottom && y+(vertical?part.original.Width:part.original.Height)*scale>area.top) return false;
                }
            }
            check=Check::Ok;
            return true;
        } catch (...) {return false;}
    }
    // 此事件也可能来自时钟或其他控件。普通排版只读行长和首尾位置，不命中测试、不写属性。
    bool changed() const noexcept
    {
        if (!(active.flags&1) || parts.empty()) { return false; }
        try
        {
            auto row=Tree::GetParent(button);
            if (!row || Tree::GetChildrenCount(row)!=rowSize || std::abs(length()-frameWidth)>1) { return true; }
            for (auto part : {&parts.front(),&parts.back()})
            {
                if (part->node.Visibility()!=xaml::Visibility::Visible || Tree::GetParent(part->node)!=row) { return true; }
                auto r=bounds(part->node);
                if (std::abs(r.X-part->original.X-part->shift)>1 || std::abs(r.Width-part->original.Width)>1) { return true; }
            }
            // 系统靠前排列时新增的回收项不一定会推动原来两端的按钮。
            return parts.front().shift==0 && !membersUnchanged(row);
        }
        catch (...) { return false; }
    }
    template<class Handler> void observe(Handler const& handler) noexcept
    {
        if ((active.flags&1) && !observer)
        {
            try { observer=frame.LayoutUpdated(winrt::auto_revoke,handler); }
            catch (...) { /* 不支持订阅时仍由心跳核对。 */ }
        }
    }
    // 重新安装会撤销旧的 active 状态，先快照已通过校验的请求。
    StartPacket snapshot() const noexcept { return active; }
    bool restore() noexcept {
        observer.revoke();
        try {
            if (group)
            {
                group.Stop();
                group=nullptr;
                // 解除临时边距后，下一次测量必须看到真实的原布局。
                if (frame && ((active.flags&1) || !parts.empty()) && frame.IsLoaded()) { frame.UpdateLayout(); }
            }
            if (parent && image) {
                uint32_t i{};
                if (parent.Children().IndexOf(image,i)) parent.Children().RemoveAt(i);
            }
            image=nullptr;
            frame=nullptr;
            button=nullptr;
            icon=nullptr;
            parent=nullptr;
            rowShift=0;
            parts.clear();
            active.flags=0;
            return true;
        } catch (...) {return false;}
    }
    ~StartButton(){restore();}
    bool update(Source const& island,StartPacket const& packet) noexcept {
        try {
            auto root=island.Content();
            if (root && packet.valid()) {
                if (active.flags==packet.flags && (!(packet.flags & 2) ||
                    std::memcmp(packet.pixels,active.pixels,sizeof packet.pixels)==0) &&
                    frame.XamlRoot() && frame.XamlRoot()==root.XamlRoot())
                {
                    if (healthy((packet.flags & 1)!=0)) { return true; }
                    if (changed() && button.IsLoaded() && isStart(button) &&
                        vertical==(frame.ActualHeight()>frame.ActualWidth()) && install(packet,rowShift!=0)) { return true; }
                }
                // 限制负边距或裁剪子项的模板可能不能移动整行。撤销后再尝试逐项布局。
                for (int attempt=0;attempt<2;attempt++)
                {
                    if (!restore()) { return false; }
                    check=Check::Locate;
                    budget=2048;
                    ambiguous=false;
                    find(root,nullptr,false,0);
                    if (ambiguous || !button || !frame) { break; }
                    if (install(packet,attempt==0)) { return true; }
                    if (rowShift==0) { break; }
                }
            }
        } catch (...) {}
        restore();
        return false;
    }
};
}
