#if WINDOWS
using Windows.ApplicationModel;
using Windows.Services.Store;
using WaftLeaf.Core;

namespace WaftLeaf.App.Platform.Windows;

/// <summary>Microsoft Store の公式 API による更新。独自のサーバーには接続しない。UI スレッドから呼ぶ。</summary>
/// <param name="owner">Store の確認画面の持ち主にするウィンドウ。</param>
sealed class StoreUpdates(Func<nint> owner) : IUpdateSource
{
    // Store が実際に確かめるのは30分に1回で、それまでは前回の答えを返す。更新直後は「まだある」と答えうる。
    static readonly TimeSpan StaleAnswer = TimeSpan.FromMinutes(31), CheckTimeout = TimeSpan.FromMinutes(2);

    StoreContext? _context;
    IReadOnlyList<StorePackageUpdate> _found = [];

    public bool FromStore { get; } = Try(() => Package.Current.SignatureKind == PackageSignatureKind.Store);

    public async Task<UpdateCheck> CheckAsync()
    {
        if (!FromStore) return UpdateCheck.NotFromStore;
        if (Try(() => DateTimeOffset.Now - Package.Current.InstalledDate is var since && since >= TimeSpan.Zero && since < StaleAnswer)) return UpdateCheck.UpToDate;
        try
        {
            _found = await Context().GetAppAndOptionalStorePackageUpdatesAsync().AsTask().WaitAsync(CheckTimeout);
            return _found.Count > 0 ? UpdateCheck.Available : UpdateCheck.UpToDate;
        }
        catch (Exception e)
        {
            Log.Write("更新を確認できない", e);
            return UpdateCheck.Failed;
        }
    }

    public async Task<UpdateInstall> InstallAsync()
    {
        try
        {
            Native.RegisterApplicationRestart("--background", 0);
            var context = Context();
            // アプリのお知らせで同意を得ているので、できるなら Windows の確認画面を重ねない。
            if (context.CanSilentlyDownloadStorePackageUpdates)
            {
                var silent = await context.TrySilentDownloadAndInstallStorePackageUpdatesAsync(_found);
                if (Result(silent) is var r && r != UpdateInstall.Failed) return r;
            }
            return Result(await context.RequestDownloadAndInstallStorePackageUpdatesAsync(_found));
        }
        catch (Exception e)
        {
            Log.Write("更新を適用できない", e);
            return UpdateInstall.Failed;
        }
    }

    static UpdateInstall Result(StorePackageUpdateResult r)
    {
        Log.Write($"更新の結果: {r.OverallState}");
        return r.OverallState switch
        {
            StorePackageUpdateState.Completed => UpdateInstall.Completed,
            StorePackageUpdateState.Canceled => UpdateInstall.Canceled,
            _ => UpdateInstall.Failed,
        };
    }

    StoreContext Context()
    {
        _context ??= StoreContext.GetDefault();
        WinRT.Interop.InitializeWithWindow.Initialize(_context, owner());
        return _context;
    }

    // パッケージとして入れていない場合、Package.Current は例外になる。
    static bool Try(Func<bool> read)
    {
        try { return read(); }
        catch (InvalidOperationException) { return false; }
    }
}
#endif
