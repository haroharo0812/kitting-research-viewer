using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using KittingViewer.App;
using KittingViewer.Core;

namespace KittingViewer.UiSmoke;

/// <summary>
/// 画面の自動確認。実データで主画面を開き、各タブを操作してスクリーンショットを残す。
/// 使い方: KittingViewer.UiSmoke.exe &lt;出力フォルダー&gt;
/// </summary>
internal static partial class Program
{
    private static readonly List<string> Results = [];
    private static string _outDir = string.Empty;
    private static int _fail;
    private static MainForm _form = null!;
    private static bool _live;

    [STAThread]
    private static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.SetDefaultFont(new Font("Yu Gothic UI", 9F));

        // --live を付けると⑦の取込を実際に Microsoft Learn へ行う（既定は通信しない模擬）
        _live = args.Any(a => string.Equals(a, "--live", StringComparison.OrdinalIgnoreCase));
        _outDir = args.FirstOrDefault(a => !a.StartsWith("--", StringComparison.Ordinal))
                  ?? Path.Combine(AppContext.BaseDirectory, "screenshots");
        Directory.CreateDirectory(_outDir);

        var dataPath = ResearchStore.DefaultPath();
        if (!File.Exists(dataPath))
        {
            // App の出力側にあるデータを拾う
            dataPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
                "..", "..", "..", "..", "..", "src", "KittingViewer.App", "Data", ResearchStore.FileName));
        }

        ResearchData data;
        try
        {
            data = ResearchStore.Load(dataPath);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"調査結果データを読めません: {ex.Message}");
            return 2;
        }

        // 確認状況は一時ファイルに書く（利用者の記録を触らない）
        var reviewPath = Path.Combine(_outDir, "review-smoke.json");
        if (File.Exists(reviewPath)) File.Delete(reviewPath);
        var review = new ReviewStore(reviewPath);
        review.Load();

        // ⑦ で使う保存先も一時フォルダーへ。利用者の更新・取込結果には触らない
        var smokeDir = Path.Combine(_outDir, "refresh-smoke");
        if (Directory.Exists(smokeDir)) Directory.Delete(smokeDir, recursive: true);
        Directory.CreateDirectory(smokeDir);

        var revisions = new RevisionStore(Path.Combine(smokeDir, "revisions.json"));
        var refreshStore = new RefreshStore(Path.Combine(smokeDir, "fetch-state.json"));
        revisions.Load();
        refreshStore.Load();

        ILearnClient learn = _live ? new HttpLearnClient() : new FakeLearnClient(data);

        _form = new MainForm(data, review, dataPath, revisions, refreshStore, learn);
        _form.StartPosition = FormStartPosition.Manual;
        _form.Location = new Point(0, 0);
        _form.Size = new Size(1560, 960);
        _form.TopMost = true;
        _form.Show();
        _form.Activate();
        Pump(25);

        try
        {
            CheckSpecTab(data);
            CheckParamTab();
            CheckSourceTab();
            CheckSearchTab();
            CheckSummaryTab();
            CheckReviewTab();
            CheckRefreshTab(data);
        }
        catch (Exception ex)
        {
            _fail++;
            Results.Add($"NG  想定外のエラー: {ex}");
        }

        _form.Hide();
        (learn as IDisposable)?.Dispose();

        var report = Path.Combine(_outDir, "ui-smoke-report.txt");
        File.WriteAllLines(report, Results.Prepend($"UiSmoke 実行 {DateTime.Now:yyyy-MM-dd HH:mm:ss}"));
        Console.WriteLine(string.Join(Environment.NewLine, Results));
        Console.WriteLine($"レポート: {report}");
        Console.WriteLine(_fail == 0 ? "すべて OK" : $"NG {_fail} 件");
        return _fail == 0 ? 0 : 1;
    }

    // ---------------- 各タブの確認 ----------------

    private static void CheckSpecTab(ResearchData data)
    {
        Step("① 技術仕様書: 第1章を開く", () =>
        {
            _form.SmokeSelectTab(0);
            _form.SmokeSelectChapter(1);
            Pump();
            Expect(_form.SmokeSpecTreeNodeCount == data.Chapters.Count,
                $"目次の章数 {_form.SmokeSpecTreeNodeCount} が {data.Chapters.Count} と違う");
            Expect(_form.SmokeSpecControlCount > 3, "本文が組まれていない");
            Capture("01_spec_chapter01");
            return $"目次 {_form.SmokeSpecTreeNodeCount} 章／本文の部品 {_form.SmokeSpecControlCount} 個";
        });

        Step("① 技術仕様書: 表と注意枠がある章（第3章）", () =>
        {
            _form.SmokeSelectChapter(3);
            Pump();
            Expect(_form.SmokeSpecTableCount >= 2, $"表が {_form.SmokeSpecTableCount} 個しか描かれていない");
            Capture("02_spec_chapter03_tables");
            return $"表 {_form.SmokeSpecTableCount} 個／{_form.SmokeSpecHeader}";
        });

        Step("① 技術仕様書: 目次の絞り込みと本文の色付け", () =>
        {
            _form.SmokeFilterSpecTree("Sysprep");
            Pump();
            var hit = _form.SmokeSpecTreeNodeCount;
            Expect(hit > 0 && hit < 25, $"絞り込み結果が {hit} 章（1〜24 章になるはず）");
            Capture("03_spec_filter_sysprep");

            _form.SmokeFilterSpecTree(string.Empty);
            Pump();
            return $"「Sysprep」で {hit} 章に絞り込み";
        });

        Step("① 技術仕様書: 全 25 章を続けて開く", () =>
        {
            var tables = 0;
            foreach (var chapter in data.Chapters)
            {
                _form.SmokeSelectChapter(chapter.No);
                Pump(3);
                Expect(_form.SmokeSpecControlCount > 2, $"第{chapter.No}章が空で描かれた");
                tables += _form.SmokeSpecTableCount;
            }

            _form.SmokeSelectChapter(24);
            Pump();
            Capture("04_spec_chapter24_timeline");
            return $"25 章すべて描画（表の合計 {tables} 個）";
        });
    }

    private static void CheckParamTab()
    {
        Step("② パラメータ一覧: 全 477 件", () =>
        {
            _form.SmokeSelectTab(1);
            _form.SmokeSetParamFilter();
            Pump();
            Expect(_form.SmokeParamRowCount == 477, $"{_form.SmokeParamRowCount} 件になっている");
            Capture("05_params_all");
            return _form.SmokeParamCountText;
        });

        Step("② パラメータ一覧: 区分 APT で絞り込む", () =>
        {
            _form.SmokeSetParamFilter(group: "APT");
            Pump();
            Expect(_form.SmokeParamRowCount == 75, $"APT が {_form.SmokeParamRowCount} 件（75 件のはず）");
            Capture("06_params_group_apt");
            return _form.SmokeParamCountText;
        });

        Step("② パラメータ一覧: 未確認だけに絞る", () =>
        {
            _form.SmokeSetParamFilter(flag: "未確認");
            Pump();
            var count = _form.SmokeParamRowCount;
            Expect(count is > 0 and < 30, $"未確認が {count} 件");
            Capture("07_params_flag_unconfirmed");
            return $"未確認 {count} 件";
        });

        Step("② パラメータ一覧: キーワード検索と詳細表示", () =>
        {
            _form.SmokeSetParamFilter(keyword: "Sysprep");
            Pump();
            Expect(_form.SmokeParamRowCount > 0, "Sysprep で 1 件も出ない");
            _form.SmokeSelectParam("SYS-001");
            Pump();
            Expect(_form.SmokeParamDetailName.Contains("SYS-001"), $"詳細が切り替わらない: {_form.SmokeParamDetailName}");
            Capture("08_params_keyword_detail");
            return $"{_form.SmokeParamCountText}／詳細 {_form.SmokeParamDetailName}";
        });

        Step("② パラメータ一覧: 確認状況を記録する", () =>
        {
            _form.SmokeSetParamFilter();
            _form.SmokeSetReview("SYS-001", ReviewStatus.Done, "一次情報（S-12）で 1,001 回を確認した。", "検証担当");
            _form.SmokeSetReview("HWR-022", ReviewStatus.InProgress, "24H2 の POPCNT／SSE4.2 は実機で確認中。", "検証担当");
            _form.SmokeSetReview("MDT-001", ReviewStatus.Done, "MDT 廃止は 2026-01-06 の公式記事で確認。", "検証担当");
            Pump();

            Expect(_form.SmokeReviewStatusOf("SYS-001") == ReviewStatus.Done, "確認済にならない");
            Expect(_form.SmokeReviewStatusOf("HWR-022") == ReviewStatus.InProgress, "確認中にならない");

            _form.SmokeSelectParam("SYS-001");
            Pump();
            Capture("09_params_review_saved");
            return "3 件の確認状況を記録";
        });

        Step("② パラメータ一覧: 確認状況で絞り込む", () =>
        {
            _form.SmokeSetParamFilter(status: ReviewStatus.Done);
            Pump();
            Expect(_form.SmokeParamRowCount == 2, $"確認済が {_form.SmokeParamRowCount} 件（2 件のはず）");
            Capture("10_params_status_done");
            var text = _form.SmokeParamCountText;
            _form.SmokeSetParamFilter();
            return text;
        });
    }

    private static void CheckSourceTab()
    {
        Step("③ 出典一覧: 51 件と被参照パラメータ", () =>
        {
            _form.SmokeSelectTab(2);
            _form.SmokeSelectSource("S-12");
            Pump();
            Expect(_form.SmokeSourceParamListCount > 0, "この出典を使うパラメータが出ない");
            Capture("11_sources_s12");
            return $"S-12 を根拠にするパラメータ {_form.SmokeSourceParamListCount} 件";
        });
    }

    private static void CheckSearchTab()
    {
        Step("④ 横断検索: 「Sysprep」を検索", () =>
        {
            _form.SmokeSelectTab(3);
            _form.SmokeSearch("Sysprep");
            Pump();
            Expect(_form.SmokeHitCount > 10, $"{_form.SmokeHitCount} 件しか出ない");
            Capture("12_search_sysprep");
            return _form.SmokeSearchCountText;
        });

        Step("④ 横断検索: 結果から本文へ移動", () =>
        {
            _form.SmokeSearch("240 時間");
            Pump();
            Expect(_form.SmokeHitCount > 0, "「240 時間」が見つからない");
            _form.SmokeJumpToFirstHit();
            Pump();
            Expect(_form.SmokeCurrentTabText.Contains("技術仕様書") || _form.SmokeCurrentTabText.Contains("パラメータ"),
                $"移動先が想定外: {_form.SmokeCurrentTabText}");
            Capture("13_search_jump_result");
            return $"移動先 {_form.SmokeCurrentTabText}／{_form.SmokeSpecHeader}";
        });

        Step("④ 横断検索: 見つからない語", () =>
        {
            _form.SmokeSelectTab(3);
            _form.SmokeSearch("存在しないはずの語句ZZZ");
            Pump();
            Expect(_form.SmokeHitCount == 0, $"0 件のはずが {_form.SmokeHitCount} 件");
            return "0 件と表示";
        });
    }

    private static void CheckSummaryTab()
    {
        Step("⑤ サマリ: 区分別件数と出典の使われ方", () =>
        {
            _form.SmokeSelectTab(4);
            Pump(15);
            Capture("14_summary");
            return _form.SmokeStatusRight;
        });
    }

    private static void CheckReviewTab()
    {
        Step("⑥ 確認状況: 要確認 30 件の進みぐあい", () =>
        {
            _form.SmokeSelectTab(5);
            _form.SmokeReloadReview();
            Pump();
            Expect(_form.SmokeReviewRowCount == 30, $"要確認が {_form.SmokeReviewRowCount} 件（30 件のはず）");
            Capture("15_review");
            return _form.SmokeReviewSummary;
        });
    }

    private static void CheckRefreshTab(ResearchData data)
    {
        Step($"⑦ 最新仕様の取込: 出典 {data.Sources.Count} 件を取り直す（{(_live ? "実通信" : "模擬")}）", () =>
        {
            _form.SmokeSelectTab(6);
            Pump();
            Await(_form.SmokeRefreshAsync());
            Pump(10);

            var verdicts = _form.SmokeVerdictCounts;
            var fetched = verdicts[SourceVerdict.Same] + verdicts[SourceVerdict.Updated];
            Expect(fetched >= data.Sources.Count - 3,
                $"取り込めたのが {fetched} 件（{data.Sources.Count} 件中）");
            Expect(_form.SmokeFetchRowCount == data.Sources.Count,
                $"一覧が {_form.SmokeFetchRowCount} 行（{data.Sources.Count} 行のはず）");
            Capture("16_refresh_fetched");
            return $"変更なし {verdicts[SourceVerdict.Same]}／ページ更新あり {verdicts[SourceVerdict.Updated]}／" +
                   $"取得失敗 {verdicts[SourceVerdict.Failed]}";
        });

        Step("⑦ 値の照合: 記録した値が本文に残っているか", () =>
        {
            var matches = _form.SmokeMatchCounts;
            Expect(_form.SmokeCheckRowCount == data.Params.Count,
                $"照合が {_form.SmokeCheckRowCount} 行（{data.Params.Count} 行のはず）");
            Expect(matches[MatchKind.Match] > 0, "一致が 1 件もない");
            if (!_live)
            {
                // 模擬では「見当たらない」「一部一致」をわざと 1 件ずつ作っている
                Expect(matches[MatchKind.Missing] >= 1, "見当たらないが作れていない");
                Expect(matches[MatchKind.Partial] >= 1, "一部一致が作れていない");
            }

            _form.SmokeRefreshFilter(onlyChanged: false, onlyNeedsLook: true);
            Pump();
            var needsLook = _form.SmokeCheckRowCount;
            Expect(needsLook == matches[MatchKind.Missing] + matches[MatchKind.Partial],
                $"要確認の絞り込みが {needsLook} 件（{matches[MatchKind.Missing]}+{matches[MatchKind.Partial]} 件のはず）");
            Capture("17_refresh_needs_look");
            _form.SmokeRefreshFilter(onlyChanged: false, onlyNeedsLook: false);
            Pump();

            return $"一致 {matches[MatchKind.Match]}／一部一致 {matches[MatchKind.Partial]}／" +
                   $"見当たらない {matches[MatchKind.Missing]}／照合不能 {matches[MatchKind.Unchecked]}" +
                   $"（要確認として {needsLook} 件）";
        });

        Step("⑦ 値を更新すると②パラメータ一覧に反映される", () =>
        {
            const string target = "SYS-001";
            var original = data.FindParam(target)?.Default ?? string.Empty;

            _form.SmokeSaveRevision(target, "1,002 回（検証用の書き換え）", "検証用に書き換えた範囲。", "UiSmoke の確認");
            Pump();
            Expect(_form.SmokeRevisionCount >= 1, "更新が記録されていない");
            Capture("18_refresh_revision_saved");

            _form.SmokeSelectTab(1);
            _form.SmokeSetParamFilter();
            Pump();
            var shown = _form.SmokeParamGridDefaultOf(target);
            Expect(shown.Contains("1,002"), $"②に反映されていない: {shown}");

            _form.SmokeSelectTab(6);
            _form.SmokeRevertRevision(target);
            Pump();
            _form.SmokeSelectTab(1);
            _form.SmokeSetParamFilter();
            Pump();
            var back = _form.SmokeParamGridDefaultOf(target);
            Expect(back == original, $"原本に戻らない: {back}（原本 {original}）");

            _form.SmokeSelectTab(6);
            Pump();
            return $"{target} を書き換え→②で確認→原本（{original}）へ戻す";
        });

        Step("⑦ 出典の更新日をまとめて反映する", () =>
        {
            var updated = _form.SmokeVerdictCounts[SourceVerdict.Updated];
            _form.SmokeApplyAllSourceDates();
            Pump();

            var after = _form.SmokeVerdictCounts;
            Expect(after[SourceVerdict.Updated] == 0, $"反映後も更新ありが {after[SourceVerdict.Updated]} 件");
            Expect(after[SourceVerdict.Applied] == updated,
                $"反映済が {after[SourceVerdict.Applied]} 件（{updated} 件のはず）");
            Capture("19_refresh_dates_applied");
            return $"ページ更新あり {updated} 件の文書更新日を反映";
        });
    }

    // ---------------- 下ごしらえ ----------------

    /// <summary>画面のメッセージを回しながら非同期処理の終わりを待つ。</summary>
    private static void Await(Task task)
    {
        var limit = DateTime.UtcNow.AddMinutes(5);
        while (!task.IsCompleted && DateTime.UtcNow < limit)
        {
            Pump(2);
        }

        if (!task.IsCompleted) throw new TimeoutException("取込が 5 分で終わらなかった");
        task.GetAwaiter().GetResult();
    }

    private static void Step(string name, Func<string> action)
    {
        try
        {
            var detail = action();
            Results.Add($"OK  {name} — {detail}");
        }
        catch (Exception ex)
        {
            _fail++;
            Results.Add($"NG  {name} — {ex.Message}");
        }
    }

    private static void Expect(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Pump(int cycles = 10)
    {
        for (var i = 0; i < cycles; i++)
        {
            Application.DoEvents();
            Thread.Sleep(15);
        }
    }

    /// <summary>ウィンドウ自身に描かせて PNG で保存する。</summary>
    private static void Capture(string name)
    {
        Pump(6);

        var bounds = _form.Bounds;
        using var bmp = new Bitmap(Math.Max(1, bounds.Width), Math.Max(1, bounds.Height), PixelFormat.Format32bppArgb);
        var captured = false;

        using (var g = Graphics.FromImage(bmp))
        {
            var hdc = g.GetHdc();
            try
            {
                captured = NativeMethods.PrintWindow(_form.Handle, hdc, NativeMethods.PwRenderFullContent);
            }
            finally
            {
                g.ReleaseHdc(hdc);
            }
        }

        if (!captured)
        {
            using var g = Graphics.FromImage(bmp);
            g.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
        }

        bmp.Save(Path.Combine(_outDir, name + ".png"), ImageFormat.Png);
    }

    private static partial class NativeMethods
    {
        /// <summary>DirectComposition で描かれた部分も含めて描かせる。</summary>
        public const uint PwRenderFullContent = 0x00000002;

        [LibraryImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);
    }
}
