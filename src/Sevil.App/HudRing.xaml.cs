using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Sevil.App;

public enum HudState { Idle, Thinking, Success, Error, Asking }

/// <summary>Dönen camgöbeği halkalar. Durum değişince hız ve renk değişir.</summary>
public partial class HudRing : UserControl
{
    static readonly Color Cyan = Color.FromRgb(0x36, 0xE2, 0xF5);
    static readonly Color Green = Color.FromRgb(0x5C, 0xF2, 0xA6);
    static readonly Color Amber = Color.FromRgb(0xFF, 0xB3, 0x47);
    static readonly Color Violet = Color.FromRgb(0xB8, 0x9C, 0xFF);

    public HudRing()
    {
        InitializeComponent();
        Loaded += (_, _) => { Spin(8); Breathe(); };
    }

    public void SetState(HudState state)
    {
        var (color, seconds) = state switch
        {
            HudState.Thinking => (Cyan, 1.2),
            HudState.Success => (Green, 6.0),
            HudState.Error => (Amber, 10.0),
            HudState.Asking => (Violet, 5.0),
            _ => (Cyan, 8.0),
        };
        foreach (var b in new[] { OuterBrush, ArcBrush })
            b.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(color, TimeSpan.FromMilliseconds(250)));
        CoreEdge.BeginAnimation(GradientStop.ColorProperty, new ColorAnimation(color, TimeSpan.FromMilliseconds(250)));
        Glow.Color = color;
        Spin(seconds);
    }

    void Spin(double seconds)
    {
        var outer = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(seconds)) { RepeatBehavior = RepeatBehavior.Forever };
        var arc = new DoubleAnimation(360, 0, TimeSpan.FromSeconds(seconds * 0.6)) { RepeatBehavior = RepeatBehavior.Forever };
        OuterRot.BeginAnimation(RotateTransform.AngleProperty, outer);
        ArcRot.BeginAnimation(RotateTransform.AngleProperty, arc);
    }

    void Breathe()
    {
        var a = new DoubleAnimation(0.85, 1.15, TimeSpan.FromSeconds(1.4))
        {
            AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
        };
        CoreScale.BeginAnimation(ScaleTransform.ScaleXProperty, a);
        CoreScale.BeginAnimation(ScaleTransform.ScaleYProperty, a);
    }
}
