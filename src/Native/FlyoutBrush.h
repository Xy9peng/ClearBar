#pragma once
#include "Brushes.h"
#include <cmath>
#include <winrt/Windows.UI.Xaml.Automation.h>
#include <winrt/Windows.UI.Xaml.Automation.Peers.h>
#include <winrt/Windows.Graphics.Effects.h>
#include <winrt/Windows.UI.Composition.h>
#include <windows.graphics.effects.interop.h>

namespace clearbar {
enum class FlyoutKind { None, Overflow, Start };
namespace fx = winrt::Windows::Graphics::Effects;
namespace comp = winrt::Windows::UI::Composition;
namespace abiFx = ABI::Windows::Graphics::Effects;
using Border = xaml::Controls::Border;

struct FlyoutStyle {
    unsigned kind, strength, rgb;
    explicit FlyoutStyle(UINT_PTR value) :
        kind(unsigned(value & 255)), strength(unsigned((value >> 8) & 255)), rgb(unsigned(value >> 16)) {}
    bool valid() const {
        if (rgb > 0xffffff) return false;
        switch (kind) {
        case 1: case 4: case 5: return !rgb && !strength;
        case 2: return strength <= 100 || (strength == untinted && !rgb);
        case 3: return !strength;
        default: return false;
        }
    }
    Color tint() const {
        return Color{255, BYTE(rgb >> 16), BYTE(rgb >> 8), BYTE(rgb)};
    }
};

// 只组装固定的系统效果图。输入始终是合成器画刷，不含屏幕像素或客户端提供的效果。
struct FlyoutEffect : winrt::implements<FlyoutEffect, fx::IGraphicsEffect, fx::IGraphicsEffectSource,
                                          abiFx::IGraphicsEffectD2D1Interop> {
    using Value=winrt::Windows::Foundation::IInspectable;
    using Inputs=std::vector<fx::IGraphicsEffectSource>;
    using Values=std::vector<Value>;
    GUID id;
    Inputs inputs;
    Values values;
    winrt::hstring name;
    FlyoutEffect(GUID const& type,Inputs in,Values properties) :
        id(type),inputs(std::move(in)),values(std::move(properties)) {}
    winrt::hstring Name() const { return name; }
    void Name(winrt::hstring const& value) { name=value; }
    HRESULT __stdcall GetEffectId(GUID* out) noexcept override {
        if (!out) return E_POINTER;
        *out=id;
        return S_OK;
    }
    HRESULT __stdcall GetNamedPropertyMapping(LPCWSTR, UINT*, abiFx::GRAPHICS_EFFECT_PROPERTY_MAPPING*) noexcept override {
        return E_INVALIDARG;
    }
    HRESULT __stdcall GetPropertyCount(UINT* n) noexcept override {
        if (!n) return E_POINTER;
        *n=static_cast<UINT>(values.size());
        return S_OK;
    }
    HRESULT __stdcall GetProperty(UINT i, ABI::Windows::Foundation::IPropertyValue** value) noexcept override {
        if (!value) return E_POINTER;
        *value=nullptr;
        if (i>=values.size()) return E_INVALIDARG;
        return winrt::get_unknown(values[i])->QueryInterface(IID_PPV_ARGS(value));
    }
    HRESULT __stdcall GetSourceCount(UINT* n) noexcept override {
        if (!n) return E_POINTER;
        *n=static_cast<UINT>(inputs.size());
        return S_OK;
    }
    HRESULT __stdcall GetSource(UINT i,abiFx::IGraphicsEffectSource** item) noexcept override {
        if (!item) return E_POINTER;
        *item=nullptr;
        if (i>=inputs.size()) return E_INVALIDARG;
        return winrt::get_unknown(inputs[i])->QueryInterface(IID_PPV_ARGS(item));
    }
};

// 沿四边按实际像素分配曲面。尺寸、圆角、缩放和主题任一变化都要重新排版。
struct FlyoutGlass {
    float width{},height{};
    bool menu{},light{};
    float scale{1};
    xaml::CornerRadius corners{};
    bool operator==(FlyoutGlass const&) const = default;
    static FlyoutGlass measure(Border const& border,FlyoutKind kind) {
        auto root=border.XamlRoot();
        return {float(border.ActualWidth()),float(border.ActualHeight()),kind==FlyoutKind::Start,
                border.ActualTheme()==xaml::ElementTheme::Light,root?float(root.RasterizationScale()):0.f,
                border.CornerRadius()};
    }
    bool valid() const {
        return scale>=.5f && scale<=8 && width>=16 && height>=16 &&
            width*scale<=16384 && height*scale<=16384;
    }
    // 紧凑面板至少留出短边的六成给内容，防止弯折伸到图标下方。
    float band() const { return std::min(menu?30.f:22.f,.20f*std::min(width,height)); }
    // 位移跟随 XAML 缩放。各圈共用四边的矩阵，高 DPI 下仍至多编译 16 个变换。
    float depth() const { return std::min(16.f,.56f*band())*scale; }
    int level(int row) const {
        float p=std::max(0.f,1-(row+.5f)/(band()*scale));
        return int(std::round(std::min(16.f,depth())*std::pow(p,1.46f)));
    }
    float bend(int row) const { return level(row)*std::max(1.f,depth()/16); }
    Color tint() const {
        if (light)return Color{BYTE(menu?124:84),241,246,251};
        return Color{BYTE(menu?114:74),16,24,35};
    }
};

// 画刷创建成功只说明参数可用。等所有工厂完成异步编译后再交给 XAML，
// 避免暂时隐藏系统底色，或把效果图过于复杂等编译失败当成已应用。
struct FlyoutGraph {
    using Status=comp::CompositionEffectFactoryLoadStatus;
    std::vector<comp::CompositionEffectFactory> factories;
    ULONGLONG started{};
    comp::CompositionEffectBrush build(comp::Compositor const& c,fx::IGraphicsEffect const& graph) {
        if (factories.empty())started=GetTickCount64();
        factories.push_back(c.CreateEffectFactory(graph));
        return factories.back().CreateBrush();
    }
    bool ready() {
        bool pending=false;
        for (auto const& factory:factories) {
            auto status=factory.LoadStatus();
            if (status==Status::Pending)pending=true;
            else if (status!=Status::Success)throw winrt::hresult_error(E_FAIL);
        }
        if (pending && GetTickCount64()-started>=2400)throw winrt::hresult_error(HRESULT_FROM_WIN32(ERROR_TIMEOUT));
        if (!pending)factories.clear();
        return !pending;
    }
    using Property=winrt::Windows::Foundation::PropertyValue;
    using Parameter=comp::CompositionEffectSourceParameter;
    using Source=fx::IGraphicsEffectSource;
    static constexpr GUID affine{0x6aa97485,0x6354,0x4cfc,{0x90,0x8c,0xe4,0xa7,0x4f,0x62,0xc9,0x6c}};
    static constexpr GUID composite{0x48fc9f51,0xf6ac,0x48f1,{0x8b,0x58,0x3b,0x28,0xac,0x46,0xf7,0x6d}};
    static constexpr GUID blur{0x1feb6d69,0x2fe6,0x4ac9,{0x8c,0x58,0x1d,0x7f,0x93,0xe7,0xa6,0xa5}};
    static constexpr GUID matrix{0x921f03d6,0x641c,0x47df,{0x85,0x2d,0xb4,0xbb,0x61,0x53,0xae,0x11}};
    static fx::IGraphicsEffect effect(GUID type,FlyoutEffect::Inputs inputs,FlyoutEffect::Values values={}) {
        return winrt::make<FlyoutEffect>(type,std::move(inputs),std::move(values));
    }
    static fx::IGraphicsEffect diffuse(Source const& source,float sigma) {
        return effect(blur,{source},{Property::CreateSingle(sigma),Property::CreateUInt32(1),Property::CreateUInt32(1)});
    }
    // 在原坐标读取同帧背景，再变换 LayerVisual 的子内容。一个矩阵供四条边共用，
    // 使角落两侧的取色位置一致。各区只绘制被使用的背景和线性插值需要的相邻像素。
    static void strip(comp::Compositor const& c,comp::LayerVisual const& panel,
                      comp::CompositionBrush const& scene,comp::CompositionEffectBrush const& warp,
                      float left,float top,float right,float bottom,float inset) {
        auto size=panel.Size();
        auto cut=c.CreateContainerVisual();
        cut.Size(size);
        cut.Clip(c.CreateInsetClip(left,top,size.x-right,size.y-bottom));
        auto part=c.CreateLayerVisual();
        part.Size(size);
        part.Effect(warp);
        float sx=1-2*inset/size.x,sy=1-2*inset/size.y;
        // 插值多留一个相邻像素，输出仍按原环带裁剪。避免高缩放时采到透明边界。
        float x=std::max(0.f,std::floor(left*sx+inset)-1);
        float y=std::max(0.f,std::floor(top*sy+inset)-1);
        auto source=c.CreateSpriteVisual();
        source.Offset({x,y,0});
        source.Size({std::min(size.x,std::ceil(right*sx+inset)+1)-x,
                     std::min(size.y,std::ceil(bottom*sy+inset)+1)-y});
        source.Brush(scene);
        part.Children().InsertAtTop(source);
        cut.Children().InsertAtTop(part);
        panel.Children().InsertAtTop(cut);
    }
    // 弧面区域散射更少，内部稍柔，避免菜单后面的小字与前景重叠。
    // 光斑在边线内侧达到峰值，四边的明暗不同，不给直边附加白色描边。
    static comp::CompositionLinearGradientBrush profile(comp::Compositor const& c,FlyoutGlass const& size,
                                                        bool across,bool focus) {
        auto brush=c.CreateLinearGradientBrush();
        brush.StartPoint({0,0});
        brush.EndPoint({across?1.f:0.f,across?0.f:1.f});
        brush.InterpolationSpace(comp::CompositionColorSpace::Rgb);
        auto stops=brush.ColorStops();
        float band=size.band()/(across?size.width:size.height);
        auto put=[&](float at,Color color){stops.Append(c.CreateColorGradientStop(at,color));};
        if (focus) {
            put(0,Color{});
            put(.18f*band,Color{32,255,255,255});
            put(.76f*band,Color{255,255,255,255});
            put(1-.76f*band,Color{255,255,255,255});
            put(1-.18f*band,Color{32,255,255,255});
            put(1,Color{});
        } else {
            put(0,Color{3,224,241,255});
            put(.10f*band,Color{BYTE(across?7:10),226,243,255});
            put(.29f*band,Color{2,208,233,255});
            put(.56f*band,Color{5,12,25,44});
            put(.84f*band,Color{});
            put(1-.84f*band,Color{});
            put(1-.45f*band,Color{BYTE(across?6:8),9,21,38});
            put(1-.18f*band,Color{});
            put(1-.08f*band,Color{BYTE(across?5:7),220,235,252});
            put(1,Color{2,217,238,255});
        }
        return brush;
    }
    comp::CompositionEffectBrush finish(comp::Compositor const& c,FlyoutGlass const& size) {
        // 单个合成效果可用的输入数有限，先把两个方向的光泽及景深权重各自合成。
        auto over=effect(composite,{Parameter(L"Tint"),Parameter(L"Edges")},{Property::CreateUInt32(0)});
        auto veil=build(c,effect(composite,{over.as<Source>(),Parameter(L"Ends")},{Property::CreateUInt32(0)}));
        veil.SetSourceParameter(L"Tint",c.CreateColorBrush(size.tint()));
        veil.SetSourceParameter(L"Edges",profile(c,size,true,false));
        veil.SetSourceParameter(L"Ends",profile(c,size,false,false));
        constexpr GUID mask{0xc80ecff0,0x3fd5,0x4f05,{0x83,0x28,0xc5,0xd1,0x72,0x4b,0x4f,0x0a}};
        auto center=build(c,effect(mask,{Parameter(L"X"),Parameter(L"Y")}));
        center.SetSourceParameter(L"X",profile(c,size,true,true));
        center.SetSourceParameter(L"Y",profile(c,size,false,true));
        // 两个独立的参数节点指向同一个已折射的图层。SourceAtop 保留原始透明度，
        // 全屏切换期间的空背景不会被处理成实色遮罩。
        auto clear=diffuse(Parameter(L"Backdrop"),.90f*size.scale);
        // 紧凑面板限制散射宽度，避免中心细节被边带拖偏，同时限制高缩放下的采样半径。
        float sigma=std::min(size.menu?5.6f:3.8f,.05f*std::min(size.width,size.height));
        auto soft=diffuse(Parameter(L"Backdrop"),std::min(16.f,sigma*size.scale));
        auto body=effect(mask,{soft.as<Source>(),Parameter(L"Focus")});
        auto glass=effect(composite,{clear.as<Source>(),body.as<Source>()},{Property::CreateUInt32(6)});
        auto result=build(c,effect(composite,{glass.as<Source>(),Parameter(L"Veil")},{Property::CreateUInt32(6)}));
        result.SetSourceParameter(L"Focus",center);
        result.SetSourceParameter(L"Veil",veil);
        return result;
    }
    comp::LayerVisual liquid(comp::Compositor const& c,FlyoutGlass const& size) {
        if (!size.valid())throw winrt::hresult_invalid_argument();
        float w=std::round(size.width*size.scale),h=std::round(size.height*size.scale);
        auto panel=c.CreateLayerVisual();
        panel.Size({w,h});
        panel.Scale({1/size.scale,1/size.scale,1});
        panel.Effect(finish(c,size));
        auto radius=[&](double n) {
            float r=std::min(float(n)*size.scale,.5f*std::min(w,h));
            return winrt::Windows::Foundation::Numerics::float2{r,r};
        };
        auto const& corners=size.corners;
        panel.Clip(c.CreateRectangleClip(0,0,w,h,radius(corners.TopLeft),radius(corners.TopRight),
                                         radius(corners.BottomRight),radius(corners.BottomLeft)));
        // 用 1.2 倍色度补偿主题底色对鲜艳背景的影响。中性灰与 alpha 不变。
        constexpr float color[]={1.1575f,-.0425f,-.0425f,0, -.143f,1.057f,-.143f,0,
                                 -.0145f,-.0145f,1.1855f,0, 0,0,0,1, 0,0,0,0};
        auto scene=build(c,effect(matrix,{Parameter(L"Scene")},{Property::CreateSingleArray(color),
                               Property::CreateUInt32(1),Property::CreateBoolean(true)}));
        scene.SetSourceParameter(L"Scene",c.CreateBackdropBrush());
        // 按位移合并相邻像素。先画外沿，内部取色不会读到已经折过的外沿。
        for (int row=0;;) {
            int level=size.level(row);
            float a=float(row);
            if (!level) {
                auto center=c.CreateSpriteVisual();
                center.Size({w-2*a,h-2*a});
                center.Offset({a,a,0});
                center.Brush(scene);
                panel.Children().InsertAtTop(center);
                break;
            }
            float d=size.bend(row);
            do { ++row; } while (size.level(row)==level);
            float b=float(row);
            // 逆矩阵以面板中心为原点，四边向内取色，中心保留原比例。
            float x=w/(w-2*d),y=h/(h-2*d);
            float transform[]={x,0,0,y,-d*x,-d*y};
            auto warp=build(c,effect(affine,{Parameter(L"Backdrop")},{Property::CreateUInt32(1),
                            Property::CreateUInt32(1),Property::CreateSingleArray(transform),Property::CreateSingle(0)}));
            strip(c,panel,scene,warp,a,a,w-a,b,d);
            strip(c,panel,scene,warp,a,h-b,w-a,h-a,d);
            strip(c,panel,scene,warp,a,b,b,h-b,d);
            strip(c,panel,scene,warp,w-b,b,w-a,h-b,d);
        }
        return panel;
    }
    comp::CompositionEffectBrush gaussian(comp::Compositor const& c) {
        return build(c,diffuse(Parameter(L"Backdrop"),57.6f));
    }
};

struct FlyoutOptics : media::XamlCompositionBrushBaseT<FlyoutOptics> {
    FlyoutOptics(Border const& target,FlyoutGraph& graph) {
        auto c=xaml::Hosting::ElementCompositionPreview::GetElementVisual(target).Compositor();
        auto brush=graph.gaussian(c);
        brush.SetSourceParameter(L"Backdrop",c.CreateHostBackdropBrush());
        CompositionBrush(brush);
        FallbackColor(Color{255,24,40,61});
    }
};

// 只回传固定的能力码，不返回树结构、句柄、文本或颜色。与 Flyouts.cs 同步。
enum class FlyoutReadiness : LRESULT {
    Ready=0x43460001, InUse, InvalidHost, NoRoot, NoScope, Missing, WrongType, Ambiguous,
    Limit, OtherTree, Empty, Animated, OverlayAnimated, Contrast, NoSize, Graph, Error
};

// 查找必须从已核实的弹窗宿主进入。相同名称的伴随卡片、搜索框和按钮都不是目标。
struct FlyoutTargets {
    Border background{nullptr},overlay{nullptr};
    unsigned budget{256};
    bool scope{};
    FlyoutReadiness result{FlyoutReadiness::Ready};
    void visit(xaml::DependencyObject const& node, FlyoutKind kind, bool inside=false, unsigned depth=0) {
        if (!node || result!=FlyoutReadiness::Ready) return;
        if (!budget || depth>16) { result=FlyoutReadiness::Limit; return; }
        --budget;
        auto item=node.try_as<xaml::FrameworkElement>();
        if (!item) return;
        auto name=item.Name();
        bool menu=kind==FlyoutKind::Start;
        if (name==L"CompanionRoot" || name==L"StartFrame" || name==L"OverflowItemsControl" ||
            item.try_as<xaml::Controls::ItemsControl>()) return;
        if (name==(menu?L"MainMenu":L"OverflowRootGrid")) {
            if (scope) { result=FlyoutReadiness::Ambiguous; return; }
            inside=scope=true;
        }
        if (inside && (name==(menu?L"AcrylicBorder":L"OverflowFlyoutBackgroundBorder") ||
                       (menu && name==L"AcrylicOverlay"))) {
            auto& target=name==L"AcrylicOverlay"?overlay:background;
            auto border=item.try_as<Border>();
            if (target) { result=FlyoutReadiness::Ambiguous; return; }
            if (!border) { result=FlyoutReadiness::WrongType; return; }
            target=border;
        }
        int count=media::VisualTreeHelper::GetChildrenCount(node);
        for (int i=0;i<count && result==FlyoutReadiness::Ready;++i)
            visit(media::VisualTreeHelper::GetChild(node,i),kind,inside,depth+1);
    }
    // 视觉状态在入场动画结束后仍可持有 Background 或 BorderBrush。不能用新动画
    // 抢走这些属性。只有独立的装饰层才允许临时淡出，含内容的 Border 必须保留。
    static bool held(Border const& item,bool stroke) {
        auto property=Border::BackgroundProperty();
        if (item.GetValue(property)!=item.GetAnimationBaseValue(property))return true;
        if (!stroke)return false;
        property=Border::BorderBrushProperty();
        return item.GetValue(property)!=item.GetAnimationBaseValue(property);
    }
    static bool decorative(Border const& item,bool needsGrid) {
        if (item.Child() || item.Clip() || item.Projection() || item.Transform3D())return false;
        if (needsGrid && !media::VisualTreeHelper::GetParent(item).try_as<xaml::Controls::Grid>())return false;
        auto opacity=item.GetAnimationBaseValue(xaml::UIElement::OpacityProperty());
        return opacity && winrt::unbox_value<double>(opacity)==item.Opacity();
    }
    FlyoutReadiness inspect(xaml::UIElement const& root,FlyoutKind kind,bool stroke=false) {
        if (!root || !root.XamlRoot())return FlyoutReadiness::NoRoot;
        if (kind==FlyoutKind::None)return FlyoutReadiness::InvalidHost;
        visit(root,kind);
        if (result!=FlyoutReadiness::Ready)return result;
        if (!scope)return FlyoutReadiness::NoScope;
        if (!background)return FlyoutReadiness::Missing;
        if (background.XamlRoot()!=root.XamlRoot() || (overlay && overlay.XamlRoot()!=root.XamlRoot()))
            return FlyoutReadiness::OtherTree;
        if (!background.Background())return FlyoutReadiness::Empty;
        if ((stroke || held(background,false)) && !decorative(background,true))return FlyoutReadiness::Animated;
        if (overlay && held(overlay,stroke) && !decorative(overlay,false))
            return FlyoutReadiness::OverlayAnimated;
        return FlyoutReadiness::Ready;
    }
};

class FlyoutBrush {
    using Grid=xaml::Controls::Grid;
    using Canvas=xaml::Controls::Canvas;
    using Preview=xaml::Hosting::ElementCompositionPreview;
    comp::LayerVisual lens{nullptr};
    anim::Storyboard group{nullptr};
    Border target{nullptr},layer{nullptr};
    Border surface{nullptr};
    bool fadedOverlay{};
    media::Brush fill{nullptr},clear{nullptr},rim{nullptr};
    UINT_PTR command{};
    FlyoutGlass glass{};
    FlyoutGraph graph;
    FlyoutReadiness failure{FlyoutReadiness::Error};
    void hold(Border const& border,wchar_t const* name,FlyoutEffect::Value const& value) {
        anim::ObjectAnimationUsingKeyFrames change;
        change.EnableDependentAnimation(true);
        anim::DiscreteObjectKeyFrame frame;
        frame.KeyTime(anim::KeyTime{});
        frame.Value(value);
        change.KeyFrames().Append(frame);
        anim::Storyboard::SetTarget(change,border);
        anim::Storyboard::SetTargetProperty(change,name);
        group.Children().Append(change);
    }
    // 在原背景下方放置不接受输入的同格底板。原 Border 及其绑定、动画、命中区域均留在原位。
    // 不调用 ClearValue，不缓存或回写旧主题画刷。还原时只移除本次创建的对象。
    bool place() {
        if (!FlyoutTargets::decorative(target,true) || target.Visibility()!=xaml::Visibility::Visible ||
            target.Opacity()<=0 || target.ActualWidth()<=0 || target.ActualHeight()<=0)return false;
        auto grid=media::VisualTreeHelper::GetParent(target).as<Grid>();
        unsigned index{};
        if (!grid.Children().IndexOf(target,index))return false;
        surface=Border();
        surface.IsHitTestVisible(false);
        xaml::Automation::AutomationProperties::SetAccessibilityView(surface,xaml::Automation::Peers::AccessibilityView::Raw);
        Grid::SetRow(surface,Grid::GetRow(target));
        Grid::SetColumn(surface,Grid::GetColumn(target));
        Grid::SetRowSpan(surface,Grid::GetRowSpan(target));
        Grid::SetColumnSpan(surface,Grid::GetColumnSpan(target));
        Canvas::SetZIndex(surface,Canvas::GetZIndex(target));
        surface.HorizontalAlignment(target.HorizontalAlignment());
        surface.VerticalAlignment(target.VerticalAlignment());
        surface.Margin(target.Margin());
        surface.Width(target.Width());
        surface.Height(target.Height());
        surface.MinWidth(target.MinWidth());
        surface.MinHeight(target.MinHeight());
        surface.MaxWidth(target.MaxWidth());
        surface.MaxHeight(target.MaxHeight());
        surface.CornerRadius(target.CornerRadius());
        surface.BorderThickness(target.BorderThickness());
        surface.BackgroundSizing(target.BackgroundSizing());
        surface.Opacity(target.Opacity());
        surface.Background(fill);
        surface.BorderBrush(rim?rim:target.BorderBrush());
        auto width=target.ActualWidth(),height=target.ActualHeight();
        grid.Children().InsertAt(index,surface);
        grid.UpdateLayout();
        if (target.ActualWidth()!=width || target.ActualHeight()!=height || !aligned() ||
            !FlyoutTargets::decorative(target,true))return false;
        if (lens)Preview::SetElementChildVisual(surface,lens);
        hold(target,L"Opacity",winrt::box_value(0.0));
        return true;
    }
    bool aligned() const {
        if (!surface || target.Child() || !target.XamlRoot() || surface.XamlRoot()!=target.XamlRoot() ||
            media::VisualTreeHelper::GetParent(surface)!=media::VisualTreeHelper::GetParent(target) ||
            surface.ActualWidth()!=target.ActualWidth() || surface.ActualHeight()!=target.ActualHeight() ||
            surface.CornerRadius()!=target.CornerRadius() || surface.BorderThickness()!=target.BorderThickness() ||
            target.Visibility()!=xaml::Visibility::Visible || surface.IsHitTestVisible())return false;
        auto transform=target.TransformToVisual(surface);
        for (auto point:{winrt::Windows::Foundation::Point{0,0},
                         winrt::Windows::Foundation::Point{float(target.ActualWidth()),0},
                         winrt::Windows::Foundation::Point{0,float(target.ActualHeight())}}) {
            auto dest=transform.TransformPoint(point);
            if (std::abs(dest.X-point.X)>.5f || std::abs(dest.Y-point.Y)>.5f)return false;
        }
        return true;
    }
    bool attach(Border const& item,bool overlay) {
        if ((!overlay && lens) || FlyoutTargets::held(item,!!rim)) {
            if (!overlay) {
                if (place())return true;
                failure=FlyoutReadiness::Animated;
                return false;
            }
            if (!FlyoutTargets::decorative(item,false)) {
                failure=FlyoutReadiness::OverlayAnimated;
                return false;
            }
            fadedOverlay=true;
            hold(item,L"Opacity",winrt::box_value(0.0));
        } else {
            hold(item,L"Background",overlay?clear:fill);
            if (rim)hold(item,L"BorderBrush",overlay?clear:rim);
        }
        return true;
    }
    static media::Brush highlight() {
        // 反光只落在两个圆角。直边完全透明，保留模板的边框宽度和命中区域。
        media::LinearGradientBrush brush;
        brush.StartPoint({0,0});
        brush.EndPoint({1,1});
        auto add=[&](double at,Color color) {
            media::GradientStop stop;
            stop.Offset(at);
            stop.Color(color);
            brush.GradientStops().Append(stop);
        };
        add(0,Color{28,180,216,229});
        add(.065,Color{0,180,216,229});
        add(.935,Color{0,180,216,229});
        add(1,Color{21,180,216,229});
        return brush;
    }
    bool current() const {
        if (!group || !target || !target.XamlRoot())return false;
        if (surface && (!aligned() || target.Opacity()!=0))return false;
        if (lens && (!surface || Preview::GetElementChildVisual(surface)!=lens))return false;
        const auto& painted=surface?surface:target;
        if (painted.Background()!=fill || (rim && painted.BorderBrush()!=rim))return false;
        if (!layer)return true;
        if (layer.XamlRoot()!=target.XamlRoot())return false;
        if (fadedOverlay)return !layer.Child() && layer.Opacity()==0;
        return layer.Background()==clear && (!rim || layer.BorderBrush()==clear);
    }
    bool prepare(FlyoutStyle const& style,FlyoutKind kind) {
        clear=media::SolidColorBrush(Color{});
        fill=clear;
        if (style.kind==2) {
            media::AcrylicBrush acrylic;
            acrylic.BackgroundSource(media::AcrylicBackgroundSource::Backdrop);
            acrylic.TintColor(style.strength==untinted?Color{}:style.tint());
            acrylic.TintOpacity(style.strength==untinted?0.0:style.strength/100.0);
            acrylic.FallbackColor(Color{255,24,40,61});
            fill=acrylic;
        } else if (style.kind==3) {
            fill=media::SolidColorBrush(style.tint());
        } else if (style.kind==4) {
            glass=FlyoutGlass::measure(target,kind);
            if (!glass.valid()) { failure=FlyoutReadiness::NoSize; return false; }
            failure=FlyoutReadiness::Graph;
            rim=highlight();
            lens=graph.liquid(Preview::GetElementVisual(target).Compositor(),glass);
        } else if (style.kind==5) {
            failure=FlyoutReadiness::Graph;
            fill=winrt::make<FlyoutOptics>(target,graph).as<media::Brush>();
        }
        return true;
    }
public:
    bool pending() const { return command && !group; }
    FlyoutReadiness reason() const { return failure; }
    bool restore() noexcept {
        try {
            if (group && command) {
                group.Stop();
                if ((target && target.XamlRoot() && ((fill && target.Background()==fill) ||
                        (rim && target.BorderBrush()==rim))) ||
                    (layer && layer.XamlRoot() && clear && (layer.Background()==clear ||
                        (rim && layer.BorderBrush()==clear)))) return false;
            }
            if (surface) {
                if (lens && Preview::GetElementChildVisual(surface)==lens)Preview::SetElementChildVisual(surface,nullptr);
                auto parent=media::VisualTreeHelper::GetParent(surface);
                if (parent) {
                    unsigned index{};
                    auto grid=parent.try_as<Grid>();
                    if (!grid || !grid.Children().IndexOf(surface,index))return false;
                    grid.Children().RemoveAt(index);
                }
                surface=nullptr;
            }
            lens=nullptr;
            fadedOverlay=false;
            group=nullptr;
            target=layer=nullptr;
            clear=fill=rim=nullptr;
            command=0;
            glass={};
            graph={};
            return true;
        } catch (...) { return false; }
    }
    bool apply(xaml::UIElement const& root,FlyoutKind kind,UINT_PTR value) noexcept {
        failure=FlyoutReadiness::Error;
        try {
            FlyoutStyle style(value);
            if (value>0xffffffffffULL || !style.valid() || kind==FlyoutKind::None || !root || !root.XamlRoot())return false;
            bool same=value==command && target && root.XamlRoot()==target.XamlRoot() &&
                (style.kind!=4 || glass==FlyoutGlass::measure(target,kind));
            if (same && current())return true;
            bool resume=same && pending();
            if (!resume && !restore())return false;
            // 编译期间可能关闭、换主题或换模板。再次确认归属后才替换背景。
            FlyoutTargets match;
            auto result=match.inspect(root,kind,style.kind==4);
            if (result!=FlyoutReadiness::Ready || (resume && (target!=match.background || layer!=match.overlay))) {
                failure=result==FlyoutReadiness::Ready?FlyoutReadiness::OtherTree:result;
                restore();
                return false;
            }
            if (!resume) {
                target=match.background;
                layer=match.overlay;
                if (!prepare(style,kind)) { restore(); return false; }
            }
            failure=FlyoutReadiness::Graph;
            if (!graph.ready()) { command=value; return true; }
            failure=FlyoutReadiness::Error;
            command=0;
            group=anim::Storyboard();
            if (attach(target,false) && (!layer || attach(layer,true))) {
                command=value;
                group.Begin();
                group.SkipToFill();
                if (current())return true;
            }
        } catch (...) {}
        restore();
        return false;
    }
    ~FlyoutBrush(){restore();}
};
}
