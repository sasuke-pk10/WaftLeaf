using Avalonia.Media;

namespace WaftLeaf.App.Paper;

public sealed record PaperTone(Color Front, Color Back, Color Ink, Color Faint, Color Edge, Color Rib)
{
    public static PaperTone Parse(string front, string back, string ink, string faint, string edge, string rib) =>
        new(Color.Parse(front), Color.Parse(back), Color.Parse(ink), Color.Parse(faint), Color.Parse(edge), Color.Parse(rib));
}

/// <summary>紙の色。Key は保存ファイルに残るので変えない。</summary>
public sealed record PaperKind(string Key, string Name, PaperTone Light, PaperTone Dark)
{
    public PaperTone Tone(bool dark) => dark ? Dark : Light;
}

public static class Papers
{
    public static readonly IReadOnlyList<PaperKind> All =
    [
        new("wakaba", "若葉", PaperTone.Parse("#E4F0D8", "#D3E3C4", "#1D2C1A", "#475A44", "#C6D3BB", "#2C6245"),
            PaperTone.Parse("#284D31", "#35603F", "#EBF7EC", "#B4D5BA", "#4F6F56", "#8CD69E")),
        new("icho", "銀杏", PaperTone.Parse("#FCF0C2", "#EFE0AA", "#30260D", "#62532B", "#DBD0A6", "#7A5E18"),
            PaperTone.Parse("#6B5826", "#7C6732", "#FDF6E3", "#ECE0BC", "#88784C", "#F0D278")),
        new("usubeni", "薄紅", PaperTone.Parse("#FBE3DF", "#EED2CC", "#381C19", "#6B4742", "#DCC3BF", "#964135"),
            PaperTone.Parse("#5E2B32", "#723A42", "#FCF0F0", "#E2B8BC", "#7E5258", "#EC969E")),
        new("tsuyukusa", "露草", PaperTone.Parse("#DFEEF7", "#C6DCEB", "#152836", "#445B6B", "#BFCED8", "#2A5C75"),
            PaperTone.Parse("#244E6D", "#326082", "#ECF5FC", "#B6D4EA", "#4C6F8A", "#7CC4EE")),
        new("yogiri", "夜霧", PaperTone.Parse("#E3DCF2", "#CFC6E6", "#231E38", "#4E4668", "#C4BED4", "#4D3E82"),
            PaperTone.Parse("#392D5C", "#4A3C72", "#F1EEFC", "#C5BCE2", "#61577F", "#B5A4EE")),
        new("kasumi", "霞", PaperTone.Parse("#FAF9F5", "#EFECE3", "#222521", "#5A605A", "#DADAD5", "#2C6245"),
            PaperTone.Parse("#555450", "#64635E", "#F6F5F0", "#D4D2CA", "#757470", "#96CFA8")),
    ];

    public static PaperKind Get(string? key) => All.FirstOrDefault(p => p.Key == key) ?? All[0];

    /// <summary>並びで次の紙。最後の次は最初に戻る。</summary>
    public static PaperKind After(string? key) => All[(All.ToList().FindIndex(p => p.Key == key) + 1) % All.Count];
}
