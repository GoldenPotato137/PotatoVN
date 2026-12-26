using GalgameManager.Models.BgTasks;

namespace GalgameManager.Contracts.Services;

public interface IBgTaskService
{
    /// <summary>后台任务进入状态页列表。</summary>
    public event Action<BgTaskBase> BgTaskAdded;

    /// <summary>后台任务离开状态页列表。</summary>
    public event Action<BgTaskBase> BgTaskRemoved;
    
    /// <summary>
    /// 保存所有后台任务的启动字符串
    /// </summary>
    public void SaveBgTasksString();
    
    /// <summary>
    /// 从启动字符串中解析出后台任务
    /// </summary>
    public Task ResolvedBgTasksAsync();
    
    /// <summary>
    /// 新增后台任务
    /// </summary>
    /// <returns>这个后台任务对应的task</returns>
    public Task AddBgTask(BgTaskBase bgTask);
    
    /// <summary>
    /// 获取所有后台任务
    /// </summary>
    public IEnumerable<BgTaskBase> GetBgTasks();

    /// <summary>
    /// 获取状态页和侧栏中显示的后台任务。
    /// </summary>
    public IEnumerable<BgTaskBase> GetVisibleBgTasks();
    
    /// <summary>
    /// 获取指定类型的后台任务，如果没有则返回null
    /// </summary>
    /// <param name="key">关键字</param>
    public T? GetBgTask<T>(string key) where T : BgTaskBase;

    /// <summary>
    /// 通过DI容器创建一个后台任务（构造函数的服务依赖由容器解析）
    /// </summary>
    /// <param name="args">额外的非服务构造参数，按构造函数声明顺序匹配</param>
    public T CreateBgTask<T>(params object[] args) where T : BgTaskBase;
}
