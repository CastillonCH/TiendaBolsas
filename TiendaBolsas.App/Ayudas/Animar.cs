using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace TiendaBolsas.App.Ayudas;

/// <summary>
/// Animaciones reutilizables desde XAML:
/// Entrada (aparece subiendo), Elevar (se levanta al pasar el mouse), Pulso (late al cambiar el texto),
/// Crecer (barras que crecen desde abajo) y Contar (números que suben hasta su valor).
/// </summary>
public static class Animar
{
    private static readonly IEasingFunction Suave = new CubicEase { EasingMode = EasingMode.EaseOut };
    private static readonly IEasingFunction Rebote = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.4 };

    // ===== Entrada =====
    public static readonly DependencyProperty EntradaProperty =
        DependencyProperty.RegisterAttached("Entrada", typeof(bool), typeof(Animar), new PropertyMetadata(false, AlCambiarEntrada));
    public static bool GetEntrada(DependencyObject o) => (bool)o.GetValue(EntradaProperty);
    public static void SetEntrada(DependencyObject o, bool v) => o.SetValue(EntradaProperty, v);

    /// <summary>Retraso en milisegundos (para que varias tarjetas entren una tras otra).</summary>
    public static readonly DependencyProperty RetrasoProperty =
        DependencyProperty.RegisterAttached("Retraso", typeof(int), typeof(Animar), new PropertyMetadata(0));
    public static int GetRetraso(DependencyObject o) => (int)o.GetValue(RetrasoProperty);
    public static void SetRetraso(DependencyObject o, int v) => o.SetValue(RetrasoProperty, v);

    public static void EstablecerEntrada(FrameworkElement e, bool activo) => SetEntrada(e, activo);

    private static void AlCambiarEntrada(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement fe || e.NewValue is not true) return;
        fe.Opacity = 0;
        fe.Loaded += (_, _) => Entrar(fe, GetRetraso(fe));
    }

    /// <summary>Aparece con un desvanecido y un pequeño desplazamiento hacia arriba.</summary>
    public static void Entrar(FrameworkElement fe, int retrasoMs = 0, double desplazamiento = 16)
    {
        var mover = Traslacion(fe);
        var inicio = TimeSpan.FromMilliseconds(retrasoMs);
        fe.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, Ms(320)) { BeginTime = inicio, EasingFunction = Suave });
        mover.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(desplazamiento, 0, Ms(380)) { BeginTime = inicio, EasingFunction = Suave });
    }

    // ===== Elevar =====
    public static readonly DependencyProperty ElevarProperty =
        DependencyProperty.RegisterAttached("Elevar", typeof(bool), typeof(Animar), new PropertyMetadata(false, AlCambiarElevar));
    public static bool GetElevar(DependencyObject o) => (bool)o.GetValue(ElevarProperty);
    public static void SetElevar(DependencyObject o, bool v) => o.SetValue(ElevarProperty, v);

    private static void AlCambiarElevar(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement fe || e.NewValue is not true) return;
        fe.MouseEnter += (_, _) => Traslacion(fe).BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-4, Ms(160)) { EasingFunction = Suave });
        fe.MouseLeave += (_, _) => Traslacion(fe).BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, Ms(200)) { EasingFunction = Suave });
    }

    // ===== Pulso =====
    public static readonly DependencyProperty PulsoProperty =
        DependencyProperty.RegisterAttached("Pulso", typeof(bool), typeof(Animar), new PropertyMetadata(false, AlCambiarPulso));
    public static bool GetPulso(DependencyObject o) => (bool)o.GetValue(PulsoProperty);
    public static void SetPulso(DependencyObject o, bool v) => o.SetValue(PulsoProperty, v);

    private static void AlCambiarPulso(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBlock tb || e.NewValue is not true) return;
        DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(TextBlock))
            .AddValueChanged(tb, (_, _) => Latir(tb));
    }

    public static void Latir(FrameworkElement fe)
    {
        if (!fe.IsLoaded) return;
        var escala = Escala(fe);
        var anim = new DoubleAnimationUsingKeyFrames { Duration = Ms(320) };
        anim.KeyFrames.Add(new EasingDoubleKeyFrame(1.12, KeyTime.FromTimeSpan(Ts(110)), Suave));
        anim.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(Ts(320)), Suave));
        escala.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
        escala.BeginAnimation(ScaleTransform.ScaleYProperty, anim);
    }

    // ===== Crecer (barras) =====
    public static readonly DependencyProperty CrecerProperty =
        DependencyProperty.RegisterAttached("Crecer", typeof(bool), typeof(Animar), new PropertyMetadata(false, AlCambiarCrecer));
    public static bool GetCrecer(DependencyObject o) => (bool)o.GetValue(CrecerProperty);
    public static void SetCrecer(DependencyObject o, bool v) => o.SetValue(CrecerProperty, v);

    private static void AlCambiarCrecer(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement fe || e.NewValue is not true) return;
        fe.RenderTransformOrigin = new Point(0.5, 1);
        fe.Loaded += (_, _) =>
        {
            var escala = new ScaleTransform(1, 0);
            fe.RenderTransform = escala;
            escala.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0, 1, Ms(650))
            {
                BeginTime = TimeSpan.FromMilliseconds(GetRetraso(fe)), EasingFunction = Rebote
            });
        };
    }

    // ===== Contar =====
    /// <summary>Valor numérico que se muestra contando desde el valor anterior (o desde 0).</summary>
    public static readonly DependencyProperty ContarProperty =
        DependencyProperty.RegisterAttached("Contar", typeof(object), typeof(Animar), new PropertyMetadata(null, AlCambiarContar));
    public static object? GetContar(DependencyObject o) => o.GetValue(ContarProperty);
    public static void SetContar(DependencyObject o, object? v) => o.SetValue(ContarProperty, v);

    /// <summary>Formato del número, por ejemplo "S/ {0:N2}".</summary>
    public static readonly DependencyProperty FormatoProperty =
        DependencyProperty.RegisterAttached("Formato", typeof(string), typeof(Animar), new PropertyMetadata("{0:N2}"));
    public static string GetFormato(DependencyObject o) => (string)o.GetValue(FormatoProperty);
    public static void SetFormato(DependencyObject o, string v) => o.SetValue(FormatoProperty, v);

    private static readonly DependencyProperty MostradoProperty =
        DependencyProperty.RegisterAttached("Mostrado", typeof(double), typeof(Animar), new PropertyMetadata(0d, AlCambiarMostrado));

    private static void AlCambiarContar(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBlock tb || e.NewValue is null) return;
        var hasta = Convert.ToDouble(e.NewValue, System.Globalization.CultureInfo.InvariantCulture);
        var desde = (double)tb.GetValue(MostradoProperty);
        Escribir(tb, desde);
        if (Math.Abs(desde - hasta) < 0.005) { Escribir(tb, hasta); return; }
        tb.BeginAnimation(MostradoProperty, new DoubleAnimation(desde, hasta, Ms(900)) { EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut } });
    }

    private static void AlCambiarMostrado(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TextBlock tb) Escribir(tb, (double)e.NewValue);
    }

    private static void Escribir(TextBlock tb, double valor) =>
        tb.Text = string.Format(System.Globalization.CultureInfo.CurrentCulture, GetFormato(tb), (decimal)Math.Round(valor, 2));

    // ===== Utilidades =====
    /// <summary>Animación de la página que se abre (usada al navegar).</summary>
    public static void TransicionPagina(FrameworkElement fe) => Entrar(fe, 0, 22);

    /// <summary>Aparición con rebote (círculo de venta exitosa, insignias).</summary>
    public static void Aparecer(FrameworkElement fe, int retrasoMs = 0)
    {
        var escala = Escala(fe);
        var inicio = TimeSpan.FromMilliseconds(retrasoMs);
        var anim = new DoubleAnimation(0.4, 1, Ms(520)) { BeginTime = inicio, EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.6 } };
        escala.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
        escala.BeginAnimation(ScaleTransform.ScaleYProperty, anim);
        fe.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, Ms(260)) { BeginTime = inicio });
    }

    private static TranslateTransform Traslacion(FrameworkElement fe)
    {
        switch (fe.RenderTransform)
        {
            case TranslateTransform t when !t.IsFrozen:
                return t;
            case TransformGroup g when !g.IsFrozen:
                var existente = g.Children.OfType<TranslateTransform>().FirstOrDefault();
                if (existente is not null) return existente;
                var nueva = new TranslateTransform();
                g.Children.Add(nueva);
                return nueva;
            case ScaleTransform s when !s.IsFrozen:
                var grupo = new TransformGroup();
                grupo.Children.Add(s);
                var t2 = new TranslateTransform();
                grupo.Children.Add(t2);
                fe.RenderTransform = grupo;
                return t2;
            default:
                var t3 = new TranslateTransform();
                fe.RenderTransform = t3;
                return t3;
        }
    }

    private static ScaleTransform Escala(FrameworkElement fe)
    {
        fe.RenderTransformOrigin = new Point(0.5, 0.5);
        switch (fe.RenderTransform)
        {
            case ScaleTransform s when !s.IsFrozen:
                return s;
            case TransformGroup g when !g.IsFrozen:
                var existente = g.Children.OfType<ScaleTransform>().FirstOrDefault();
                if (existente is not null) return existente;
                var nueva = new ScaleTransform();
                g.Children.Insert(0, nueva);
                return nueva;
            case TranslateTransform t when !t.IsFrozen:
                var grupo = new TransformGroup();
                var s2 = new ScaleTransform();
                grupo.Children.Add(s2);
                grupo.Children.Add(t);
                fe.RenderTransform = grupo;
                return s2;
            default:
                var s3 = new ScaleTransform();
                fe.RenderTransform = s3;
                return s3;
        }
    }

    private static Duration Ms(int ms) => new(TimeSpan.FromMilliseconds(ms));
    private static TimeSpan Ts(int ms) => TimeSpan.FromMilliseconds(ms);
}
