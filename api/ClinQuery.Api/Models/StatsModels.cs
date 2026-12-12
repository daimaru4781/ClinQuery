namespace ClinQuery.Api.Models;

// ---- 集計（POST /api/patients/stats） ----

public sealed record PatientStatsRequest(Criterion? Criteria);

public sealed class PatientStats
{
    public long Total { get; set; }
    public long Female { get; set; }
    public long Male { get; set; }

    /// <summary>年齢の中央値。該当者がいなければ null。</summary>
    public double? MedianAge { get; set; }

    /// <summary>10歳ごとの人数（男女別）。0〜9歳から90歳以上までの10区分を、人数0の区分も含めて返す。</summary>
    public IReadOnlyList<AgeBand> AgeBands { get; set; } = [];

    /// <summary>月ごとの受診。データ中の最新の受診月までの36か月分を、0件の月も含めて返す。</summary>
    public IReadOnlyList<MonthlyCount> Monthly { get; set; } = [];
}

public sealed class AgeBand
{
    /// <summary>区分の下限（0, 10, 20 … 90）。90 は「90歳以上」。</summary>
    public int From { get; set; }
    public long Female { get; set; }
    public long Male { get; set; }
}

public sealed class MonthlyCount
{
    /// <summary>"2024-03" の形。</summary>
    public string Month { get; set; } = "";

    /// <summary>その月に受診した患者の数（同じ人の複数回の受診は1人と数える）。</summary>
    public long Patients { get; set; }

    /// <summary>その月の受診の回数。</summary>
    public long Encounters { get; set; }
}

// ---- 検査値の分布（POST /api/patients/stats/observation） ----

public sealed record ObservationStatsRequest(Criterion? Criteria, string? Code);

/// <summary>
/// 抽出した患者それぞれの「いちばん新しい検査値」の分布。
/// 同じ人の値を何度も数えないよう、1人1つの値にしている。
/// </summary>
public sealed class ObservationStats
{
    public string Code { get; set; } = "";
    public string? Description { get; set; }
    public string? Units { get; set; }

    /// <summary>この検査の値がある患者の数。</summary>
    public int Patients { get; set; }

    public decimal? Min { get; set; }
    public decimal? Max { get; set; }
    public decimal? Median { get; set; }
    public IReadOnlyList<HistogramBin> Bins { get; set; } = [];
}

/// <summary>ヒストグラムの1本。From 以上 To 未満（最後の1本だけ To も含む）。</summary>
public sealed record HistogramBin(decimal From, decimal To, int Count);

// ---- CSV 出力（POST /api/patients/export） ----

public sealed record PatientExportRequest(
    Criterion? Criteria,
    IReadOnlyList<string>? Columns,
    string? SortBy = null,
    string? SortDir = null,
    ExportAnonymization? Anonymization = null);

// ---- CSV 出力時の匿名化（段階6-3） ----

/// <summary>患者ID の扱い。</summary>
public enum IdMode
{
    /// <summary>そのまま出す。</summary>
    Keep,

    /// <summary>行を並べ替えてから、P000001 からの連番を振る。1回きりの提供向き（同じ人でも出力のたびに番号が変わる）。</summary>
    Sequential,

    /// <summary>提供先ごとの鍵で作る仮ID。同じ提供先には同じ人が同じ仮ID になる（継続して提供するとき向き）。</summary>
    Pseudonym,
}

/// <summary>日付をどこまで出すか。</summary>
public enum DatePrecision
{
    Day,
    Month,
    Year,
}

/// <summary>年齢の出し方。</summary>
public enum AgeGrouping
{
    Exact,
    FiveYears,
    TenYears,
}

/// <param name="Recipient">提供先の名前（仮ID のときは必須。鍵を分けるのに使う）</param>
/// <param name="MinGroupSize">同じ属性の組み合わせの人がこの人数未満なら、その行を出力しない（k-匿名性の k）</param>
public sealed record ExportAnonymization(
    IdMode IdMode = IdMode.Keep,
    string? Recipient = null,
    DatePrecision DatePrecision = DatePrecision.Day,
    AgeGrouping AgeGrouping = AgeGrouping.Exact,
    int? MinGroupSize = null);
