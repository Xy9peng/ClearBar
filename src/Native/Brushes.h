// 2026/12/24 14:09:53  Xy9peng  系统文字使用独立的可撤销前景动画，保留原始绑定和图标颜色。
#pragma once
#include <windows.h>
#include <vector>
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

// 通道 v4 中仅亚克力允许 0xFF。手动强度 0 仍然是有效且独立的设置。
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

// 仅操作任务栏内具名的系统标签，不读取文字，也不改替代字形的图标控件。
class LetterBrush
{
    using Label = xaml::Controls::TextBlock;
    anim::Storyboard group{nullptr};
    media::SolidColorBrush ink{nullptr};
    std::vector<Label> applied;
    unsigned choice = 0;
    ULONGLONG scanned = 0;

    /// @brief 在当前任务栏的既有视觉树中收集文字标签，跳过字形图标，不读文本。
    /// @param node 当前可视节点
    /// @param labels 接收当前匹配的标签
    /// @param budget 递归访问余量，按节点递减
    /// @param depth 当前深度
    /// @param clock 是否处于时钟、日期或输入法的自适应文字容器
    void collect(xaml::DependencyObject const& node, std::vector<Label>& labels,
        int& budget, int depth, bool clock)
    {
        if (!node || --budget < 0 || depth > 48 || labels.size() >= 96) { return; }
        if (auto element = node.try_as<xaml::FrameworkElement>())
        {
            auto name = element.Name();
            clock = clock || name == L"TimeInnerTextBlock" || name == L"DateInnerTextBlock" ||
                name == L"LanguageInnerTextBlock" || name == L"TimeTextBlock" || name == L"DateTextBlock";
            if (auto label = element.try_as<Label>())
            {
                if (clock || name == L"LabelControl" || name == L"SearchBoxTextBlock" || name == L"BatteryTextBlock")
                {
                    // 不与系统自身的过渡动画争夺同一前景属性。
                    if (label.Foreground() == ink ||
                        label.Foreground() == label.GetAnimationBaseValue(Label::ForegroundProperty()))
                    {
                        labels.push_back(label);
                    }
                }
                return;
            }
        }
        int count = media::VisualTreeHelper::GetChildrenCount(node);
        for (int i = 0; i < count && budget > 0; ++i)
        {
            collect(media::VisualTreeHelper::GetChild(node, i), labels, budget, depth + 1, clock);
        }
    }
public:
    /// @brief 停止文字动画并释放标签引用，恢复系统当前样式。
    /// @param
    void reset()
    {
        if (group) { group.Stop(); }
        group = nullptr;
        ink = nullptr;
        applied.clear();
        choice = 0;
        scanned = 0;
    }

    /// @brief 为已验证的任务栏应用文字颜色，静止时复用原有动画，每五秒核对动态标签。
    /// @param source 当前任务栏的 XAML 宿主
    /// @param mode 0 跟随系统，1 白色，2 黑色
    void update(Source const& source, unsigned mode)
    {
        if (!mode)
        {
            if (choice) { reset(); }
            return;
        }
        auto now = GetTickCount64();
        if (choice == mode && now - scanned < 5000) { return; }
        std::vector<Label> labels;
        int budget = 4096;
        collect(source.Content(), labels, budget, 0, false);
        if (choice == mode && labels == applied)
        {
            scanned = now;
            return;
        }
        reset();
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
        applied.swap(labels);
    }
};

// Every operation runs on the island's own UI thread. A held animation leaves the
// underlying binding/theme intact. Stopping it reveals the latest system brush.
class Brushes {
    LetterBrush letters;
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
    /// @brief 在背景确认成功后单独处理文字，个别系统文字不可用时保留原生背景。
    /// @param source 已核对的任务栏 XAML 宿主
    /// @param selection 系统、白色或黑色
    void foreground(Source const& source, unsigned selection) noexcept
    {
        try { letters.update(source, selection); }
        catch (...) { try { letters.reset(); } catch (...) {} }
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
