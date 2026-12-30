namespace Prepper;

public partial class ScreenFrame : ContentView
{
    public ScreenFrame() { InitializeComponent(); }
    public void Describe(string title, string? subtitle) { Heading.Text = title; Subtitle.Text = subtitle; Subtitle.IsVisible = !string.IsNullOrWhiteSpace(subtitle); }
    public VerticalStackLayout Body => Fields;
    public void SetStatus(string? text) { Status.Text = text; Status.IsVisible = !string.IsNullOrWhiteSpace(text); }
    public void SetBusy(bool value) { Progress.IsVisible = Progress.IsRunning = value; Fields.IsEnabled = !value; }
}
