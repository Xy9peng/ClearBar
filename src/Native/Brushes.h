// 2026/12/29 16:42:31  Xy9peng  只在确认有可着色的字形时回报存在系统图标，排除仅承载时钟的外壳。
// 2026/12/29 16:36:12  Xy9peng  只统计真实显示的快捷设置按钮，忽略副屏折叠模板。
// 2026/12/29 16:11:10  Xy9peng  快捷设置的中性图标与文字分别上色，保留第三方图标、警示色和系统绑定。
// 2026/12/24 14:09:53  Xy9peng  系统文字使用独立的可撤销前景动画，保留原始绑定和图标颜色。
#pragma once
#include <windows.h>
#include <vector>
#include <algorithm>
#undef GetCurrentTime
#include <unknwn.h>
#include <winrt/Windows.Foundation.h>
#include <winrt/Windows.Foundation.Collections.h>
#include <winrt/Windows.UI.h>
#include <winrt/Windows.UI.Xaml.h>
#include <winrt/Windows.UI.Xaml.Controls.h>
#include <winrt/Windows.UI.Xaml.Media.h>
#include <winrt/Windows.UI.Xaml.Media.Animation.h>
#include <winrt/Windows.UI.Xaml.Shapes.h>
#include <winrt/Windows.UI.Xaml.Hosting.h>
#include <windows.ui.xaml.hosting.desktopwindowxamlsource.h>

namespace clearbar {
namespace xaml = winrt::Windows::UI::Xaml;
namespace media = xaml::Media;
namespace anim = media::Animation;
using RectShape = xaml::Shapes::Rectangle;
using Source = xaml::Hosting::DesktopWindowXamlSource;
using Color = winrt::Windows::UI::Color;

// 沿用 v4 的无着色标记，仅亚克力允许 0xFF。手动强度 0 仍是独立的设置。
inline constexpr unsigned untinted = 0xff;
inline constexpr bool validStrength(unsigned style, unsigned strength) {
    return strength <= 100 || (style == 2 && strength == untinted);
}

struct Targets {
    RectShape fill{nullptr}, stroke{nullptr};
    int budget = 2048;
    bool ambiguous = false;

    // Only inspect the names within a TaskbarFrame on a validated taskbar island.
    void visit(xaml::DependencyObject const& node, bool inFrame = false, int depth = 0) {
        if (!node || --budget < 0 || depth > 48 || ambiguous) return;
        auto element = node.try_as<xaml::FrameworkElement>();
        if (element) {
            auto name = element.Name();
            if (!inFrame && (name == L"TaskbarFrame" || winrt::get_class_name(node) == L"Taskbar.TaskbarFrame"))
                inFrame = true;
            if (inFrame && (name == L"BackgroundFill" || name == L"BackgroundStroke")) {
                if (auto rect = node.try_as<RectShape>()) {
                    auto& target = name == L"BackgroundFill" ? fill : stroke;
                    if (target) ambiguous = true;
                    target = rect;
                }
                return;
            }
        }
        int count = media::VisualTreeHelper::GetChildrenCount(node);
        for (int i = 0; i < count && budget > 0 && !ambiguous; ++i)
            visit(media::VisualTreeHelper::GetChild(node, i), inFrame, depth + 1);
    }
};

// 两组前景各自持有可撤销的动画。文字和图标共用字形控件，但仅在明确的系统容器内识别图标。
class LabelBrush
{
    using Label = xaml::Controls::TextBlock;
    anim::Storyboard group{nullptr};
    media::SolidColorBrush ink{nullptr};
    std::vector<Label> applied;
    unsigned choice = 0;
    ULONGLONG scanned = 0;
    enum class Scope { None, Text, Quick, Glyph, Battery };
    bool quick = false;

    /// @brief 核对系统当前基色，跳过低电量、充电和隐私等有颜色的状态层。
    /// @param label 快捷设置组中经过识别的字形
    /// @return 基色为可见的近中性色时返回真，不改变原画刷
    static bool neutral(Label const& label)
    {
        auto base = label.GetAnimationBaseValue(Label::ForegroundProperty()).try_as<media::SolidColorBrush>();
        if (!base) { return false; }
        auto color = base.Color();
        int spread = (std::max)({color.R,color.G,color.B}) - (std::min)({color.R,color.G,color.B});
        return color.A != 0 && spread <= 20;
    }

    /// @brief 仅按已有控件的类型和名称确定范围，不读取任何文本、图标数据或辅助功能描述。
    /// @param node 当前可视节点
    /// @param labels 接收当前匹配的标签
    /// @param budget 递归访问余量，按节点递减
    /// @param depth 当前深度
    /// @param scope 祖先节点限定的文字、快捷设置或图标范围
    /// @param icons 为真时仅收集快捷设置图标，否则仅收集具名系统文字
    void collect(xaml::DependencyObject const& node, std::vector<Label>& labels,
        int& budget, int depth, Scope scope, bool icons)
    {
        if (!node || --budget < 0 || depth > 48 || labels.size() >= 96) { return; }
        if (auto element = node.try_as<xaml::FrameworkElement>())
        {
            auto name = element.Name();
            if (icons)
            {
                // 副屏可能实例化与主屏相同的托盘模板，却只显示时钟。
                if (element.Visibility() != xaml::Visibility::Visible) { return; }
                bool control = name == L"ControlCenterButton" && winrt::get_class_name(element) == L"SystemTray.OmniButton";
#if defined(CLEARBAR_TEST) || defined(CLEARBAR_FIXTURE)
                control = control || name == L"FixtureQuick";
#endif
                if (control)
                {
                    if (element.ActualWidth() < 1 || element.ActualHeight() < 1 ||
                        !element.IsHitTestVisible() || element.Opacity() <= 0) { return; }
                    scope = Scope::Quick;
                }
                else if (scope == Scope::Quick)
                {
                    auto type = winrt::get_class_name(element);
                    if (type == L"SystemTray.TextIconContent") { scope = Scope::Glyph; }
                    else if (type == L"SystemTray.BatteryIconContent") { scope = Scope::Battery; }
                    else if (type == L"SystemTray.NotifyIconView" || type == L"SystemTray.ImageIconContent") { return; }
                }
#if defined(CLEARBAR_TEST) || defined(CLEARBAR_FIXTURE)
                if (scope == Scope::Quick && name == L"FixtureGlyph") { scope = Scope::Glyph; }
                if (scope == Scope::Quick && name == L"FixtureBattery") { scope = Scope::Battery; }
#endif
            }
            else if (name == L"TimeInnerTextBlock" || name == L"DateInnerTextBlock" ||
                name == L"LanguageInnerTextBlock" || name == L"TimeTextBlock" || name == L"DateTextBlock")
            {
                scope = Scope::Text;
            }
            if (auto label = element.try_as<Label>())
            {
                // 仅取电池图层所在 Grid，外侧的百分比文本不归图标选项控制。
                bool target = icons ?
                    ((scope == Scope::Glyph && name == L"InnerTextBlock") ||
                     (scope == Scope::Battery && name != L"BatteryTextBlock" &&
                      media::VisualTreeHelper::GetParent(label).try_as<xaml::Controls::Grid>())) :
                    (scope == Scope::Text || name == L"LabelControl" || name == L"SearchBoxTextBlock" || name == L"BatteryTextBlock");
                if (!target) { return; }
                if (icons)
                {
                    // 只有时钟的副屏也能有可见的 ControlCenterButton；彩色提醒本来就应保留。
                    if (!neutral(label)) { return; }
                    quick = true;
                }
                if (label.Foreground() == ink || label.Foreground() == label.GetAnimationBaseValue(Label::ForegroundProperty()))
                {
                    labels.push_back(label);
                }
                return;
            }
        }
        int count = media::VisualTreeHelper::GetChildrenCount(node);
        for (int i = 0; i < count && budget > 0; ++i)
        {
            collect(media::VisualTreeHelper::GetChild(node, i), labels, budget, depth + 1, scope, icons);
        }
    }
public:
    /// @brief 返回是否有可着色的快捷设置字形及是否已上色，不暴露图标内容。
    /// @param
    /// @return 位 0 表示有已着色图标，位 1 表示存在可着色字形
    unsigned status() const noexcept
    {
        return (applied.empty() ? 0u : 1u) | (quick ? 2u : 0u);
    }

    /// @brief 释放本组前景动画及控件引用，恢复系统当前样式。
    /// @param
    void reset()
    {
        if (group) { group.Stop(); }
        group = nullptr;
        ink = nullptr;
        applied.clear();
        choice = 0;
        scanned = 0;
        quick = false;
    }

    /// @brief 分组应用前景色，静止时复用原有动画，每五秒核对动态控件。
    /// @param source 当前任务栏的 XAML 宿主
    /// @param mode 0 跟随系统，1 白色，2 黑色
    /// @param icons 为真时只匹配快捷设置图标
    void update(Source const& source, unsigned mode, bool icons)
    {
        if (!mode)
        {
            if (choice) { reset(); }
            return;
        }
        auto now = GetTickCount64();
        if (choice == mode && now - scanned < 5000)
        {
            if (!icons) { return; }
            // 系统切入彩色状态时，在下一轮心跳让出颜色，无需持续遍历视觉树。
            bool unchanged = true;
            for (auto const& label : applied)
            {
                if (!neutral(label) || label.Foreground() != ink) { unchanged = false; break; }
            }
            if (unchanged) { return; }
        }
        std::vector<Label> labels;
        int budget = 4096;
        quick = false;
        collect(source.Content(), labels, budget, 0, Scope::None, icons);
        if (choice == mode && labels == applied)
        {
            scanned = now;
            return;
        }
        bool hasQuick = quick;
        reset();
        quick = hasQuick;
        choice = mode;
        scanned = now;
        if (labels.empty()) { return; }
        ink = media::SolidColorBrush(mode == 1 ? Color{255,255,255,255} : Color{255,0,0,0});
        group = anim::Storyboard();
        for (auto const& label : labels)
        {
            anim::ObjectAnimationUsingKeyFrames change;
            change.EnableDependentAnimation(true);
            anim::DiscreteObjectKeyFrame key;
            key.KeyTime(anim::KeyTime{});
            key.Value(ink);
            change.KeyFrames().Append(key);
            anim::Storyboard::SetTarget(change, label);
            anim::Storyboard::SetTargetProperty(change, L"Foreground");
            group.Children().Append(change);
        }
        group.Begin();
        group.SkipToFill();
        for (auto const& label : labels)
        {
            if (label.Foreground() != ink) { reset(); return; }
        }
        applied.swap(labels);
    }
};

// Every operation runs on the island's own UI thread. A held animation leaves the
// underlying binding/theme intact. Stopping it reveals the latest system brush.
class Brushes {
    LabelBrush letters, icons;
    RectShape fill{nullptr}, stroke{nullptr};
    media::Brush surface{nullptr}, edge{nullptr};
    anim::Storyboard group{nullptr};
    unsigned mode = 0;

    static bool available(RectShape const& shape) {
        return shape.Fill() && shape.Fill() == shape.GetAnimationBaseValue(xaml::Shapes::Shape::FillProperty());
    }
    // 使用原有画刷切换着色，不撤下背景动画，也不干扰独立的文字保护。
    static bool updateAcrylic(media::AcrylicBrush const& brush, unsigned strength) {
        const bool automatic = strength == untinted;
        const Color tint = automatic ? Color{} : Color{255,33,53,77};
        const double opacity = automatic ? 0.0 : strength / 100.0;
        if (brush.TintOpacity() != opacity) brush.TintOpacity(opacity);
        if (brush.TintColor() != tint) brush.TintColor(tint);
        return brush.TintOpacity() == opacity && brush.TintColor() == tint;
    }
    void add(RectShape const& target, media::Brush const& brush) {
        anim::ObjectAnimationUsingKeyFrames change;
        change.EnableDependentAnimation(true);
        anim::DiscreteObjectKeyFrame key;
        key.KeyTime(anim::KeyTime{});
        key.Value(brush);
        change.KeyFrames().Append(key);
        anim::Storyboard::SetTarget(change, target);
        anim::Storyboard::SetTargetProperty(change, L"Fill");
        group.Children().Append(change);
    }
public:
    bool active() const { return group != nullptr; }
    bool applied() const {
        return group && fill.XamlRoot() && fill.Fill() == surface &&
            (!stroke || (stroke.XamlRoot() == fill.XamlRoot() && stroke.Fill() == edge));
    }
    bool restore() noexcept {
        try {
            letters.reset();
            icons.reset();
            if (group) {
                group.Stop();
                if ((fill.XamlRoot() && fill.Fill() == surface) ||
                    (stroke && stroke.XamlRoot() && stroke.Fill() == edge)) return false;
            }
            group = nullptr;
            surface = nullptr;
            edge = nullptr;
            fill = nullptr;
            stroke = nullptr;
            mode = 0;
            return true;
        } catch (...) { return false; }
    }
    /// @brief 只读返回本任务栏的系统图标状态，不触发渲染。
    /// @param
    /// @return 快捷设置识别和图标应用标志
    unsigned iconStatus() const noexcept { return icons.status(); }

    /// @brief 背景确认后独立应用两组前景，单组失败只恢复本组。
    /// @param source 已核对的任务栏 XAML 宿主
    /// @param selection 系统、白色或黑色
    /// @param systemIcons 系统图标的独立颜色选择
    void foreground(Source const& source, unsigned selection, unsigned systemIcons = 0) noexcept
    {
        try { letters.update(source, selection, false); }
        catch (...) { try { letters.reset(); } catch (...) {} }
        try { icons.update(source, systemIcons, true); }
        catch (...) { try { icons.reset(); } catch (...) {} }
    }
    bool apply(Source const& source, unsigned style, unsigned opacity) noexcept {
        try {
            if (!source || style < 1 || style > 3 || !validStrength(style, opacity)) return false;
            auto root = source.Content();
            if (!root || !root.XamlRoot()) return false;
            if (mode == style && applied() && fill.XamlRoot() == root.XamlRoot()) {
                if (style == 2) {
                    return updateAcrylic(surface.as<media::AcrylicBrush>(), opacity) && applied();
                }
                return true;
            }
            if (!restore()) return false;
            Targets targets;
            targets.visit(root);
            if (targets.budget <= 0 || targets.ambiguous || !targets.fill || !available(targets.fill) ||
                targets.fill.XamlRoot() != root.XamlRoot() ||
                (targets.stroke && (targets.stroke.XamlRoot() != root.XamlRoot() || !available(targets.stroke))))
                return false;
            fill = targets.fill;
            stroke = targets.stroke;
            if (style == 2) {
                media::AcrylicBrush brush;
                brush.BackgroundSource(media::AcrylicBackgroundSource::Backdrop);
                if (!updateAcrylic(brush, opacity)) return false;
                // 系统关闭透明效果时沿用原有实色兜底，避免文字失去对比度。
                brush.FallbackColor(Color{255,24,40,61});
                surface = brush;
            } else {
                surface = media::SolidColorBrush(style == 1 ? Color{} : Color{255,24,40,61});
            }
            group = anim::Storyboard();
            add(fill, surface);
            if (stroke) {
                edge = media::SolidColorBrush(Color{});
                add(stroke, edge);
            }
            group.Begin();
            group.SkipToFill();
            if (applied()) {
                mode = style;
                return true;
            }
        } catch (...) {}
        restore();
        return false;
    }
    ~Brushes() { restore(); }
};
}
