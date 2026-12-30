using Microsoft.Extensions.DependencyInjection;
namespace Prepper;
public partial class App : Application
{
    private readonly NativeAppNavigator navigation;
    public App(IServiceProvider services)
    {
        InitializeComponent();
        navigation = services.GetRequiredService<NativeAppNavigator>();
    }
    protected override Window CreateWindow(IActivationState? activationState) => navigation.CreateWindow();
}
