using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace TableManager.WPF;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        // Forzar el renderizado por software para probar la compatibilidad gráfica con CrossOver
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        base.OnStartup(e);
    }
}