using System.Globalization;
using PrepperApiModels;
namespace Prepper;

internal sealed class NativeNutritionPage : NativeScreen
{
    private bool started; private readonly Product? product; private readonly string? package; private readonly Func<Nutrition, Task> saved; private Nutrition? scan;
    private readonly Entry size = NativeControls.Input("e.g. 30 g"), calories = NativeControls.Input("kcal per serving", keyboard: Keyboard.Numeric), servings = NativeControls.Input("Leave blank when unknown", keyboard: Keyboard.Numeric);
    public NativeNutritionPage(NativeAppNavigator app, Product? product, string? package, Func<Nutrition, Task> saved) : base(app, "Scan nutrition label", "Take a clear picture, then check the values against the label.")
    {
        this.product = product; this.package = package; this.saved = saved; Body.Add(Button("Photograph nutrition label", Scan)); Field("Serving size", size); Field("Calories per serving (kcal)", calories); Field("Servings per item (when known)", servings); Body.Add(Button("Save calorie information", Save));
    }
    protected override Task LoadAsync() { if (started) return Task.CompletedTask; started = true; return Scan(); }
    private async Task Scan() { if (await App.Device.PhotographNutritionAsync() is not { } photo) return; var result = await App.Session.Api.IdentifyNutritionAsync(photo); EnsureCurrent(); scan = result.ToNutrition(package); size.Text = scan.ServingSize; calories.Text = scan.CaloriesPerServing?.ToString(CultureInfo.CurrentCulture); servings.Text = scan.ServingsPerItem?.ToString(CultureInfo.CurrentCulture); Status("Review calories and servings before saving."); }
    private async Task Save()
    {
        if (scan is null) throw new InvalidOperationException("Photograph the nutrition label first."); double? kcal = Read(calories.Text), count = Read(servings.Text); var value = NutritionServing.Enrich(scan with { ServingSize = NativeControls.Clean(size.Text), CaloriesPerServing = kcal, ServingsPerItem = count, EnergyKcal = scan.Basis == "serving" ? kcal : scan.EnergyKcal }, package);
        if (value.CaloriesPerServing is not >= 0 || !double.IsFinite(value.CaloriesPerServing.Value) || count is { } n && (!double.IsFinite(n) || n <= 0)) throw new InvalidOperationException("Enter valid calories per serving and a positive servings count when known.");
        if (product?.Id is { } id) { await App.Session.Api.SaveNutritionAsync(id, value); EnsureCurrent(); await App.Session.LoadLocalAsync(); }
        await saved(value); await Navigation.PopAsync();
    }
    private static double? Read(string? text) { if (string.IsNullOrWhiteSpace(text)) return null; if (!double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out var number) || !double.IsFinite(number)) throw new InvalidOperationException("Enter valid nutrition numbers."); return number; }
}

