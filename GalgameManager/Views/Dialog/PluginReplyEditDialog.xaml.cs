using GalgameManager.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace GalgameManager.Views.Dialog;

public sealed partial class PluginReplyEditDialog : ContentDialog
{
    public string? EditedBody { get; private set; }

    public PluginReplyEditDialog(string initialBody)
    {
        InitializeComponent();
        RequestedTheme = App.MainWindow?.Content is FrameworkElement element ? element.RequestedTheme : RequestedTheme;
        XamlRoot = App.MainWindow!.Content!.XamlRoot;

        Title = "PluginReplyEditDialog_Title".GetLocalized();
        PrimaryButtonText = "PluginTopicDialog_Save".GetLocalized();
        CloseButtonText = "Cancel".GetLocalized();
        BodyTextBox.Text = initialBody;
        IsPrimaryButtonEnabled = !string.IsNullOrWhiteSpace(initialBody);
        PrimaryButtonClick += (_, args) =>
        {
            var text = BodyTextBox.Text.Trim();
            if (string.IsNullOrEmpty(text))
            {
                args.Cancel = true;
                return;
            }
            EditedBody = text;
        };
    }

    private void BodyTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        IsPrimaryButtonEnabled = !string.IsNullOrWhiteSpace(BodyTextBox.Text);
    }
}
