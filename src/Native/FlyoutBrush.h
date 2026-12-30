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
    // 法向取景始终向面板内前进。切向朝外取样，使线条在边缘向中心弯，而非向外散开。
    float reach() const { return std::round(band()*scale); }
    // 内外两段共用中点，窄托盘的表面更平缓。每向内一像素，
    // 背景坐标前进 1/4 到 3/4 像素，避免多次读回同一片文字。
    float normal(float d) const {
        float change=menu?.5f:.25f;
        return (1-change)*.5f*(reach()-d)+change*std::max(0.f,std::round(reach()*.5f)-d);
    }
    float depth() const { return normal(0); }
    float bend(float d) const { return .165f*reach()*std::pow(std::max(0.f,1-d/reach()),1.28f); }
    Color tint() const {
        if (light)return Color{BYTE(menu?90:60),241,246,251};
        return Color{BYTE(menu?80:56),16,24,35};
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
    // 隐藏的 CoreWindow 有时暂停自动提交。等待期间保留同一棵离屏树，
    // 可见后才开始计算编译超时。控制器失联时仍由宿主的看门狗统一撤销。
    bool expired(bool hidden,ULONGLONG now) {
        if (hidden)started=0;
        else if (!started)started=now;
        return !hidden && now-started>=2400;
    }
    bool ready(bool hidden=false) {
        bool pending=false;
        for (auto const& factory:factories) {
            auto status=factory.LoadStatus();
            if (status==Status::Pending)pending=true;
            else if (status!=Status::Success)throw winrt::hresult_error(E_FAIL);
        }
        if (pending && expired(hidden,GetTickCount64()))throw winrt::hresult_error(HRESULT_FROM_WIN32(ERROR_TIMEOUT));
        if (!pending)factories.clear();
        return !pending;
    }
    using Property=winrt::Windows::Foundation::PropertyValue;
    using Parameter=comp::CompositionEffectSourceParameter;
    using Source=fx::IGraphicsEffectSource;
    static constexpr GUID affine{0x6aa97485,0x6354,0x4cfc,{0x90,0x8c,0xe4,0xa7,0x4f,0x62,0xc9,0x6c}};
    static constexpr GUID composite{0x48fc9f51,0xf6ac,0x48f1,{0x8b,0x58,0x3b,0x28,0xac,0x46,0xf7,0x6d}};
    static constexpr GUID blur{0x1feb6d69,0x2fe6,0x4ac9,{0x8c,0x58,0x1d,0x7f,0x93,0xe7,0xa6,0xa5}};
    static fx::IGraphicsEffect effect(GUID type,FlyoutEffect::Inputs inputs,FlyoutEffect::Values values={}) {
        return winrt::make<FlyoutEffect>(type,std::move(inputs),std::move(values));
    }
    static fx::IGraphicsEffect diffuse(Source const& source,float sigma) {
        return effect(blur,{source},{Property::CreateSingle(sigma),Property::CreateUInt32(1),Property::CreateUInt32(1)});
    }
    // 以裁剪块的左上角为原点定义逆向取样，换算为局部图层的正向变换。
    // 给滤波留三像素余量，源和目标始终限制在弹窗内。
    void strip(comp::Compositor const& c,comp::ContainerVisual const& panel,comp::CompositionBrush const& scene,
               float left,float top,float width,float height,float sx,float sy,float dx,float dy) {
        auto size=panel.Size();
        float ox=std::max(0.f,std::min(left,std::floor(left+dx)-3));
        float oy=std::max(0.f,std::min(top,std::floor(top+dy)-3));
        float r=std::min(size.x,std::max(left+width,std::ceil(left+dx+width*sx)+3));
        float b=std::min(size.y,std::max(top+height,std::ceil(top+dy+height*sy)+3));
        float transform[]={1/sx,0,0,1/sy,((sx-1)*(left-ox)-dx)/sx,((sy-1)*(top-oy)-dy)/sy};
        auto warp=build(c,effect(affine,{Parameter(L"Backdrop")},{Property::CreateUInt32(1),
            Property::CreateUInt32(1),Property::CreateSingleArray(transform),Property::CreateSingle(0)}));
        auto cut=c.CreateContainerVisual();
        cut.Offset({left,top,0});
        cut.Size({width,height});
        cut.Clip(c.CreateInsetClip());
        auto part=c.CreateLayerVisual();
        part.Offset({ox-left,oy-top,0});
        part.Size({r-ox,b-oy});
        part.Effect(warp);
        auto source=c.CreateSpriteVisual();
        source.Size(part.Size());
        source.Brush(scene);
        part.Children().InsertAtTop(source);
        cut.Children().InsertAtTop(part);
        panel.Children().InsertAtTop(cut);
    }
    // 光斑在边线内侧达到峰值，四边的明暗不同，不给直边附加白色描边。
    static comp::CompositionLinearGradientBrush profile(comp::Compositor const& c,FlyoutGlass const& size,
                                                        bool across) {
        auto brush=c.CreateLinearGradientBrush();
        brush.StartPoint({0,0});
        brush.EndPoint({across?1.f:0.f,across?0.f:1.f});
        brush.InterpolationSpace(comp::CompositionColorSpace::Rgb);
        auto stops=brush.ColorStops();
        float band=size.band()/(across?size.width:size.height);
        auto put=[&](float at,Color color){stops.Append(c.CreateColorGradientStop(at,color));};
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
        return brush;
    }
    comp::CompositionEffectBrush finish(comp::Compositor const& c,FlyoutGlass const& size) {
        // 合并边光和底色，直接叠在曲面上。取消覆盖整个弹窗的模糊和清晰度蒙版。
        auto over=effect(composite,{Parameter(L"Tint"),Parameter(L"Edges")},{Property::CreateUInt32(0)});
        auto veil=build(c,effect(composite,{over.as<Source>(),Parameter(L"Ends")},{Property::CreateUInt32(0)}));
        veil.SetSourceParameter(L"Tint",c.CreateColorBrush(size.tint()));
        veil.SetSourceParameter(L"Edges",profile(c,size,true));
        veil.SetSourceParameter(L"Ends",profile(c,size,false));
        auto result=build(c,effect(composite,{Parameter(L"Backdrop"),Parameter(L"Veil")},{Property::CreateUInt32(6)}));
        result.SetSourceParameter(L"Veil",veil);
        return result;
    }
    comp::ContainerVisual liquid(comp::Compositor const& c,FlyoutGlass const& size) {
        if (!size.valid())throw winrt::hresult_invalid_argument();
        float w=std::round(size.width*size.scale),h=std::round(size.height*size.scale);
        // 开始菜单的中央面积大。直接在实时取色时混入底色，省去整张菜单的中间纹理和渐变合成。
        // 托盘沿用已有的图层与边光。
        comp::ContainerVisual panel{nullptr};
        if (size.menu)panel=c.CreateContainerVisual();
        else {
            auto tray=c.CreateLayerVisual();
            tray.Effect(finish(c,size));
            panel=tray;
        }
        panel.Size({w,h});
        panel.Scale({1/size.scale,1/size.scale,1});
        auto radius=[&](double n) {
            float r=std::min(float(n)*size.scale,.5f*std::min(w,h));
            return winrt::Windows::Foundation::Numerics::float2{r,r};
        };
        auto const& corners=size.corners;
        panel.Clip(c.CreateRectangleClip(0,0,w,h,radius(corners.TopLeft),radius(corners.TopRight),
                                         radius(corners.BottomRight),radius(corners.BottomLeft)));
        // 以源透明度为底色权重，缺少背景时保持透明。托盘使用单位矩阵。
        constexpr GUID matrix{0x921f03d6,0x641c,0x47df,{0x85,0x2d,0xb4,0xbb,0x61,0x53,0xae,0x11}};
        const auto tint=size.tint();
        float alpha=size.menu?tint.A/255.f:0.f,keep=1-alpha;
        float color[]={keep,0,0,0, 0,keep,0,0, 0,0,keep,0,
                       alpha*tint.R/255,alpha*tint.G/255,alpha*tint.B/255,1, 0,0,0,0};
        auto scene=build(c,effect(matrix,{Parameter(L"Scene")},{Property::CreateSingleArray(color),
                               Property::CreateUInt32(1),Property::CreateBoolean(true)}));
        scene.SetSourceParameter(L"Scene",c.CreateBackdropBrush());
        float band=size.reach();
        // 法向曲线仅在带宽中点改变斜率，每侧两段即可精确表示。切向取样稍偏向
        // 远离接缝的一侧，保留外缘的弯折和内缘的直通。
        for(int i=0;i<2;i++) {
            float a=std::round(i*band/2),b=std::round((i+1)*band/2);
            if (a==b)continue;
            float d=size.bend((i?.78f:.22f)*band);
            float outer=size.normal(a),inner=size.normal(b);
            float rate=1+(inner-outer)/(b-a);
            float sx=1+2*d/(w-2*band),sy=1+2*d/(h-2*band);
            strip(c,panel,scene,band,a,w-2*band,b-a,sx,rate,-d,outer);
            strip(c,panel,scene,band,h-b,w-2*band,b-a,sx,rate,-d,-inner);
            strip(c,panel,scene,a,band,b-a,h-2*band,rate,sy,outer,-d);
            strip(c,panel,scene,w-b,band,b-a,h-2*band,rate,sy,-inner,-d);
        }
        // 四角各自只取一次背景，两轴同步转向。
        for(bool right:{false,true})for(bool bottom:{false,true}) {
            float q=size.bend(.4f*band),k=1-(size.depth()+q)/band;
            strip(c,panel,scene,right?w-band:0,bottom?h-band:0,band,band,
                k,k,right?q:size.depth(),bottom?q:size.depth());
        }
        // 菜单中央最后绘制，避免四边重复采到已着色的中央。托盘保留原有整块直通底板。
        auto base=c.CreateSpriteVisual();
        base.Brush(scene);
        if (size.menu) {
            base.Offset({band,band,0});
            base.Size({w-2*band,h-2*band});
            panel.Children().InsertAtTop(base);
        } else {
            base.Size({w,h});
            panel.Children().InsertAtBottom(base);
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
    bool scope{},launcher{},mainContent{};
    FlyoutReadiness result{FlyoutReadiness::Ready};
    // 另一种系统开始菜单把背景直接放在 LauncherFrame 的 RootGrid / RootContent 中。
    // 仅识别这条完整路径，搜索页、伴随卡片或普通同名网格都不能单独成为目标。
    static bool docked(xaml::FrameworkElement const& content) {
        if (!content || content.Name()!=L"RootContent" || !content.XamlRoot() ||
            !content.try_as<xaml::Controls::Grid>())return false;
        auto grid=media::VisualTreeHelper::GetParent(content).try_as<xaml::Controls::Grid>();
        if (!grid || grid.Name()!=L"RootGrid" || grid.XamlRoot()!=content.XamlRoot())return false;
        auto frame=media::VisualTreeHelper::GetParent(grid).try_as<xaml::FrameworkElement>();
        if (!frame || frame.XamlRoot()!=content.XamlRoot())return false;
#ifdef CLEARBAR_TEST
        if (frame.Name()==L"ClearBar.TestLauncherFrame")return true;
#endif
        return winrt::get_class_name(frame)==L"StartDocked.LauncherFrame";
    }
    void visit(xaml::DependencyObject const& node, FlyoutKind kind, bool inside=false, unsigned depth=0) {
        if (!node || result!=FlyoutReadiness::Ready) return;
        if (!budget || depth>16) { result=FlyoutReadiness::Limit; return; }
        --budget;
        auto item=node.try_as<xaml::FrameworkElement>();
        if (!item) return;
        auto name=item.Name();
        bool menu=kind==FlyoutKind::Start;
        // LauncherFrame 只查两层：背景是直接子项，遮罩在 MainContent 下。
        // 不沿应用列表、搜索面板或推荐项继续向下遍历。
        if (launcher && depth!=0) {
            if (depth==1 && name==L"MainContent") {
                if (mainContent) { result=FlyoutReadiness::Ambiguous; return; }
                if (!item.try_as<xaml::Controls::Grid>()) { result=FlyoutReadiness::WrongType; return; }
                mainContent=true;
            } else if (name!=(depth==1?L"AcrylicBorder":L"AcrylicOverlay"))return;
        }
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
            if (launcher)return;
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
        launcher=kind==FlyoutKind::Start && docked(root.try_as<xaml::FrameworkElement>());
        scope=launcher;
        visit(root,kind,launcher);
        if (result!=FlyoutReadiness::Ready)return result;
        if (!scope)return FlyoutReadiness::NoScope;
        if (!background)return FlyoutReadiness::Missing;
        if (launcher && media::VisualTreeHelper::GetParent(background)!=root)return FlyoutReadiness::OtherTree;
        if (background.XamlRoot()!=root.XamlRoot() || (overlay && overlay.XamlRoot()!=root.XamlRoot()))
            return FlyoutReadiness::OtherTree;
        if (!background.Background())return FlyoutReadiness::Empty;
        if ((stroke || held(background,false)) && !decorative(background,true))return FlyoutReadiness::Animated;
        if (overlay && held(overlay,stroke) && !decorative(overlay,false))
            return FlyoutReadiness::OverlayAnimated;
        return FlyoutReadiness::Ready;
    }
};

// 每个弹窗只暂存一个已从 XAML 摘下的合成树。没有原控件、系统画刷或截图。
struct FlyoutCache {
    comp::ContainerVisual lens{nullptr};
    FlyoutGlass size{};
};

class FlyoutBrush {
    using Grid=xaml::Controls::Grid;
    using Canvas=xaml::Controls::Canvas;
    using Preview=xaml::Hosting::ElementCompositionPreview;
    comp::ContainerVisual lens{nullptr};
    anim::Storyboard group{nullptr},staged{nullptr};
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
    bool place(bool staging=false) {
        if (!FlyoutTargets::decorative(target,true) || target.Visibility()!=xaml::Visibility::Visible ||
            target.Opacity()<=0 || target.ActualWidth()<=0 || target.ActualHeight()<=0)return false;
        auto grid=media::VisualTreeHelper::GetParent(target).as<Grid>();
        unsigned index{};
        if (!grid.Children().IndexOf(target,index))return false;
        // 隐藏期间已接好透明底板和折射树。确认布局与归属后才让它显示。
        if (surface) {
            if (staging || !index || grid.Children().GetAt(index-1)!=surface || surface.Opacity()!=0)return false;
            if (!aligned()) {
                grid.UpdateLayout();
                if (!aligned() || glass!=FlyoutGlass::measure(target,FlyoutKind::Start) ||
                    !FlyoutTargets::decorative(target,true))return false;
            }
            if (Preview::GetElementChildVisual(surface)!=lens)return false;
            surface.Opacity(target.Opacity());
            if (!staged)hold(target,L"Opacity",winrt::box_value(0.0));
            return true;
        }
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
        surface.Opacity(staging?0:target.Opacity());
        surface.Background(fill);
        surface.BorderBrush(rim?rim:target.BorderBrush());
        auto width=target.ActualWidth(),height=target.ActualHeight();
        grid.Children().InsertAt(index,surface);
        if (staging) {
            // 预接到自己的透明底板，系统背景与遮罩仍由 Windows 控制。
            Preview::SetElementChildVisual(surface,lens);
            return true;
        }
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
    bool prepare(FlyoutStyle const& style,FlyoutKind kind,FlyoutCache* cache) {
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
            auto compositor=Preview::GetElementVisual(target).Compositor();
            if (cache && cache->lens && cache->size==glass && cache->lens.Compositor()==compositor)
                lens=std::move(cache->lens);
            else lens=graph.liquid(compositor,glass);
        } else if (style.kind==5) {
            failure=FlyoutReadiness::Graph;
            fill=winrt::make<FlyoutOptics>(target,graph).as<media::Brush>();
        }
        return true;
    }
public:
    bool pending() const { return command && !group; }
    // 画刷未就绪时无需重新遍历菜单模板。
    bool startReady() { return pending() && surface && lens && glass.menu && graph.ready(true); }
    // 完成通知只可接续仍属于原模板、尺寸与主题不变的预置请求。
    bool waitingForStart(xaml::UIElement const& root) const {
        return pending() && surface && lens && glass.menu && target && root && root.XamlRoot() &&
            root.XamlRoot()==target.XamlRoot() && glass==FlyoutGlass::measure(target,FlyoutKind::Start);
    }
    FlyoutReadiness reason() const { return failure; }
    bool restore(FlyoutCache* cache=nullptr) noexcept {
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
            // 只复用完整挂载并已成功还原的玻璃。编译中的图层或失败的请求直接释放。
            if (cache && group && command && lens) *cache={std::move(lens),glass};
            lens=nullptr;
            fadedOverlay=false;
            staged=nullptr;
            group=nullptr;
            target=layer=nullptr;
            clear=fill=rim=nullptr;
            command=0;
            glass={};
            graph={};
            return true;
        } catch (...) { return false; }
    }
    bool apply(xaml::UIElement const& root,FlyoutKind kind,UINT_PTR value,FlyoutCache* cache=nullptr,bool hidden=false,
               comp::CompositionCommitBatch* submission=nullptr) noexcept {
        failure=FlyoutReadiness::Error;
        try {
            FlyoutStyle style(value);
            if (value>0xffffffffffULL || !style.valid() || kind==FlyoutKind::None || !root || !root.XamlRoot())return false;
            bool same=value==command && target && root.XamlRoot()==target.XamlRoot() &&
                (style.kind!=4 || glass==FlyoutGlass::measure(target,kind));
            if (same && current())return true;
            bool resume=same && pending();
            // 隐藏期间或刚唤醒时，尚在编译的同一棵树无需反复扫描系统模板。
            // 就绪后仍按下方流程核对控件身份与系统动画，再启动预置的动画。
            if (resume && staged) {
                failure=FlyoutReadiness::Graph;
                if (!graph.ready(hidden))return true;
            }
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
                if (!prepare(style,kind,cache)) { restore(); return false; }
            }
            failure=FlyoutReadiness::Graph;
            if (!graph.ready(hidden)) {
                command=value;
                // 首次预置只请求一次异步提交，不阻塞 XAML 线程。系统可延后处理，
                // 挂载前仍逐项核对工厂状态，绝不以提交请求本身作为成功回执。
                if (hidden && !resume) {
                    // 仅对允许提前准备的开始菜单插入不可见、不可命中的底板。
                    // 未就绪前不接管系统画刷或遮罩，也不强制隐藏窗口立即执行布局。
                    if (kind==FlyoutKind::Start && lens) {
                        if (!place(true)) {
                            failure=FlyoutReadiness::Animated;
                            restore();
                            return false;
                        }
                        // 只构造零时长动画，不启动。首次展开前复核遮罩的系统动画状态。
                        group=anim::Storyboard();
                        hold(target,L"Opacity",winrt::box_value(0.0));
                        if (layer && !attach(layer,true)) { restore(); return false; }
                        staged=std::move(group);
                    }
                    try {
                        auto c=graph.factories.front().Compositor();
                        if (submission && staged) {
                            try { *submission=c.GetCommitBatch(comp::CompositionBatchTypes::Effect); }
                            catch (winrt::hresult_error const&) { /* 仍请求提交，由控制端复核。 */ }
                        }
                        (void)c.RequestCommitAsync();
                    }
                    catch (winrt::hresult_error const&) { /* 等宿主下一次自然提交。 */ }
                }
                return true;
            }
            failure=FlyoutReadiness::Error;
            command=0;
            // 遮罩可能刚由系统接管或释放，此时按最新状态重新选择隐藏方式。
            if (staged && layer && fadedOverlay!=FlyoutTargets::held(layer,true)) {
                staged=nullptr;
                fadedOverlay=false;
            }
            if (staged) {
                if (!place()) { failure=FlyoutReadiness::Animated; restore(); return false; }
                group=std::move(staged);
            } else {
                group=anim::Storyboard();
                if (!attach(target,false) || (layer && !attach(layer,true))) { restore(); return false; }
            }
            command=value;
            group.Begin();
            group.SkipToFill();
            if (current())return true;
        } catch (...) {}
        restore();
        return false;
    }
    ~FlyoutBrush(){restore();}
};
}
