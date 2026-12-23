using System.IO.Compression;
using Windows.Storage;
using GalgameManager.Contracts.Services;
using GalgameManager.Core.Contracts.Services;
using GalgameManager.Enums;
using GalgameManager.Helpers;

namespace GalgameManager.Models.BgTasks;

public class ExportTask (string targetPath) : BgTaskBase
{
    public string TargetPath = targetPath; // 导出zip文件的文件夹路径
    private readonly ILocalSettingsService _settingService = App.GetService<ILocalSettingsService>();
    private readonly IGalgameCollectionService _gameService = App.GetService<IGalgameCollectionService>();
    private readonly IGalgameSourceCollectionService _sourceService = App.GetService<IGalgameSourceCollectionService>();
    private readonly ICategoryService _categoryService = App.GetService<ICategoryService>();
    private readonly IStaffService _staffService = App.GetService<IStaffService>();
    private readonly IFileService _fileService = App.GetService<IFileService>();
    private readonly string _fileName = CreateFileName(DateTime.Now);
    
    protected override Task RecoverFromJsonInternal() => Task.CompletedTask;
    
    protected async override Task RunInternal()
    {
        if (!Utils.IsPathWritable(TargetPath))
            throw new UnauthorizedAccessException("ExportTask_PathNotWritable".GetLocalized(TargetPath));
        if (File.Exists(OutputFilePath))
            throw new InvalidOperationException("ExportTask_FileExist".GetLocalized(OutputFilePath));
        try
        {
            await (await _settingService.GetTmpExportFolder()).DeleteAsync(); // 防止某些情况下临时文件夹未被删除
            StorageFolder tmp = await _settingService.GetTmpExportFolder();

            // 每次任务执行时读取，确保手动导出、自动导出与设置页中的最新选择保持一致
            ExportSettings settings = await _settingService.ReadSettingAsync<ExportSettings>(KeyValues.ExportSettings)
                                      ?? new ExportSettings();
            if (!settings.HasExportableData)
                throw new InvalidOperationException("ExportTask_NoData".GetLocalized());

            // 导出游戏信息
            if (settings.ExportGames)
                await _gameService.ExportAsync((msg, current, total) => { ChangeProgress(current, total, msg); }, settings);
            // 导出游戏库
            if (settings.ExportGalgameSources)
                await _sourceService.ExportAsync((msg, current, total) => { ChangeProgress(current, total, msg); }, settings);
            // 导出分类（组）
            if (settings.ExportCategories)
                await _categoryService.ExportAsync((msg, current, total) => { ChangeProgress(current, total, msg); }, settings);
            // 导出staff库
            if (settings.ExportStaff)
                await _staffService.ExportAsync((msg, current, total) => { ChangeProgress(current, total, msg); }, settings);
            // 导出数据状态
            LocalSettingStatus status = await _settingService
                .ReadSettingAsync<LocalSettingStatus>(KeyValues.DataStatus, true) ?? new();
            status = status.Clone(); // 防止修改原数据
            status.SetToExport(settings);
            await _settingService.AddToExportAsync(KeyValues.DataStatus, status);
            if (settings.ExportPageSettings)
            {
                // 导出主页设置
                await _settingService.AddToExportDirectlyAsync(KeyValues.MultiStreamPageList);
                // 导出游戏列表页/库页设置（排序等）与背景图
                await ExportPageSettingsAsync(settings.ExportCustomBackgroundImage &&
                                               await ExportCustomBackgroundAsync());
            }

            await _fileService.WaitForWriteFinishAsync();

            // 导出前先主动 Checkpoint 主库，确保最新游玩时长与元数据已落盘
            try { _settingService.Database.Checkpoint(); } catch { /* ignore */ }

            // 先在本地 Temp 目录完成压缩，再原子复制到目标路径，避免云盘同步半成品损坏压缩包
            ChangeProgress(0, 1, "ExportTask_Compressing".GetLocalized());
            var stagingZipPath = Path.Combine(Path.GetDirectoryName(tmp.Path)!, $"{_fileName}.staging");
            try
            {
                if (File.Exists(stagingZipPath)) File.Delete(stagingZipPath);
                ZipFile.CreateFromDirectory(tmp.Path, stagingZipPath, CompressionLevel.Optimal, false);
                Directory.CreateDirectory(TargetPath);
                File.Copy(stagingZipPath, OutputFilePath, overwrite: true);
            }
            finally
            {
                if (File.Exists(stagingZipPath))
                {
                    try { File.Delete(stagingZipPath); } catch { /* ignore */ }
                }
            }
            await _settingService.SaveSettingAsync(KeyValues.LastExportTime, DateTime.Now);
        }
        finally
        {
            await (await _settingService.GetTmpExportFolder()).DeleteAsync();
        }
        
        ChangeProgress(1, 1, "ExportTask_Success".GetLocalized(OutputFilePath));
    }

    /// <summary>
    /// 把自定义背景图复制进导出包的Background文件夹，导入解压后会直接落在数据目录中的同一位置
    /// </summary>
    /// <returns>是否打包了背景图</returns>
    private async Task<bool> ExportCustomBackgroundAsync()
    {
        try
        {
            StorageFolder folder = await FileHelper.GetFolderAsync(FileHelper.FolderType.Background);
            if (await folder.TryGetItemAsync(FileHelper.CustomBackgroundFileName) is not StorageFile image)
                return false;
            StorageFolder tmp = await _settingService.GetTmpExportFolder();
            StorageFolder target = await tmp.CreateFolderAsync(FileHelper.FolderType.Background.ToString(),
                CreationCollisionOption.OpenIfExists);
            await image.CopyAsync(target, image.Name, NameCollisionOption.ReplaceExisting);
            return true;
        }
        catch (Exception e)
        {
            // 背景图复制失败不应让整个导出（以及自动备份）失败
            App.GetService<IInfoService>().DeveloperEvent(e: e);
            return false;
        }
    }

    /// <summary>
    /// 收集游戏列表页/库页的设置（排序等）与背景图设置，打包进导出文件；导入时由
    /// <see cref="Services.LocalSettingsService.ImportPageSettingsAsync"/> 读回
    /// </summary>
    /// <param name="backgroundExported">是否打包了自定义背景图</param>
    private async Task ExportPageSettingsAsync(bool backgroundExported)
    {
        PageSettings pageSettings = new()
        {
            PrimarySortKey = await _settingService.ReadSettingAsync<int>(KeyValues.PrimarySortKey),
            PrimarySortDescending = await _settingService.ReadSettingAsync<bool>(KeyValues.PrimarySortDescending),
            SecondarySortKey = await _settingService.ReadSettingAsync<int>(KeyValues.SecondarySortKey),
            SecondarySortDescending = await _settingService.ReadSettingAsync<bool>(KeyValues.SecondarySortDescending),
            CustomSortOrder = await _settingService.ReadSettingAsync<List<string>>(KeyValues.CustomSortOrder, true),
            LibrarySortKey = await _settingService.ReadSettingAsync<int>(KeyValues.LibrarySortKey),
            LibraryGameSortDescending = await _settingService.ReadSettingAsync<bool>(KeyValues.LibraryGameSortDescending),
            LibraryFolderSortKey = await _settingService.ReadSettingAsync<int>(KeyValues.LibraryFolderSortKey),
            LibraryFolderSortDescending = await _settingService.ReadSettingAsync<bool>(KeyValues.LibraryFolderSortDescending),
            // 没能打包背景图时不要在导入端启用自定义背景
            CustomBackgroundEnabled = backgroundExported &&
                                      await _settingService.ReadSettingAsync<bool>(KeyValues.CustomBackgroundEnabled),
            UseBannerAsBackground = await _settingService.ReadSettingAsync<bool>(KeyValues.UseBannerAsBackground),
            BackgroundStretchMode = await _settingService.ReadSettingAsync<int>(KeyValues.BackgroundStretchMode),
        };
        await _settingService.AddToExportAsync(KeyValues.PageSettings, pageSettings);
    }

    public override string Title => "ExportTask_Title".GetLocalized();
    
    public override bool OnSearch(string key) => true;

    private static string CreateFileName(DateTime timestamp) =>
        $"PotatoVN_{timestamp:yy-MM-dd_HH-mm-ss}.pvnExport.zip";
    
    private string OutputFilePath => $"{TargetPath}\\{_fileName}";
}
