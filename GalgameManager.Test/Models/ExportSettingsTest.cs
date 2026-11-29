using GalgameManager.Models;

namespace GalgameManager.Test.Models;

[TestFixture]
public class ExportSettingsTest
{
    // 验证旧版本升级后默认导出全部内容，避免新增设置导致备份悄悄缺项
    [Test]
    public void Default_EnablesAllDataAndImages()
    {
        ExportSettings settings = new();

        Assert.Multiple(() =>
        {
            Assert.That(settings.ExportGames, Is.True);
            Assert.That(settings.ExportGalgameSources, Is.True);
            Assert.That(settings.ExportCategories, Is.True);
            Assert.That(settings.ExportStaff, Is.True);
            Assert.That(settings.ExportPageSettings, Is.True);
            Assert.That(settings.ExportGameCoverImages, Is.True);
            Assert.That(settings.ExportGameBannerImages, Is.True);
            Assert.That(settings.ExportCharacterImages, Is.True);
            Assert.That(settings.ExportStaffImages, Is.True);
            Assert.That(settings.ExportGalgameSourceImages, Is.True);
            Assert.That(settings.ExportCategoryImages, Is.True);
            Assert.That(settings.ExportCustomBackgroundImage, Is.True);
            Assert.That(settings.HasExportableData, Is.True);
        });
    }

    // 验证对话框取消时不会污染原设置
    [Test]
    public void Clone_CanBeModifiedIndependently()
    {
        ExportSettings original = new();
        ExportSettings clone = original.Clone();

        clone.ExportGames = false;
        clone.ExportGameBannerImages = false;

        Assert.Multiple(() =>
        {
            Assert.That(original.ExportGames, Is.True);
            Assert.That(original.ExportGameBannerImages, Is.True);
            Assert.That(clone.ExportGames, Is.False);
            Assert.That(clone.ExportGameBannerImages, Is.False);
        });
    }

    // 仅选择图片不属于可导出的数据，避免生成只含空数据状态的备份包
    [Test]
    public void HasExportableData_ImagesOnly_ReturnsFalse()
    {
        ExportSettings settings = new()
        {
            ExportGames = false,
            ExportGalgameSources = false,
            ExportCategories = false,
            ExportStaff = false,
            ExportPageSettings = false,
        };

        Assert.That(settings.HasExportableData, Is.False);
    }

    // 验证导出状态只为实际包含的数据设置导入标记，未包含的数据类型直接视为已处理
    [Test]
    public void SetToExport_UsesSelectedDataForImportFlags()
    {
        LocalSettingStatus status = new();
        ExportSettings settings = new()
        {
            ExportGames = true,
            ExportGalgameSources = false,
            ExportCategories = true,
            ExportStaff = false,
            ExportPageSettings = true,
        };

        status.SetToExport(settings);

        Assert.Multiple(() =>
        {
            Assert.That(status.ImportGalgame, Is.False);
            Assert.That(status.ImportGalgameSource, Is.True);
            Assert.That(status.ImportCategory, Is.False);
            Assert.That(status.ImportStaff, Is.True);
            Assert.That(status.ImportPageSettings, Is.False);
        });
    }
}
