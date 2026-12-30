// 2026/12/30 16:49:00  Xy9peng  按原始亮度和描边反算笔画覆盖率，消除手动选色后的反色轮廓。
// 2026/12/30 16:38:00  Xy9peng  区分输入指示器的字心和对比描边，保留系统原图或反转明暗。
// 2026/12/30 16:07:00  Xy9peng  独立匹配输入法和展开箭头，避开搜索，按原图单次合成输入法笔画。
// 2026/12/30 15:49:00  Xy9peng  在输入指示器父层复用原图实时透明度，避免自身采样导致字形未变色。
// 2026/12/30 15:41:00  Xy9peng  输入法位图按实际来源判断，异步核对系统状态字和透明背景，换源立即撤销旧色。
// 2026/12/30 15:28:00  Xy9peng  限定托盘箭头与语言指示器的着色范围，保留应用通知图标、彩色状态和原始系统绑定。
// 2026/12/29 16:42:31  Xy9peng  只在确认有可着色的字形时回报存在系统图标，排除仅承载时钟的外壳。
// 2026/12/29 16:36:12  Xy9peng  只统计真实显示的快捷设置按钮，忽略副屏折叠模板。
// 2026/12/29 16:11:10  Xy9peng  快捷设置的中性图标与文字分别上色，保留第三方图标、警示色和系统绑定。
// 2026/12/24 14:09:53  Xy9peng  系统文字使用独立的可撤销前景动画，保留原始绑定和图标颜色。
#pragma once
#include <windows.h>
#include <vector>
#include <memory>
#include <chrono>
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
#include <winrt/Windows.Storage.Streams.h>
#include <winrt/Windows.UI.Xaml.Media.Imaging.h>
#include <winrt/Windows.UI.Composition.h>
#include <winrt/Windows.Graphics.Effects.h>
#include <windows.graphics.effects.interop.h>
#include <winrt/Windows.UI.Core.h>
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

namespace fx = winrt::Windows::Graphics::Effects;
namespace comp = winrt::Windows::UI::Composition;
namespace abiFx = ABI::Windows::Graphics::Effects;

// 只组装固定的系统效果图。输入始终是合成器画刷，不含屏幕像素或客户端提供的效果。
struct BrushEffect : winrt::implements<BrushEffect, fx::IGraphicsEffect, fx::IGraphicsEffectSource,
                                          abiFx::IGraphicsEffectD2D1Interop> {
    using Value=winrt::Windows::Foundation::IInspectable;
    using Inputs=std::vector<fx::IGraphicsEffectSource>;
    using Values=std::vector<Value>;
    GUID id;
    Inputs inputs;
    Values values;
    winrt::hstring name;
    BrushEffect(GUID const& type,Inputs in,Values properties) :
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

// 输入法的主图标可能是彩色品牌标志。仅在已确认的系统输入区域处理小型单色字形。
class LanguageMask
{
    using Image = xaml::Controls::Image;
    using Preview = xaml::Hosting::ElementCompositionPreview;
    using Sprite = winrt::Windows::UI::Composition::SpriteVisual;
    struct Glyph
    {
        enum Kind { Skip, Flat, Light, Dark } kind{};
        unsigned rim{};
        bool operator==(Glyph const&) const = default;
    };
    struct Layer
    {
        Image image{nullptr};
        xaml::Controls::Grid host{nullptr};
        media::ImageSource source{nullptr};
        Sprite sprite{nullptr};
        winrt::Windows::UI::Composition::Visual original{nullptr};
        int64_t changed{};
        unsigned revision{},attempts{};
        comp::CompositionEffectFactory extract{nullptr};
        Glyph glyph{},compiled{};
        bool retry{};
        bool watching{};

        /// @brief 让旧取样失效，仅撤销自己挂载的蒙版，保留原图和后来接管的其他视觉层。
        /// @param
        void clear() noexcept
        {
            ++revision;
            attempts=0;
            glyph={};
            retry=false;
            source=nullptr;
            // 换源、退出或宿主收回子层时，都先放回原图。XAML 控件、绑定和命中范围从未被替换。
            try { if (original) { original.IsVisible(true); } } catch (...) {}
            original=nullptr;
            try {
                if (sprite && Preview::GetElementChildVisual(host)==sprite)
                    Preview::SetElementChildVisual(host,nullptr);
            } catch (...) {}
            sprite=nullptr;
        }
        ~Layer()
        {
            try { if (watching) image.UnregisterPropertyChangedCallback(Image::SourceProperty(),changed); }
            catch (...) {}
            clear();
        }
    };
    std::vector<std::shared_ptr<Layer>> layers;

    /// @brief 从透明边界判断中性图标的字心与描边，避免把两者合成一条粗笔画。
    /// @param data 系统输入状态图标的预乘 BGRA 缓冲
    /// @param width 像素宽度
    /// @param height 像素高度
    /// @return 彩色和实底图标跳过，其余区分单色、亮字暗边和暗字亮边
    static Glyph classify(winrt::Windows::Storage::Streams::IBuffer const& data,unsigned width,unsigned height)
    {
        if (width<2 || height<2 || width>128 || height>128 || data.Capacity()!=width*height*4) { return {Glyph::Skip}; }
        auto bytes=data.data();
        unsigned count=width*height, ink=0, empty=0;
        unsigned edge[256]{},edgeAlpha=0,coreLight=0,coreAlpha=0;
        for (unsigned n=0;n<count;++n)
        {
            auto p=bytes+4*n;
            if (p[3]<16) { ++empty; continue; }
            if ((std::max)({p[0],p[1],p[2]})-(std::min)({p[0],p[1],p[2]})>20) { return {Glyph::Skip}; }
            if (p[3]>100) { ++ink; }
            // 与透明区域相邻的中性像素按不透明度加权，避免半透明外缘的取整误差。
            if (n<width || n>=count-width || n%width==0 || n%width==width-1 ||
                bytes[4*(n-width)+3]<16 || bytes[4*(n+width)+3]<16 || p[-1]<16 || p[7]<16)
            {
                unsigned value=(255u*p[1]+p[3]/2)/p[3];
                edge[(std::min)(255u,value)]+=p[3];
                edgeAlpha+=p[3];
            }
            else
            {
                coreLight+=p[1];
                coreAlpha+=p[3];
            }
        }
        if (ink<4 || empty<count/4) { return {Glyph::Skip}; }
        if (coreAlpha && edgeAlpha)
        {
            // 笔画端点也可能直接接触透明底，用中位数排除这些字心像素。
            unsigned rim=0,weight=edge[0];
            while (rim<255 && 2*weight<edgeAlpha) { weight+=edge[++rim]; }
            int difference=int(255*coreLight/coreAlpha)-int(rim);
            if (difference>20) { return {Glyph::Light,rim}; }
            if (difference<-20) { return {Glyph::Dark,rim}; }
        }
        return {Glyph::Flat};
    }

    /// @brief 从系统图标提取笔画覆盖率，手动配色不保留反差描边。
    /// @param layer 已通过单色判断的系统图像
    /// @param color 输入法指示器颜色
    /// @param glyph 系统图标的明暗关系
    static void apply(Layer& layer,Color color,Glyph glyph)
    {
        layer.glyph=glyph;
        if (glyph.kind==Glyph::Skip) { return; }
        auto image=layer.image;
        auto host=layer.host;
        if (media::VisualTreeHelper::GetParent(image)!=host || Preview::GetElementChildVisual(image) ||
            Preview::GetElementChildVisual(host)) { return; }
        // SoftwareBitmapSource 的 GetAlphaMask 在图像自身的子层上可能完全透明。
        // 用父容器的独立图层采样原图，采样树中不包含着色层本身。
        auto offset=image.TransformToVisual(host).TransformPoint({0,0});
        auto w=static_cast<float>(image.ActualWidth()), h=static_cast<float>(image.ActualHeight());
        if (!(w>0 && w<=48 && h>0 && h<=48 && offset.X>=-1 && offset.Y>=-1 &&
            offset.X+w<=host.ActualWidth()+1 && offset.Y+h<=host.ActualHeight()+1)) { return; }
        auto visual=Preview::GetElementVisual(image);
        if (!visual.IsVisible()) { return; }
        auto compositor=visual.Compositor();
        if (glyph.kind!=Glyph::Flat)
        {
            // 浅字取 (亮度 - 描边 × 透明度) / (1 - 描边)，深字方向相反。
            // 对预乘通道直接做线性运算，半透明外沿归零，字心与边缘之间仍连续过渡。
            if (!layer.extract || glyph!=layer.compiled)
            {
                bool light=glyph.kind==Glyph::Light;
                float rim=glyph.rim/255.f;
                float k=1.f/((light?1.f:0.f)-rim),bias=-rim*k;
                float rgb=color.R?k:0.f,base=color.R?bias:0.f;
                // 中性图标的绿色通道代表亮度。矩阵使用直通模式处理原始预乘值，同时输出字色和覆盖率。
                float matrix[]={0,0,0,0, rgb,rgb,rgb,k, 0,0,0,0, base,base,base,bias, 0,0,0,0};
                constexpr GUID colorMatrix{0x921f03d6,0x641c,0x47df,{0x85,0x2d,0xb4,0xbb,0x61,0x53,0xae,0x11}};
                using Property=winrt::Windows::Foundation::PropertyValue;
                auto graph=winrt::make<BrushEffect>(colorMatrix,BrushEffect::Inputs{comp::CompositionEffectSourceParameter(L"Glyph")},
                    BrushEffect::Values{Property::CreateSingleArray(matrix),Property::CreateUInt32(2),Property::CreateBoolean(true)});
                layer.extract=compositor.CreateEffectFactory(graph);
                layer.compiled=glyph;
            }
            if (layer.extract.LoadStatus()!=comp::CompositionEffectFactoryLoadStatus::Success) { return; }
        }
        auto surface=compositor.CreateVisualSurface();
        surface.SourceVisual(visual);
        surface.SourceSize({w,h});
        auto input=compositor.CreateSurfaceBrush(surface);
        auto sprite=compositor.CreateSpriteVisual();
        if (glyph.kind==Glyph::Flat)
        {
            auto mask=compositor.CreateMaskBrush();
            mask.Source(compositor.CreateColorBrush(color));
            mask.Mask(input);
            sprite.Brush(mask);
        }
        else
        {
            auto brush=layer.extract.CreateBrush();
            brush.SetSourceParameter(L"Glyph",input);
            sprite.Brush(brush);
        }
        sprite.Size({w,h});
        sprite.Offset({offset.X,offset.Y,0});
        Preview::SetElementChildVisual(host,sprite);
        layer.sprite=sprite;
        // VisualSurface 仍采样源视觉的内容。只隐藏其直接输出，让半透明笔画仅合成一次。
        layer.original=visual;
        visual.IsVisible(false);
    }

    /// @brief SoftwareBitmapSource 没有可直接读取的像素。仅异步取样输入控件一次，不获取屏幕内容。
    /// @param weak 当前蒙版的弱引用，关闭或换色后自动失效
    /// @param image 系统托盘语言区的小图像
    /// @param revision 换源时递增，避免将上一次结果用于新图标
    /// @param color 输入法指示器颜色
    static winrt::fire_and_forget sample(std::weak_ptr<Layer> weak,Image image,unsigned revision,Color color)
    {
        try {
            // Source 的属性回调可能早于当前帧排版。退出本轮回调再取样，连续换源只处理最后一次。
            co_await winrt::resume_foreground(image.Dispatcher(),winrt::Windows::UI::Core::CoreDispatcherPriority::Low);
            {
                auto current=weak.lock();
                if (!current || current->revision!=revision) { co_return; }
            }
            media::Imaging::RenderTargetBitmap bitmap;
            co_await bitmap.RenderAsync(image);
            auto pixels=co_await bitmap.GetPixelsAsync();
            auto layer=weak.lock();
            if (!layer || layer->revision!=revision || image.Source()!=layer->source || !image.XamlRoot()) { co_return; }
            if (!pixels.Length()) { layer->retry=true; co_return; }
            auto glyph=classify(pixels,bitmap.PixelWidth(),bitmap.PixelHeight());
            apply(*layer,color,glyph);
            // 首次编译不阻塞任务栏线程，也不为等待编译重复读取图标。
            for (int i=0;i<6 && glyph.kind!=Glyph::Skip && layer->extract && !layer->sprite &&
                layer->extract.LoadStatus()==comp::CompositionEffectFactoryLoadStatus::Pending;++i)
            {
                layer.reset();
                auto dispatcher=image.Dispatcher();
                co_await winrt::resume_after(std::chrono::milliseconds(16));
                co_await winrt::resume_foreground(dispatcher);
                layer=weak.lock();
                if (!layer || layer->revision!=revision || image.Source()!=layer->source || !image.XamlRoot()) { co_return; }
                apply(*layer,color,glyph);
            }
            layer->retry=glyph.kind!=Glyph::Skip && !layer->sprite;
        } catch (...) {
            if (auto current=weak.lock(); current && current->revision==revision) { current->retry=true; }
        }
    }

    /// @brief 换源时撤销旧层，已检查的 SoftwareBitmapSource 在后续心跳不再取样。
    /// @param item 输入图像与当前层
    /// @param color 输入法指示器颜色
    static void refresh(std::shared_ptr<Layer> const& item,Color color) noexcept
    {
        try {
            auto image=item->image;
            auto source=image.Source();
            if (source!=item->source || (item->sprite && Preview::GetElementChildVisual(item->host)!=item->sprite))
                item->clear();
            if (!source) { return; }
            if (auto bitmap=source.try_as<media::Imaging::WriteableBitmap>())
            {
                auto glyph=classify(bitmap.PixelBuffer(),bitmap.PixelWidth(),bitmap.PixelHeight());
                if (glyph!=item->glyph) { item->clear(); }
                if (glyph.kind==Glyph::Skip || item->sprite) { return; }
                item->source=source;
                apply(*item,color,glyph);
            }
            else if ((!item->source || (item->retry && item->attempts<3)) &&
                     source.try_as<media::Imaging::SoftwareBitmapSource>() &&
                     image.ActualWidth()>0 && image.ActualWidth()<=48 && image.ActualHeight()>0 && image.ActualHeight()<=48 &&
                     !Preview::GetElementChildVisual(image))
            {
                item->source=source;
                item->retry=false;
                ++item->attempts;
                sample(item,image,item->revision,color);
            }
        } catch (...) { item->clear(); }
    }

public:
    void reset() noexcept { layers.clear(); }

    /// @brief 只报告是否已使用所选字色，不报告语言、文本或图像。
    /// @param
    /// @return 输入指示器着色层已挂载时返回真
    bool active() const noexcept
    {
        return std::any_of(layers.begin(),layers.end(),[](auto const& item){return !!item->sprite;});
    }

    /// @brief 复用输入控件，移除失效项，按 Source 变更立即更新状态字。
    /// @param images 经系统输入栏类型核对的图像
    /// @param color 输入法指示器颜色
    void update(std::vector<Image> const& images,Color color)
    {
        std::erase_if(layers,[&](auto const& item)
        {
            return std::find(images.begin(),images.end(),item->image)==images.end() ||
                media::VisualTreeHelper::GetParent(item->image)!=item->host;
        });
        for (auto const& image : images)
        {
            auto it=std::find_if(layers.begin(),layers.end(),[&](auto const& item){return item->image==image;});
            if (it!=layers.end()) { refresh(*it,color); continue; }
            try {
                auto host=media::VisualTreeHelper::GetParent(image).try_as<xaml::Controls::Grid>();
                if (!host || host.Name()!=L"ContainerGrid" || Preview::GetElementChildVisual(host) ||
                    Preview::GetElementChildVisual(image)) { continue; }
                auto item=std::make_shared<Layer>();
                item->host=host;
                item->image=image;
                std::weak_ptr<Layer> weak=item;
                item->changed=image.RegisterPropertyChangedCallback(Image::SourceProperty(),
                    [weak,color](auto const&,auto const&) noexcept {
                        if (auto current=weak.lock()) { refresh(current,color); }
                    });
                item->watching=true;
                layers.push_back(item);
                refresh(item,color);
            } catch (...) {}
        }
    }
};

// 各组分别持有可撤销的动画，避免更换时钟颜色时重建输入法蒙版。
enum class InkTarget { Text, System, Input, Arrow };
class LabelBrush
{
    using Label = xaml::Controls::TextBlock;
    anim::Storyboard group{nullptr};
    media::SolidColorBrush ink{nullptr};
    std::vector<Label> applied;
    unsigned choice = 0;
    ULONGLONG scanned = 0;
    enum class Scope { None, Text, Quick, Glyph, Battery, Notify, Chevron, Input, InputText, InputImage };
    LanguageMask mask;
    std::vector<xaml::Controls::Image> indicators;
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

    /// @brief 仅按控件类型和名称确定范围，不读取文本和辅助功能描述。
    /// @param node 当前可视节点
    /// @param labels 接收当前匹配的标签
    /// @param budget 递归访问余量，按节点递减
    /// @param depth 当前深度
    /// @param scope 祖先节点限定的文字、快捷设置或图标范围
    /// @param target 当前组，仅收集属于该组选项的字形
    void collect(xaml::DependencyObject const& node, std::vector<Label>& labels,
        int& budget, int depth, Scope scope, InkTarget target)
    {
        if (!node || --budget < 0 || depth > 48 || labels.size() >= 96) { return; }
        if (auto element = node.try_as<xaml::FrameworkElement>())
        {
            auto name = element.Name();
            bool icons = target == InkTarget::System || target == InkTarget::Arrow;
            if (name == L"SearchBoxTextBlock" || name == L"SearchButton") { return; }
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
                    if (target != InkTarget::System) { return; }
                    if (element.ActualWidth() < 1 || element.ActualHeight() < 1 ||
                        !element.IsHitTestVisible() || element.Opacity() <= 0) { return; }
                    scope = Scope::Quick;
                }
                else if (name == L"NotifyIconStack" && winrt::get_class_name(element) == L"SystemTray.Stack")
                {
                    if (target != InkTarget::Arrow) { return; }
                    scope = Scope::Notify;
                }
                else if (scope == Scope::Notify || name == L"SystemTrayIcon")
                {
                    auto type = winrt::get_class_name(element);
                    if (type == L"SystemTray.NotifyIconView") { return; }
                    if (type == L"SystemTray.ChevronIconView" && target == InkTarget::Arrow) { scope = Scope::Chevron; }
                }
                else if (scope == Scope::Quick || scope == Scope::Chevron)
                {
                    auto type = winrt::get_class_name(element);
                    if (type == L"SystemTray.TextIconContent") { scope = Scope::Glyph; }
                    else if (scope == Scope::Quick && type == L"SystemTray.BatteryIconContent") { scope = Scope::Battery; }
                    else if (type == L"SystemTray.NotifyIconView" || type == L"SystemTray.ImageIconContent") { return; }
                }
#if defined(CLEARBAR_TEST) || defined(CLEARBAR_FIXTURE)
                if (target == InkTarget::Arrow && name == L"FixtureChevron") { scope = Scope::Chevron; }
                if ((scope == Scope::Quick || scope == Scope::Chevron) && name == L"FixtureGlyph") { scope = Scope::Glyph; }
                if (scope == Scope::Quick && name == L"FixtureBattery") { scope = Scope::Battery; }
#endif
            }
            else if (name == L"NonActivatableStack" && winrt::get_class_name(element) == L"SystemTray.Stack")
            {
                if (target != InkTarget::Input) { return; }
                scope = Scope::Input;
            }
            else if (scope == Scope::Input)
            {
                auto type = winrt::get_class_name(element);
                if (type == L"SystemTray.NotifyIconView" || type == L"SystemTray.ChevronIconView") { return; }
                if (type == L"SystemTray.LanguageTextIconContent" || type == L"SystemTray.TextIconContent")
                    scope = Scope::InputText;
                else if (type == L"SystemTray.LanguageImageIconContent" || type == L"SystemTray.ImageIconContent")
                    scope = Scope::InputImage;
            }
            else if (scope == Scope::InputImage)
            {
                if (auto image = element.try_as<xaml::Controls::Image>())
                {
                    if (indicators.size() < 4 && image.Visibility() == xaml::Visibility::Visible)
                        indicators.push_back(image);
                    return;
                }
            }
            else if (target == InkTarget::Text && (name == L"TimeInnerTextBlock" || name == L"DateInnerTextBlock" ||
                name == L"TimeTextBlock" || name == L"DateTextBlock"))
            {
                scope = Scope::Text;
            }
#ifdef CLEARBAR_TEST
            if (target == InkTarget::Input && name == L"FixtureInput") { scope = Scope::Input; }
            if (target == InkTarget::Input && scope == Scope::Input && name == L"FixtureInputText") { scope = Scope::InputText; }
            if (target == InkTarget::Input && scope == Scope::Input && name == L"FixtureInputImage") { scope = Scope::InputImage; }
#endif
            if (auto label = element.try_as<Label>())
            {
                // 仅取电池图层所在 Grid，外侧的百分比文本不归图标选项控制。
                bool match = icons ?
                    ((scope == Scope::Glyph && name == L"InnerTextBlock") ||
                     (scope == Scope::Battery && name != L"BatteryTextBlock" &&
                      media::VisualTreeHelper::GetParent(label).try_as<xaml::Controls::Grid>())) :
                    target == InkTarget::Input ?
                    ((name == L"LanguageInnerTextBlock" || (scope == Scope::InputText && name == L"InnerTextBlock")) && neutral(label)) :
                    (scope == Scope::Text || name == L"LabelControl" || name == L"BatteryTextBlock");
                if (!match) { return; }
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
            collect(media::VisualTreeHelper::GetChild(node, i), labels, budget, depth + 1, scope, target);
        }
    }
public:
    bool inputActive() const noexcept { return mask.active(); }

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
        mask.reset();
        indicators.clear();
        ink = nullptr;
        applied.clear();
        choice = 0;
        scanned = 0;
        quick = false;
    }

    /// @brief 分组应用前景色，静止时复用原有动画，每五秒核对动态控件。
    /// @param source 当前任务栏的 XAML 宿主
    /// @param mode 0 跟随系统，1 白色，2 黑色
    /// @param target 此组选色对应的系统控件
    void update(Source const& source, unsigned mode, InkTarget target)
    {
        if (!mode)
        {
            if (choice) { reset(); }
            return;
        }
        const Color color = mode == 1 ? Color{255,255,255,255} : Color{255,0,0,0};
        auto now = GetTickCount64();
        if (choice == mode && now - scanned < 5000)
        {
            if (target == InkTarget::Text) { return; }
            if (target == InkTarget::Input)
            {
                if (!indicators.empty()) { mask.update(indicators, color); }
                return;
            }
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
        indicators.clear();
        collect(source.Content(), labels, budget, 0, Scope::None, target);
        if (choice == mode && labels == applied)
        {
            scanned = now;
            if (target == InkTarget::Input) { mask.update(indicators, color); }
            return;
        }
        bool hasQuick = quick;
        auto images = std::move(indicators);
        reset();
        indicators = std::move(images);
        if (target == InkTarget::Input) { mask.update(indicators, color); }
        quick = hasQuick;
        choice = mode;
        scanned = now;
        if (labels.empty()) { return; }
        ink = media::SolidColorBrush(color);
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
    LabelBrush letters, icons, input, arrow;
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
            input.reset();
            arrow.reset();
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
    /// @return 位 0 和 1 保留系统图标状态，位 2 表示已挂载语言蒙版
    unsigned iconStatus() const noexcept { return icons.status() | (input.inputActive()?4u:0u); }

    /// @brief 背景确认后独立应用四组前景，单组失败只恢复本组。
    /// @param source 已核对的任务栏 XAML 宿主
    /// @param selection 系统、白色或黑色
    /// @param systemIcons 系统图标的独立颜色选择
    /// @param inputMode 中、英和语言缩写的独立颜色
    /// @param arrowMode 展开箭头的独立颜色
    void foreground(Source const& source, unsigned selection, unsigned systemIcons = 0,
                    unsigned inputMode = 0, unsigned arrowMode = 0) noexcept
    {
        auto paint = [&](LabelBrush& brush, unsigned value, InkTarget target) {
            try { brush.update(source, value, target); }
            catch (...) { try { brush.reset(); } catch (...) {} }
        };
        paint(letters, selection, InkTarget::Text);
        paint(icons, systemIcons, InkTarget::System);
        paint(input, inputMode, InkTarget::Input);
        paint(arrow, arrowMode, InkTarget::Arrow);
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
