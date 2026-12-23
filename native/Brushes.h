#pragma once
#include <windows.h>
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

// Every operation runs on the island's own UI thread. A held animation leaves the
// underlying binding/theme intact. Stopping it reveals the latest system brush.
class Brushes {
    RectShape fill{nullptr}, stroke{nullptr};
    media::Brush surface{nullptr}, edge{nullptr};
    anim::Storyboard group{nullptr};
    unsigned mode = 0;

    static bool available(RectShape const& shape) {
        return shape.Fill() && shape.Fill() == shape.GetAnimationBaseValue(xaml::Shapes::Shape::FillProperty());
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
    bool apply(Source const& source, unsigned style, unsigned opacity) noexcept {
        try {
            if (!source || style < 1 || style > 3 || opacity > 100) return false;
            auto root = source.Content();
            if (!root || !root.XamlRoot()) return false;
            if (mode == style && applied() && fill.XamlRoot() == root.XamlRoot()) {
                if (style == 2) {
                    auto acrylic = surface.as<media::AcrylicBrush>();
                    double strength = opacity / 100.0;
                    if (acrylic.TintOpacity() != strength) acrylic.TintOpacity(strength);
                    return acrylic.TintOpacity() == strength && applied();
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
                brush.TintColor(Color{255,33,53,77});
                brush.TintOpacity(opacity / 100.0);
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
