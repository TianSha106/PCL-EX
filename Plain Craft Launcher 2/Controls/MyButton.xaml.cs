using System.Windows;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using PCL.Core.App;

namespace PCL;

[ContentProperty("Inlines")]
public partial class MyButton
{
    public delegate void ClickEventHandler(object sender, MouseButtonEventArgs e); // 自定义事件

    public enum ColorState
    {
        Normal = 0,
        Highlight = 1,
        Red = 2
    }

    // 自定义事件
    private const int animationColorIn = 100;
    private const int animationColorOut = 200;

    public static readonly DependencyProperty TextProperty = DependencyProperty.Register("Text", typeof(string),
        typeof(MyButton), new PropertyMetadata((sender, e) =>
        {
            if (sender is not null) ((MyButton)sender).LabText.Text = (string)e.NewValue;
        }));

    // 属性穿透
    public new static readonly DependencyProperty PaddingProperty = DependencyProperty.Register("Padding",
        typeof(Thickness), typeof(MyButton), new PropertyMetadata((sender, e) =>
        {
            if (sender is not null) ((MyButton)sender).PanFore.Padding = (Thickness)e.NewValue;
        }));
    
    private ColorState _ColorType = ColorState.Normal; // 配色方案

    // 鼠标点击判定（务必放在点击事件之后，以使得 Button_MouseUp 先于 Button_MouseLeave 执行）
    

    // 自定义属性
    public int Uuid = ModBase.GetUuid();

    public MyButton()
    {
        InitializeComponent();

        MouseEnter += RefreshColor;
        MouseLeave += RefreshColor;
        Loaded += RefreshColor;
        Loaded += (_, _) => ApplyAppearance();
        IsEnabledChanged += (_, _) => RefreshColor();
        MouseLeftButtonUp += Button_MouseUp;
        MouseLeftButtonDown += Button_MouseDown;
        MouseEnter += (_, _) => Button_MouseEnter();
        MouseLeftButtonUp += (_, _) => Button_MouseUp();
        MouseLeave += (_, _) => Button_MouseLeave();
    }

    #region 按钮外观（默认 / 玻璃 / 毛玻璃）

    private static ButtonAppearance CurrentAppearance
    {
        get
        {
            try
            {
                return Config.Preference.ButtonAppearance;
            }
            catch
            {
                return ButtonAppearance.Default;
            }
        }
    }

    private static bool IsFlatAppearance => CurrentAppearance is ButtonAppearance.Glass or ButtonAppearance.Frosted;

    private static ModBase.MyColor BaseBackgroundColor => CurrentAppearance switch
    {
        ButtonAppearance.Glass => new ModBase.MyColor(0x33, 0x5A, 0x8D, 0xEE),
        ButtonAppearance.Frosted => new ModBase.MyColor(0xE6, 0xF7, 0xF9, 0xFC),
        _ => new ModBase.MyColor(ThemeManager.AppResources["ColorBrushHalfWhite"])
    };

    private static ModBase.MyColor BaseBorderColor => CurrentAppearance switch
    {
        ButtonAppearance.Glass => new ModBase.MyColor(0x66, 0x5A, 0x8D, 0xEE),
        ButtonAppearance.Frosted => new ModBase.MyColor(0x99, 0x5A, 0x8D, 0xEE),
        _ => new ModBase.MyColor(ThemeManager.AppResources["ColorBrush1"])
    };

    private static ModBase.MyColor HoverBackgroundColor => CurrentAppearance switch
    {
        ButtonAppearance.Glass => new ModBase.MyColor(0x66, 0x5A, 0x8D, 0xEE),
        ButtonAppearance.Frosted => new ModBase.MyColor(0xF2, 0x5A, 0x8D, 0xEE),
        _ => ThemeManager.AppResources["ColorBrush7"] is { } hoverResource
            ? new ModBase.MyColor(hoverResource)
            : new ModBase.MyColor((Color)ColorConverter.ConvertFromString("#FFFFFF"))
    };

    /// <summary>
    ///     按当前设置应用按钮外观。
    /// </summary>
    public void ApplyAppearance()
    {
        try
        {
            ModAnimation.AniStop("MyButton Background " + Uuid);
            if (IsFlatAppearance)
            {
                PanBack.Background = Brushes.Transparent;
                PanFore.Background = new SolidColorBrush(BaseBackgroundColor);
                PanFore.BorderBrush = new SolidColorBrush(BaseBorderColor);
                PanFore.CornerRadius = new CornerRadius(8);
            }
            else
            {
                PanBack.SetResourceReference(BackgroundProperty, "ColorBrushSemiTransparent");
                PanFore.SetResourceReference(BackgroundProperty, "ColorBrushHalfWhite");
                PanFore.SetResourceReference(BorderBrushProperty, GetBorderBrushResourceKey());
                PanFore.CornerRadius = new CornerRadius(3);
            }
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "应用按钮外观失败");
        }
    }

    /// <summary>
    ///     外观设置变化后刷新所有已存在的按钮。
    /// </summary>
    public static void RefreshAllAppearance()
    {
        var root = ModMain.frmMain;
        if (root is null)
            return;

        void Walk(DependencyObject node)
        {
            try
            {
                if (node is MyButton button)
                    button.ApplyAppearance();
                if (node is MyCard card)
                    card.ApplyAppearance();
                if (node is not (Visual or System.Windows.Media.Media3D.Visual3D))
                    return;
                var count = VisualTreeHelper.GetChildrenCount(node);
                for (var i = 0; i < count; i++)
                    Walk(VisualTreeHelper.GetChild(node, i));
            }
            catch
            {
                // 忽略无法遍历的节点，避免整棵树中断
            }
        }

        try
        {
            Walk(root);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "刷新按钮外观失败");
        }
    }

    #endregion

    public InlineCollection Inlines => LabText.Inlines;

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    } // 显示文本

    public Thickness TextPadding
    {
        get => LabText.Padding;
        set => LabText.Padding = value;
    }

    public ColorState ColorType
    {
        get => _ColorType;
        set
        {
            _ColorType = value;
            RefreshColor();
        }
    }

    public new Thickness Padding
    {
        get => PanFore.Padding;
        set => PanFore.Padding = value;
    }

    public Transform RealRenderTransform
    {
        get => PanFore.RenderTransform;
        set => PanFore.RenderTransform = value;
    }

    // 声明
    public event ClickEventHandler? Click;

    private string GetBorderBrushResourceKey()
    {
        return ColorType switch
        {
            ColorState.Normal => IsMouseOver ? "ColorBrush3" : "ColorBrush1",
            ColorState.Highlight => IsMouseOver ? "ColorBrush3" : "ColorBrush2",
            ColorState.Red => IsMouseOver ? "ColorBrushRedLight" : "ColorBrushRedDark",
            _ => "ColorBrush1"
        };
    }

    private void StartBorderBrushAnimation(string resourceKey, int duration)
    {
        ModAnimation.AniStart(
            new[]
            {
                ModAnimation.AaColor(PanFore, BorderBrushProperty, resourceKey, duration)
            }, "MyButton Color " + Uuid);
    }

    private void RefreshColor(object obj = null, object e = null)
    {
        try
        {
            if (IsFlatAppearance && IsEnabled)
            {
                // 玻璃 / 毛玻璃使用固定色调描边，不参与默认的灰阶描边动画
                ModAnimation.AniStop("MyButton Color " + Uuid);
                PanFore.BorderBrush = new SolidColorBrush(BaseBorderColor);
                return;
            }

            if (ControlVisualHelpers.ShouldAnimate(this)) // 防止默认属性变更触发动画
            {
                if (IsEnabled)
                    StartBorderBrushAnimation(GetBorderBrushResourceKey(), IsMouseOver ? animationColorIn : animationColorOut);
                else
                    // 不可用（Gray 4）
                    ModAnimation.AniStart(
                        new[]
                        {
                            ModAnimation.AaColor(PanFore, BorderBrushProperty,
                                ThemeManager.colorGray4 - PanFore.BorderBrush, animationColorOut)
                        }, "MyButton Color " + Uuid);
            }
            else
            {
                ModAnimation.AniStop("MyButton Color " + Uuid);
                if (IsEnabled)
                    PanFore.SetResourceReference(BorderBrushProperty, GetBorderBrushResourceKey());
                else
                    PanFore.BorderBrush = ThemeManager.colorGray4;
            }
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "刷新按钮颜色出错");
        }
    }

    // 实现自定义事件
    private bool isMouseDown = false;
    private void Button_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!isMouseDown)
            return;
        ModBase.Log("[Control] 按下按钮：" + Text);
        Click?.Invoke(sender, e);
        ModMain.RaiseCustomEvent(this);
    }

    private void Button_MouseDown(object sender, MouseButtonEventArgs e)
    {
        isMouseDown = true;
        Focus();
        ModAnimation.AniStart(
            new[]
            {
                ModAnimation.AaScaleTransform(PanFore, 0.955d - ((ScaleTransform)PanFore.RenderTransform).ScaleX, 80,
                    ease: new ModAnimation.AniEaseOutFluent(ModAnimation.AniEasePower.ExtraStrong)),
                ModAnimation.AaScaleTransform(PanFore, -0.01d, 700, ease: new ModAnimation.AniEaseOutFluent())
            }, "MyButton Scale " + Uuid);
    }

    private void Button_MouseEnter()
    {
        if (IsFlatAppearance)
        {
            ModAnimation.AniStart(
                ModAnimation.AaColor(PanFore, BackgroundProperty, HoverBackgroundColor - PanFore.Background,
                    animationColorIn), "MyButton Background " + Uuid);
            return;
        }

        ModAnimation.AniStart(
            ModAnimation.AaColor(PanFore, BackgroundProperty,
                _ColorType == ColorState.Red ? "ColorBrushRedBack" : "ColorBrush7", animationColorIn),
            "MyButton Background " + Uuid);
    }

    private void Button_MouseUp()
    {
        if (!isMouseDown)
            return;
        isMouseDown = false;
        ModAnimation.AniStart(
            new[]
            {
                ModAnimation.AaScaleTransform(PanFore, 1d - ((ScaleTransform)PanFore.RenderTransform).ScaleX, 300, 10,
                    new ModAnimation.AniEaseOutFluent())
            }, "MyButton Scale " + Uuid);
    }

    private void Button_MouseLeave()
    {
        if (IsFlatAppearance)
            ModAnimation.AniStart(
                ModAnimation.AaColor(PanFore, BackgroundProperty, BaseBackgroundColor - PanFore.Background,
                    animationColorOut), "MyButton Background " + Uuid);
        else
            ModAnimation.AniStart(
                ModAnimation.AaColor(PanFore, BackgroundProperty, "ColorBrushHalfWhite", animationColorOut),
                "MyButton Background " + Uuid);

        if (!isMouseDown)
            return;
        isMouseDown = false;
        ModAnimation.AniStart(
            ModAnimation.AaScaleTransform(PanFore, 1d - ((ScaleTransform)PanFore.RenderTransform).ScaleX, 800,
                ease: new ModAnimation.AniEaseOutFluent(ModAnimation.AniEasePower.Strong)), "MyButton Scale " + Uuid);
    }
}
