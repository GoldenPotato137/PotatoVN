using System.Diagnostics;
using Windows.ApplicationModel;
using CommunityToolkit.Mvvm.Messaging;
using GalgameManager.Activation;
using GalgameManager.Contracts.Services;
using GalgameManager.Core.Contracts.Services;
using GalgameManager.Core.Services;
using GalgameManager.Enums;
using GalgameManager.Helpers;
using GalgameManager.Models;
using GalgameManager.Services;
using GalgameManager.ViewModels;
using GalgameManager.Views;
using H.NotifyIcon;
using LaunchActivatedEventArgs = Microsoft.UI.Xaml.LaunchActivatedEventArgs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.AppLifecycle;
using UnhandledExceptionEventArgs = Microsoft.UI.Xaml.UnhandledExceptionEventArgs;
using WindowExtensions = H.NotifyIcon.WindowExtensions;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using SkiaSharp;
using AppInstance = Microsoft.Windows.AppLifecycle.AppInstance;

namespace GalgameManager;

// To learn more about WinUI 3, see https://docs.microsoft.com/windows/apps/winui/winui3/.
public partial class App : Application
{
    // The .NET Generic Host provides dependency injection, configuration, logging, and other services.
    // https://docs.microsoft.com/dotnet/core/extensions/generic-host
    // https://docs.microsoft.com/dotnet/core/extensions/dependency-injection
    // https://docs.microsoft.com/dotnet/core/extensions/configuration
    // https://docs.microsoft.com/dotnet/core/extensions/logging
    public IHost Host
    {
        get;
    }

    public static T GetService<T>() where T : class
    {
           if ((Current as App)!.Host.Services.GetService(typeof(T)) is not T service)
            throw new ArgumentException($"{typeof(T)} needs to be registered in ConfigureServices within App.xaml.cs.");
        return service;
    }

    public static T GetResource<T>(string key)
    {
        if (Current.Resources[key] is not T resource)
            throw new ArgumentException($"{key} needs to be registered in Resource.xaml.");
        return resource;
    }

    private static Application _instance = null!;
    public static WindowEx? MainWindow { get; set; }
    public static TaskbarIcon? SystemTray { get; set; }

    public static UIElement? AppTitlebar { get; set; }
    public static WindowMode Status = WindowMode.Booting;
    public static event Action? OnAppClosing;
    public static DispatcherQueue DispatcherQueue { get; } = DispatcherQueue.GetForCurrentThread();
    /// <summary>安全模式（崩溃后自动重启）启动后在这段时间内再次崩溃，视为崩溃循环，不再自动重启</summary>
    private static readonly TimeSpan CrashLoopThreshold = TimeSpan.FromSeconds(60);
    private static bool _isHandlingUnhandledException;

    public App()
    {
        InitializeComponent();
        PluginXamlHost.Initialize(this);

        Host = Microsoft.Extensions.Hosting.Host.
        CreateDefaultBuilder().
        UseContentRoot(AppContext.BaseDirectory).
        ConfigureServices((context, services) =>
        {
            // Utils
            services.AddAutoMapper(_ => { }, typeof(App));

            // 启动跳转处理
            // 从前往后依次处理，直到找到能处理的处理器
            // Launch Activation Handlers
            services.AddTransient<IActivationHandler, JumpListActivationHandler>();     // JumpList
            services.AddTransient<IActivationHandler, UpdateContentHandler>();          // 更新内容
            // Protocol Activation Handlers
            services.AddTransient<IActivationHandler, BgmOAuthActivationHandler>();     // BgmOAuth
            // Default Handler
            services.AddTransient<IActivationHandler, DefaultActivationHandler>();      // 启动页

            // Services
            services.AddTransient<INavigationViewService, NavigationViewService>();
            services.AddSingleton<IThemeSelectorService, ThemeSelectorService>();
            services.AddSingleton<ILocalSettingsService, LocalSettingsService>();
            services.AddSingleton<IAutoExportService, AutoExportService>();
            services.AddSingleton(TimeProvider.System);
            services.AddTransient<IJumpListService, JumpListService>();
            services.AddSingleton<IActivationService, ActivationService>();
            services.AddSingleton<IPageService, PageService>();
            services.AddSingleton<INavigationService, NavigationService>();
            services.AddSingleton<IGalgameCollectionService, GalgameCollectionService>();
            services.AddSingleton<IGalgameSourceCollectionService, GalgameSourceCollectionService>();
            services.AddSingleton<IGameLaunchService, GameLaunchService>();
            // Source Services
            services.AddSingleton<LocalFolderSourceService>();
            services.AddSingleton<VirtualSourceService>();
            services.AddSingleton<SteamSourceService>();
            services.AddSingleton<ZipSourceService>();
            //
            services.AddSingleton<IFaqService, FaqService>();
            services.AddSingleton<IFilterService, FilterService>();
            services.AddSingleton<ICategoryService, CategoryService>();
            services.AddSingleton<IStaffService, StaffService>();
            services.AddSingleton<IUpdateService, UpdateService>();
            services.AddSingleton<IAppCenterService, AppCenterService>();
            services.AddSingleton<IAuthenticationService, AuthenticationService>();
            services.AddSingleton<IBgmOAuthService, BgmOAuthService>();
            services.AddSingleton<IInfoService, InfoService>();
            services.AddSingleton<ISidebarService, SidebarService>();
            services.AddSingleton<IBgTaskService, BgTaskService>();
            services.AddSingleton<IPvnService, PvnService>();
            services.AddSingleton<IVndbAuthService, VndbAuthService>();
            services.AddSingleton<ISteamService, SteamService>();
            services.AddSingleton<ISourceScanResultService, SourceScanResultService>();
            services.AddSingleton<IPluginService, PluginService>();
            services.AddSingleton<IPluginCommunityService, PluginCommunityService>();
            // Main Bus
            services.AddSingleton<IMessenger>(WeakReferenceMessenger.Default);

            // Core Services
            services.AddSingleton<IFileService, FileService>();

            // Views and ViewModels
            services.AddTransient<AnnualReportViewModel>();
            services.AddTransient<AnnualReportPage>();
            services.AddTransient<MultiStreamViewModel>();
            services.AddTransient<Views.MultiStreamPage>();
            services.AddTransient<InfoViewModel>();
            services.AddTransient<InfoPage>();
            services.AddTransient<AccountViewModel>();
            services.AddTransient<AccountPage>();
            services.AddTransient<CategoryViewModel>();
            services.AddTransient<CategoryPage>();
            services.AddTransient<CategorySettingViewModel>();
            services.AddTransient<CategorySettingPage>();
            services.AddTransient<HelpViewModel>();
            services.AddTransient<HelpPage>();
            services.AddTransient<GalgameSettingViewModel>();
            services.AddTransient<GalgameSettingPage>();
            services.AddTransient<PlayedTimePage>();
            services.AddTransient<PlayedTimeViewModel>();
            services.AddTransient<PluginStoreViewModel>();
            services.AddTransient<PluginStorePage>();
            services.AddTransient<PluginStoreDetailViewModel>();
            services.AddTransient<PluginStoreDetailPage>();
            services.AddTransient<LibraryViewModel>();
            services.AddTransient<LibraryPage>();
            services.AddTransient<GalgameSourceViewModel>();
            services.AddTransient<GalgameSourcePage>();
            services.AddTransient<SettingsViewModel>();
            services.AddTransient<SettingsPage>();
            services.AddTransient<UpdateContentViewModel>();
            services.AddTransient<UpdateContentPage>();
            services.AddTransient<GalgameViewModel>();
            services.AddTransient<HomeDetailPage>();
            services.AddTransient<HomeViewModel>();
            services.AddTransient<HomePage>();
            services.AddTransient<ShellPage>();
            services.AddTransient<ShellViewModel>();
            services.AddTransient<GalgameCharacterPage>();
            services.AddTransient<GalgameCharacterViewModel>();
            services.AddTransient<StaffViewModel>();
            services.AddTransient<StaffPage>();
            services.AddTransient<ScanResultViewModel>();
            services.AddTransient<ScanResultPage>();
            services.AddTransient<PluginViewModel>();
            services.AddTransient<PluginPage>();
            services.AddTransient<PluginHostPage>();
            services.AddTransient<PluginHostPageViewModel>();

            // Configuration
            services.Configure<LocalSettingsOptions>(context.Configuration.GetSection(nameof(LocalSettingsOptions)));
        }).
        Build();

        UnhandledException += App_UnhandledException;
        AppInstance.GetCurrent().Activated += OnActivated;
    }

    private void App_UnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        // https://docs.microsoft.com/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.application.unhandledexception.
        e.Handled = true;
        if (_isHandlingUnhandledException) return; // 崩溃诊断探测过程中再次触发的异常，不重复处理
        _isHandlingUnhandledException = true;
        try
        {
            ILocalSettingsService? localSettingsService = null;
            try
            {
                localSettingsService = GetService<ILocalSettingsService>();
                var errMsg = localSettingsService.ReadSettingAsync<string>(KeyValues.LastError).Result ?? string.Empty;
                errMsg += (errMsg.Length > 0 ? "\n\n" : string.Empty) + e.Message + "\n" + e.Exception;
                localSettingsService.SaveSettingAsync(KeyValues.LastError, errMsg);
            }
            catch
            {
                // 设置服务本身可能就是异常来源（如启动时设置数据库被占用），此时只能放弃记录
            }
            WriteCrashReport(e);
            if (Status == WindowMode.Booting) return;
            if (ActivationService.IsSafeMode() && CrashDiagnostics.Uptime < CrashLoopThreshold)
            {
                // 安全模式重启后很快又崩溃，说明重启解决不了问题：停止自动重启，避免无限重启循环（issue #742）
                // 同时清掉崩溃记录，否则下次启动时弹出的崩溃通知可能再次触发同样的崩溃
                localSettingsService?.RemoveSettingAsync(KeyValues.LastError);
                ExitAfterCrashLoop(Path.Combine(AppStoragePaths.LocalDataPath, "Logs"));
                return;
            }
            AppInstance.Restart("/safemode");
        }
        catch
        {
            // 不能让异常逃出本函数：WinUI 会把它再次交给本函数，无限递归直至栈溢出
        }
        finally
        {
            _isHandlingUnhandledException = false;
        }
    }

    private static void WriteCrashReport(UnhandledExceptionEventArgs e)
    {
        try
        {
            CrashDiagnostics.WriteCrashReport(GetService<IInfoService>(), e.Exception, e.Message, MainWindow?.Content);
        }
        catch (Exception)
        {
            // 诊断信息尽力而为，不能影响后续的崩溃处理
        }
    }

    private static void ExitAfterCrashLoop(string logFolder)
    {
        CrashDiagnostics.ShowCrashLoopMessage(logFolder);
        try
        {
            SystemTray?.Dispose();
            Serilog.Log.CloseAndFlush();
        }
        catch (Exception)
        {
            // ignored
        }
        Process.GetCurrentProcess().Kill();
    }

    /// <summary>
    /// 应用启动入口
    /// </summary>
    protected async override void OnLaunched(LaunchActivatedEventArgs args)
    {
        base.OnLaunched(args);
        if (await RedirectToMainInstanceAsync())
        {
            Exit();
            return;
        }
        // 设置LiveCharts字体
        LiveCharts.Configure(config => config.HasGlobalSKTypeface(SKFontManager.Default.MatchCharacter('汉')));
        _instance = this;
#pragma warning disable CS0618 // 计划的一部分
        WinApp.Base.Helpers.UiThreadInvokeHelper.Init(DispatcherQueue);
#pragma warning restore CS0618 //
        Status = WindowMode.Booting;
        await GetService<IActivationService>().LaunchedAsync(AppInstance.GetCurrent().GetActivatedEventArgs());
    }

    /// <summary>
    /// 多实例启动时，把激活转交给第一实例（由其 <see cref="OnActivated"/> 响应）<br/>
    /// 必须在解析任何服务之前调用：免安装版的 LocalSettingsService 构造时就会打开设置数据库，
    /// 而该数据库正被第一实例独占
    /// </summary>
    /// <returns>是否已转交，若是则当前实例应直接退出</returns>
    private static async Task<bool> RedirectToMainInstanceAsync()
    {
        AppInstance current = AppInstance.GetCurrent();
        IList<AppInstance> instances = AppInstance.GetInstances();
        if (instances.Count <= 1 || instances[0].ProcessId == current.ProcessId) return false;
        await instances[0].RedirectActivationToAsync(current.GetActivatedEventArgs());
        return true;
    }

    private async void OnActivated(object?_, AppActivationArguments arguments)
    {
        if (Status == WindowMode.Booting) return; // 应用启动时不响应激活，避免启动软件时启动多次
        await GetService<IActivationService>().HandleActivationAsync(arguments);
        await UiThreadInvokeHelper.InvokeAsync(() =>
        {
            SetWindowMode(WindowMode.Normal);
        });
    }

    /// <summary>
    /// 设置窗口模式<br/>
    /// <para>
    /// 其中最小化到系统托盘的模式以重启代替关闭主窗口，窗口关闭后内存无法释放<br/>
    /// 见：https://github.com/microsoft/microsoft-ui-xaml/issues/9063<br/>
    /// https://github.com/microsoft/microsoft-ui-xaml/issues/7282
    /// </para>
    /// </summary>
    /// <param name="mode"></param>
    public static void SetWindowMode(WindowMode mode)
    {
        CrashDiagnostics.AddBreadcrumb($"WindowMode -> {mode}");
        switch (mode)
        {
            case WindowMode.Normal:
                GetService<IPageService>().InitAsync();
                MainWindow!.Activate();
                MainWindow!.BringToFront();
                MainWindow.Content.Visibility = Visibility.Visible;
                if (GetService<ILocalSettingsService>().ReadSettingAsync<string>(KeyValues.LastError)
                        .Result is { } error)
                {
                    GetService<IInfoService>().Event(EventType.AppError, InfoBarSeverity.Error,
                        "App_Error".GetLocalized(), msg: error);
                }
                Status = WindowMode.Normal;
                break;
            case WindowMode.Minimize:
                Status = WindowMode.Minimize;
                MainWindow!.Minimize();
                break;
            case WindowMode.SystemTray:
                GetService<IAutoExportService>().Stop();
                OnAppClosing?.Invoke();
                GetService<IBgTaskService>().SaveBgTasksString();
                MainWindow?.Close();
                AppInstance.Restart("/r");
                WindowExtensions.Hide(MainWindow!);
                break;
            case WindowMode.Close:
                Status = WindowMode.Close;
                GetService<IAutoExportService>().Stop();
                OnAppClosing?.Invoke();
                SystemTray?.Dispose();
                _instance.Exit();
                break;
            case WindowMode.None:
                break;
        }
    }

    /// <summary>
    /// 当前版本是否为微软应用商店版
    /// </summary>
    /// <returns></returns>
    public static bool IsStoreVersion()
    {
        const string storeVersionPackageName = "37126GoldenPotato137.PotatoVN";
        if (!RuntimeHelper.IsMSIX) return false;
        var packageName = Package.Current.Id.Name;
        // 商店版的包名是固定的，其他都是侧载版
        return packageName == storeVersionPackageName;
    }

}
