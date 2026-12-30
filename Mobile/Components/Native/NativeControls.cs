using System.Globalization;
using Microsoft.Maui.Controls.Shapes;
namespace Prepper;

internal static class NativeControls
{
    public static string RoleTitle(string role) => role switch { "fullControl" => "Full Control", "readOnly" => "Read Only", "stashConsumer" => "Stash Consumer", _ => role };
    public static string RoleValue(Picker role) => role.SelectedIndex switch { 0 => "fullControl", 1 => "readOnly", _ => "stashConsumer" };
    internal static readonly Color Ink = Color.FromArgb("#003326");
    public static Label Text(string text, bool heading = false) => new() { Text = text, FontSize = heading ? 19 : 15, FontAttributes = heading ? FontAttributes.Bold : FontAttributes.None, TextColor = Ink, LineBreakMode = LineBreakMode.WordWrap };
    public static Entry Input(string placeholder, string? value = null, Keyboard? keyboard = null) => new() { Placeholder = placeholder, Text = value, Keyboard = keyboard ?? Keyboard.Default, TextColor = Ink, MinimumHeightRequest = 48 };
    public static Picker Choice(string label, IEnumerable<string> choices, string? selected = null)
    {
        var values = choices.ToList();
        return new Picker { Title = label, ItemsSource = values, SelectedIndex = Math.Max(-1, values.IndexOf(selected ?? "")), TextColor = Ink, MinimumHeightRequest = 48 };
    }
    public static VerticalStackLayout Field(string label, View control)
    {
        if (control.Parent is Layout previous) previous.Remove(control);
        return new() { Spacing = 4, Children = { Text(label), control } };
    }
    public static Border Card(params View[] children) => new() { BackgroundColor = Colors.White, Stroke = Color.FromArgb("#D4E9DC"), StrokeShape = new RoundRectangle { CornerRadius = 14 }, Padding = 16, Content = new VerticalStackLayout { Spacing = 12, Children = { } }.With(children) };
    private static VerticalStackLayout With(this VerticalStackLayout stack, View[] children) { foreach (var child in children) stack.Add(child); return stack; }
    public static View Notice(string text) => Card(Text(text));
    public static View Check(string label, bool selected, Action<bool> changed)
    {
        var check = new CheckBox { IsChecked = selected, Color = Ink };
        check.CheckedChanged += (_, e) => changed(e.Value);
        var grid = new Grid { ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star) }, ColumnSpacing = 8 };
        grid.Add(check); var caption = Text(label); caption.VerticalOptions = LayoutOptions.Center; grid.Add(caption, 1); return grid;
    }
    public static bool Quantity(string? text, out decimal quantity) => decimal.TryParse(text, NumberStyles.Number, CultureInfo.CurrentCulture, out quantity) && quantity > 0;
    public static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    public static DateOnly? Date(Entry entry)
    {
        if (Clean(entry.Text) is not { } value) return null;
        if (!DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) throw new InvalidOperationException("Enter dates as YYYY-MM-DD, or leave them blank.");
        return date;
    }
}


