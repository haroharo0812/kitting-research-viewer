using KittingViewer.Core;

namespace KittingViewer.Tests;

/// <summary>実データ（research-data.json）を 1 回だけ読んで共有する。</summary>
public static class TestData
{
    private static readonly Lazy<ResearchData> Lazy = new(() => ResearchStore.Load(Path));

    public static string Path => ResearchStore.DefaultPath();

    public static ResearchData Real => Lazy.Value;

    /// <summary>検証用の小さなデータ。振る舞いだけを確かめたいときに使う。</summary>
    public static ResearchData Sample() => new()
    {
        Title = "サンプル",
        ReferenceDate = "2026-09-19",
        Groups =
        [
            new GroupItem { Code = "AAA", Name = "区分A", Count = 2, Target = "対象A", Description = "説明A" },
            new GroupItem { Code = "BBB", Name = "区分B", Count = 1, Target = "対象B", Description = "説明B" },
        ],
        Sources =
        [
            new SourceItem { Id = "S-01", Title = "Doc One", Updated = "2026-01-01", How = "本文取得", Url = "https://example.test/one", Reference = "参照A" },
            new SourceItem { Id = "S-02", Title = "Doc Two", Updated = "2026-02-02", How = "本文取得", Url = "https://example.test/two", Reference = "参照B" },
        ],
        Params =
        [
            new ParamItem
            {
                No = 1, Group = "AAA", GroupName = "区分A", Id = "AAA-001", Name = "TPM バージョン",
                Default = "—", Range = "2.0", Unit = "—", Scope = "端末",
                SourceIds = ["S-01"], Flags = [],
            },
            new ParamItem
            {
                No = 2, Group = "AAA", GroupName = "区分A", Id = "AAA-002", Name = "サポート外の構成",
                Default = "—", Range = "Legacy は非サポート", Unit = "—", Scope = "端末",
                SourceIds = ["S-01", "S-02"], Flags = ["非サポート"],
            },
            new ParamItem
            {
                No = 3, Group = "BBB", GroupName = "区分B", Id = "BBB-001", Name = "未確認の値",
                Default = "—", Range = "未確認", Unit = "日", Scope = "テナント",
                SourceIds = [], Flags = ["未確認"],
            },
        ],
        Chapters =
        [
            new Chapter
            {
                No = 1, Title = "第1章 はじめに", ShortTitle = "はじめに", Anchor = "c1",
                Blocks =
                [
                    new Block { Kind = "h3", Runs = [new Run { T = "1.1 目的" }] },
                    new Block { Kind = "p", Runs = [new Run { T = "TPM 2.0 が必要である。" }] },
                    new Block
                    {
                        Kind = "list", Ordered = false,
                        Items = [[new Run { T = "箇条書きの一項目" }]],
                    },
                    new Block
                    {
                        Kind = "table",
                        Head = [[new Cell { Runs = [new Run { T = "項目" }], Head = true }, new Cell { Runs = [new Run { T = "値" }], Head = true }]],
                        Rows = [[new Cell { Runs = [new Run { T = "メモリ" }] }, new Cell { Runs = [new Run { T = "4 GB 以上" }] }]],
                        Widths = [100, 0],
                    },
                    new Block
                    {
                        Kind = "warn",
                        Blocks = [new Block { Kind = "p", Runs = [new Run { T = "注意すべき事項。" }] }],
                    },
                ],
            },
        ],
    };
}
