using GalgameManager.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace GalgameManager.Views.Dialog;

public sealed partial class ExportSettingsDialog : ContentDialog
{
    public ExportSettings Result { get; private set; }

    public ExportSettingsDialog(ExportSettings settings)
    {
        InitializeComponent();
        XamlRoot = App.MainWindow!.Content.XamlRoot;
        Result = settings.Clone();

        GamesCheckBox.IsChecked = settings.ExportGames;
        GalgameSourcesCheckBox.IsChecked = settings.ExportGalgameSources;
        CategoriesCheckBox.IsChecked = settings.ExportCategories;
        StaffCheckBox.IsChecked = settings.ExportStaff;
        PageSettingsCheckBox.IsChecked = settings.ExportPageSettings;
        GameCoverImagesCheckBox.IsChecked = settings.ExportGameCoverImages;
        GameBannerImagesCheckBox.IsChecked = settings.ExportGameBannerImages;
        CharacterImagesCheckBox.IsChecked = settings.ExportCharacterImages;
        StaffImagesCheckBox.IsChecked = settings.ExportStaffImages;
        GalgameSourceImagesCheckBox.IsChecked = settings.ExportGalgameSourceImages;
        CategoryImagesCheckBox.IsChecked = settings.ExportCategoryImages;
        CustomBackgroundImageCheckBox.IsChecked = settings.ExportCustomBackgroundImage;

        UpdateDependentOptions();
    }

    private void OnSelectionChanged(object sender, RoutedEventArgs e) => UpdateDependentOptions();

    private void UpdateDependentOptions()
    {
        bool exportGames = GamesCheckBox.IsChecked == true;
        bool exportSources = GalgameSourcesCheckBox.IsChecked == true;
        bool exportCategories = CategoriesCheckBox.IsChecked == true;
        bool exportStaff = StaffCheckBox.IsChecked == true;
        bool exportPageSettings = PageSettingsCheckBox.IsChecked == true;

        GameCoverImagesCheckBox.IsEnabled = exportGames;
        GameBannerImagesCheckBox.IsEnabled = exportGames;
        CharacterImagesCheckBox.IsEnabled = exportGames;
        StaffImagesCheckBox.IsEnabled = exportStaff;
        GalgameSourceImagesCheckBox.IsEnabled = exportSources;
        CategoryImagesCheckBox.IsEnabled = exportCategories;
        CustomBackgroundImageCheckBox.IsEnabled = exportPageSettings;

        bool hasData = exportGames || exportSources || exportCategories || exportStaff || exportPageSettings;
        IsPrimaryButtonEnabled = hasData;
        NoDataHintTextBlock.Visibility = hasData ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        if (IsPrimaryButtonEnabled is false)
        {
            args.Cancel = true;
            return;
        }

        Result = new ExportSettings
        {
            ExportGames = GamesCheckBox.IsChecked == true,
            ExportGalgameSources = GalgameSourcesCheckBox.IsChecked == true,
            ExportCategories = CategoriesCheckBox.IsChecked == true,
            ExportStaff = StaffCheckBox.IsChecked == true,
            ExportPageSettings = PageSettingsCheckBox.IsChecked == true,
            ExportGameCoverImages = GameCoverImagesCheckBox.IsChecked == true,
            ExportGameBannerImages = GameBannerImagesCheckBox.IsChecked == true,
            ExportCharacterImages = CharacterImagesCheckBox.IsChecked == true,
            ExportStaffImages = StaffImagesCheckBox.IsChecked == true,
            ExportGalgameSourceImages = GalgameSourceImagesCheckBox.IsChecked == true,
            ExportCategoryImages = CategoryImagesCheckBox.IsChecked == true,
            ExportCustomBackgroundImage = CustomBackgroundImageCheckBox.IsChecked == true,
        };
    }
}
