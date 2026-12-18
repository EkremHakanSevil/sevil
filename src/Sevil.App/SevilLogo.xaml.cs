using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Sevil.App;

public partial class SevilLogo : UserControl
{
    public SevilLogo() => InitializeComponent();

    /// <summary>Düşünürken iki yay çekirdeğin çevresinde döner, çekirdek hafifçe nabız atar.</summary>
    public void Spin(bool on)
    {
        if (!on)
        {
            ArcSpin.BeginAnimation(RotateTransform.AngleProperty, null);
            CorePulse.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            CorePulse.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            return;
        }
        ArcSpin.BeginAnimation(RotateTransform.AngleProperty,
            new DoubleAnimation(0, 360, TimeSpan.FromSeconds(1.2)) { RepeatBehavior = RepeatBehavior.Forever });
        var pulse = new DoubleAnimation(1, 0.8, TimeSpan.FromSeconds(0.6))
        {
            AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
        };
        CorePulse.BeginAnimation(ScaleTransform.ScaleXProperty, pulse);
        CorePulse.BeginAnimation(ScaleTransform.ScaleYProperty, pulse);
    }
}
