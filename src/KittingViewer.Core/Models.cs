namespace KittingViewer.Core;

/// <summary>段落・セル内の文字列の一区切り。太字と等幅（code）の指定を持つ。</summary>
public sealed class Run
{
    /// <summary>データ生成側が段落内改行に使っている印。</summary>
    public const char BreakMark = '\u000b';

    public string T { get; set; } = string.Empty;
    public bool B { get; set; }
    public bool C { get; set; }

    /// <summary>ランを連結する。改行の印は改行文字に戻す。</summary>
    public static string Join(IEnumerable<Run>? runs) =>
        runs is null ? string.Empty : string.Concat(runs.Select(r => r.T)).Replace(BreakMark, '\n');

    /// <summary>検索・一覧表示用に 1 行へ潰した文字列。</summary>
    public static string Plain(IEnumerable<Run>? runs) =>
        Join(runs).Replace('\n', ' ').Replace("  ", " ").Trim();
}

/// <summary>表のセル。</summary>
public sealed class Cell
{
    public List<Run> Runs { get; set; } = new();
    public bool Head { get; set; }
    public int Span { get; set; } = 1;
    public string Text => Run.Join(Runs);
}

/// <summary>章の中の 1 ブロック。kind で見出し・段落・箇条書き・表・注意枠を区別する。</summary>
public sealed class Block
{
    public string Kind { get; set; } = string.Empty;
    public List<Run>? Runs { get; set; }
    public bool Ordered { get; set; }
    public List<List<Run>>? Items { get; set; }
    public List<List<Cell>>? Head { get; set; }
    public List<List<Cell>>? Rows { get; set; }
    public List<int>? Widths { get; set; }
    public List<Block>? Blocks { get; set; }
    public string? Anchor { get; set; }

    public string Text => Core.Run.Join(Runs);
}

public sealed class Chapter
{
    public int No { get; set; }
    public string Anchor { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string ShortTitle { get; set; } = string.Empty;
    public List<Block> Blocks { get; set; } = new();

    /// <summary>章内の節見出し（h3）の一覧。</summary>
    public IEnumerable<Block> Sections => Blocks.Where(b => b.Kind == "h3");
}

public sealed class ParamItem
{
    public int No { get; set; }
    public string Group { get; set; } = string.Empty;
    public string GroupName { get; set; } = string.Empty;
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Default { get; set; } = string.Empty;
    public string Range { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public string Scope { get; set; } = string.Empty;
    public List<string> SourceIds { get; set; } = new();
    public List<string> Flags { get; set; } = new();

    public string FlagText => string.Join("／", Flags);
    public string SourceText => string.Join("／", SourceIds);

    /// <summary>検索対象にする全文。</summary>
    public string Haystack =>
        string.Join(' ', Id, Name, Default, Range, Unit, Scope, Group, GroupName, FlagText, SourceText);
}

public sealed class SourceItem
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Updated { get; set; } = string.Empty;
    public string How { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string Reference { get; set; } = string.Empty;

    public string Haystack => string.Join(' ', Id, Title, Updated, How, Url, Reference);
}

public sealed class GroupItem
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int Count { get; set; }
    public string Target { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;

    public string Display => $"{Code}｜{Name}";
}

public sealed class MetaItem
{
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
}

public sealed class DocItem
{
    public string No { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
}

/// <summary>調査結果ひとまとめ。research-data.json の中身。</summary>
public sealed class ResearchData
{
    public string Title { get; set; } = string.Empty;
    public List<DocItem> Documents { get; set; } = new();
    public List<MetaItem> Meta { get; set; } = new();
    public List<GroupItem> Groups { get; set; } = new();
    public List<Chapter> Chapters { get; set; } = new();
    public List<ParamItem> Params { get; set; } = new();
    public List<SourceItem> Sources { get; set; } = new();
    public string GeneratedFrom { get; set; } = string.Empty;
    public string ReferenceDate { get; set; } = string.Empty;

    public SourceItem? FindSource(string id) =>
        Sources.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase));

    public ParamItem? FindParam(string id) =>
        Params.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));

    public Chapter? FindChapter(int no) => Chapters.FirstOrDefault(c => c.No == no);

    public GroupItem? FindGroup(string code) =>
        Groups.FirstOrDefault(g => string.Equals(g.Code, code, StringComparison.OrdinalIgnoreCase));
}
