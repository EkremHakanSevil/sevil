using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Sevil.App;

public partial class SevilLogo : UserControl
{
    public SevilLogo() => InitializeComponent();

    /// <summary>Düşünürken yaylar döner, dış halka ters yönde yavaşça döner.</summary>
    public void Spin(bool on)
    {
        if (!on)
        {
            ArcSpin.BeginAnimation(RotateTransform.AngleProperty, null);
            OuterSpin.BeginAnimation(RotateTransform.AngleProperty, null);
            return;
        }
        ArcSpin.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(1.1)) { RepeatBehavior = RepeatBehavior.Forever });
        OuterSpin.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, -360, TimeSpan.FromSeconds(6)) { RepeatBehavior = RepeatBehavior.Forever });
    }
}
