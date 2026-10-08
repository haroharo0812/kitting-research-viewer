using KittingViewer.Core;

namespace KittingViewer.App;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => ShowFatal(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => ShowFatal(e.ExceptionObject as Exception);

        // 引数でデータファイルを差し替えられる（別の調査結果を読むとき用）
        var dataPath = args.FirstOrDefault(a => a.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                       ?? ResearchStore.DefaultPath();

        ResearchData data;
        try
        {
            data = ResearchStore.Load(dataPath);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"{ex.Message}{Environment.NewLine}{Environment.NewLine}" +
                "build/build_data.py を実行して research-data.json を作り直してください。",
                "調査結果データを読めません", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        var review = new ReviewStore(ReviewStore.DefaultPath());
        try
        {
            review.Load();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"確認状況の読み込みに失敗したため、空の状態で開きます。{Environment.NewLine}{ex.Message}",
                "確認状況", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        // 最新仕様の取込（⑦）で使う保存先。どちらも読めなくても空で開く
        var revisions = new RevisionStore(RevisionStore.DefaultPath());
        var refresh = new RefreshStore(RefreshStore.DefaultPath());
        foreach (var (name, load) in new (string, Action)[] { ("更新", revisions.Load), ("取込結果", refresh.Load) })
        {
            try
            {
                load();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"{name}の読み込みに失敗したため、空の状態で開きます。{Environment.NewLine}{ex.Message}",
                    name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        using var learn = new HttpLearnClient();
        Application.Run(new MainForm(data, review, dataPath, revisions, refresh, learn));
    }

    private static void ShowFatal(Exception? ex)
    {
        MessageBox.Show(
            $"想定外のエラーが発生しました。{Environment.NewLine}{Environment.NewLine}{ex}",
            "エラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
