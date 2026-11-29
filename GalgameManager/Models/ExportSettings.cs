using Newtonsoft.Json;

namespace GalgameManager.Models;

/// <summary>
/// 控制导出包中包含哪些数据，手动导出与自动导出共用这套设置。<br/>
/// 默认全部启用，保证旧版本升级后仍保持完整导出的行为。
/// </summary>
public class ExportSettings
{
    // 数据
    public bool ExportGames { get; set; } = true;
    public bool ExportGalgameSources { get; set; } = true;
    public bool ExportCategories { get; set; } = true;
    public bool ExportStaff { get; set; } = true;
    public bool ExportPageSettings { get; set; } = true;

    // 图片（仅在对应的数据项启用时生效）
    public bool ExportGameCoverImages { get; set; } = true;
    public bool ExportGameBannerImages { get; set; } = true;
    public bool ExportCharacterImages { get; set; } = true;
    public bool ExportStaffImages { get; set; } = true;
    public bool ExportGalgameSourceImages { get; set; } = true;
    public bool ExportCategoryImages { get; set; } = true;
    public bool ExportCustomBackgroundImage { get; set; } = true;

    [JsonIgnore]
    public bool HasExportableData => ExportGames || ExportGalgameSources || ExportCategories ||
                                     ExportStaff || ExportPageSettings;

    public ExportSettings Clone() => (ExportSettings)MemberwiseClone();
}
