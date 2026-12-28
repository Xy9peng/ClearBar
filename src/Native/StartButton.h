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
    int budget{};
    bool ambiguous{};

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
    static bool isApp(Element const& e) {
        auto type = winrt::get_class_name(e);
#if defined(CLEARBAR_TEST) || defined(CLEARBAR_FIXTURE)
        if (e.Name() == L"FixtureApp") return true;
#endif
        return type == L"Taskbar.TaskListButton" || type == L"Taskbar.SearchBoxButton" ||
            type == L"Taskbar.ExperienceToggleButton" || type == L"Taskbar.TaskListButtonContainer";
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
    Rect bounds(Element const& e) const {
        return e.TransformToVisual(frame).TransformBounds({0,0,static_cast<float>(e.ActualWidth()),static_cast<float>(e.ActualHeight())});
    }
    // 只处理原本左对齐或居中的连续原生行。按实际宽度计算分组中心，保留不等宽标签。
    bool plan() {
        auto row = Tree::GetParent(button);
        if (!row) return false;
        auto name = winrt::get_class_name(row);
#if defined(CLEARBAR_TEST) || defined(CLEARBAR_FIXTURE)
        if (!row.try_as<xaml::Controls::Canvas>())
#endif
        if (name != L"Taskbar.TaskbarFrameRepeater" && name != L"Microsoft.UI.Xaml.Controls.ItemsRepeater") return false;
        double width = frame.ActualWidth(), height = frame.ActualHeight();
        if (width < 8*height || height < 28 || height > 120 || frame.FlowDirection() != xaml::FlowDirection::LeftToRight)
            return false;
        int n = Tree::GetChildrenCount(row);
        if (n < 2 || n > 128) return false;
        for (int i=0; i<n; ++i) {
            auto e = Tree::GetChild(row,i).try_as<Element>();
            if (!e || e.Visibility() != xaml::Visibility::Visible || e.ActualWidth() <= 0) continue;
            if (e != button && !isApp(e)) return false;
            if (!e.IsHitTestVisible() || e.Opacity() < .9) return false;
            auto r = bounds(e);
            if (r.Width < 16 || r.Height < height*.5 || r.Height > height+2 || r.X < 0 || r.X+r.Width > width) return false;
            if (auto t = e.RenderTransform()) {
                auto m = t.TransformPoint({0,0}), v = t.TransformPoint({1,1});
                if (m.X != 0 || m.Y != 0 || v.X != 1 || v.Y != 1) return false;
            }
            parts.push_back({e,r});
        }
        if (parts.size()<2) return false;
        std::sort(parts.begin(),parts.end(),[](auto const& a,auto const& b){return a.original.X < b.original.X;});
        auto start=parts.front().original, first=parts[1].original, last=parts.back().original;
        bool alreadyLeft=start.X<=12;
        if (parts.front().node != button || start.Width > 2*height ||
            (!alreadyLeft && (start.X < 2*height || std::abs(start.X + last.X + last.Width - width) > 12))) return false;
        double offset=std::round((width-first.X-last.X-last.Width)/2);
        if ((!alreadyLeft && (offset>=0 || -offset>height)) || first.X+offset < start.Width+height ||
            last.X+last.Width+offset > width-2*height) return false;
        double end = start.X;
        for (auto& p : parts) {
            if (p.original.X < end-1 || p.original.X-end > height*.5) return false;
            p.shift = p.node == button ? (alreadyLeft ? 0 : 4-start.X) : offset;
            end=p.original.X+p.original.Width;
        }
        return true;
    }
    // 命中测试只查询现有视觉树。用户点击、右键与键盘操作均由原系统按钮处理。
    bool hit(double x,double y,Element const& expected) const {
        auto point = winrt::Windows::Foundation::Point{static_cast<float>(x),static_cast<float>(y)};
        auto list=Tree::FindElementsInHostCoordinates(frame.TransformToVisual(nullptr).TransformPoint(point),frame);
        for (auto const& e : list) {
            bool control=false;
            for (auto p=e.try_as<xaml::DependencyObject>(); p && p!=frame; p=Tree::GetParent(p)) {
                if (expected && p==expected) return true;
                if (p==button || p.try_as<xaml::Controls::Control>()) control=true;
            }
            if (control) return false;
        }
        return !expected;
    }
    bool healthy(bool moved) const {
        if (!button || !frame || !button.IsLoaded() || !frame.IsLoaded() || !isStart(button) || !button.IsHitTestVisible() ||
            button.Visibility()!=xaml::Visibility::Visible || button.Opacity()<.9) return false;
        auto b=bounds(button);
        if (b.Width < 16 || b.Height < 16 || b.X < 0 || b.X+b.Width>frame.ActualWidth()+1) return false;
        if (image) {
            if (!icon || Tree::GetParent(image)!=parent || Tree::GetParent(icon)!=parent || icon.Opacity()>.01) return false;
            auto r=bounds(image), s=bounds(icon);
            if (r.Width<8 || r.Height<8 || std::abs(r.X-s.X)>2 || std::abs(r.Y-s.Y)>2 ||
                std::abs(r.Width-s.Width)>2 || std::abs(r.Height-s.Height)>2) return false;
        }
        if (!moved) return hit(b.X+b.Width/2,b.Y+b.Height/2,button);
        auto row=Tree::GetParent(button);
        if (!row || Tree::GetChildrenCount(row)!=rowSize || std::abs(frame.ActualWidth()-frameWidth)>1) return false;
        for (auto const& part:parts) {
            if ((part.node!=button && (!isApp(part.node) || isStart(part.node))) ||
                Tree::GetParent(part.node)!=row || part.node.Visibility()!=xaml::Visibility::Visible) return false;
            auto r=bounds(part.node);
            if (std::abs(r.X-part.original.X-part.shift)>1 || std::abs(r.Width-part.original.Width)>1 ||
                !hit(r.X+r.Width/2,r.Y+r.Height/2,part.node)) return false;
        }
        for (double f : {.15,.85}) if (!hit(b.X+b.Width*f,b.Y+b.Height/2,button)) return false;
        return true;
    }
    int rowSize{};
    double frameWidth{};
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
    bool install(StartPacket const& packet) {
        bool moved = (packet.flags & 1)!=0;
        if (!healthy(false)) return false;
        group=anim::Storyboard();
        if (moved) {
            if (!plan()) return false;
            rowSize=Tree::GetChildrenCount(Tree::GetParent(button));
            frameWidth=frame.ActualWidth();
            auto b=parts.front().original;
            if (parts.front().shift!=0)
                for (double f : {.15,.5,.85}) if (!hit(4+b.Width*f,b.Y+b.Height/2,nullptr)) return false;
            for (auto const& p:parts) {
                if (p.shift==0) continue;
                media::TranslateTransform shift;
                shift.X(p.shift);
                hold(p.node,L"RenderTransform",shift);
            }
        }
        if (packet.flags & 2) {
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
            image.Source(bitmap);
            hold(icon,L"Opacity",winrt::box_value(0.0));
            parent.Children().Append(image);
            parent.UpdateLayout();
        }
        group.Begin();
        group.SkipToFill();
        if (!healthy(moved)) return false;
        active=packet;
        return true;
    }
public:
    // XAML 命中测试看不到独立子窗口。若电量条等原生窗口占据新位置，也要撤销整次布局。
    bool unobstructed(HWND bar, HWND bridge) const noexcept {
        if (!(active.flags & 1)) return true;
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
                    double x=host.left+(origin.X+part.original.X+part.shift)*scale;
                    double y=host.top+(origin.Y+part.original.Y)*scale;
                    if (x<area.right && x+part.original.Width*scale>area.left &&
                        y<area.bottom && y+part.original.Height*scale>area.top) return false;
                }
            }
            return true;
        } catch (...) {return false;}
    }
    bool restore() noexcept {
        try {
            if (group) {group.Stop();group=nullptr;}
            if (parent && image) {
                uint32_t i{};
                if (parent.Children().IndexOf(image,i)) parent.Children().RemoveAt(i);
            }
            image=nullptr;
            frame=nullptr;
            button=nullptr;
            icon=nullptr;
            parent=nullptr;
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
                    frame.XamlRoot() && frame.XamlRoot()==root.XamlRoot() && healthy((packet.flags & 1)!=0)) return true;
                if (!restore()) return false;
                budget=2048;
                ambiguous=false;
                find(root,nullptr,false,0);
                if (!ambiguous && button && frame && install(packet)) return true;
            }
        } catch (...) {}
        restore();
        return false;
    }
};
}
