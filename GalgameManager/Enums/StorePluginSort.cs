namespace GalgameManager.Enums;

// 注意：本Enum的每一个元素都需要添加Localize: StorePluginSort_xxx 的本地化翻译
/// <summary>
/// 插件商店排序方式
/// </summary>
public enum StorePluginSort
{
    Downloads,  //按下载量降序
    Likes,      //按点赞数降序
    Updated,    //按最近更新降序
    Created,    //按首次上架降序
    Name,       //按名称升序
}

public static class StorePluginSortHelper
{
    public static List<StorePluginSort> GetAllSorts() =>
        Enum.GetValues(typeof(StorePluginSort)).Cast<StorePluginSort>().ToList();
}
