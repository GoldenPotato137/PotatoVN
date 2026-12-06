namespace GalgameManager.Models;

/// <summary>
/// 导航到插件商店页时携带的可选筛选参数（例如从插件详情页点击开发者后按开发者精准筛选）
/// </summary>
public sealed class PluginStoreNavigationParameter
{
    public string? DeveloperFilter { get; init; }
}
