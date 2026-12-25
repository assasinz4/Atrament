namespace Atrament;

internal enum InterfaceKind { Classic, Windows, Mac, Gnome, Plasma, Cinnamon }

internal sealed record InterfaceColors(string Paper,string Side,string Line,string Text,string Muted,string Accent,string Selection)
{
    public IBrush Brush(string color) => Avalonia.Media.Brush.Parse(color);
}

internal sealed record InterfaceDesign(InterfaceKind Kind, string Name, string Turkish, string English,
    InterfaceColors Light, InterfaceColors Dark, string Font, double Radius, double ActionHeight, double IconSize,
    double HeaderHeight, double TabHeight, double ReadingMargin, double TitleSize)
{
    public InterfaceColors Colors(bool dark) => dark ? Dark : Light;

    public static readonly InterfaceDesign[] All =
    [
        new(InterfaceKind.Classic,"Atrament Classic","Özgün Atrament düzeni ve yazma alanı.","The original Atrament layout and writing surface.",
            new("#FFFEFA","#F3F2EE","#DFDFDA","#242735","#606570","#325B9B","#DEE9FA"),
            new("#1B1D21","#141619","#303339","#EEEEEF","#A5AAB5","#A7C6FA","#27364C"),"",6,32,20,50,42,36,33),
        new(InterfaceKind.Windows,"Windows Fluent","Simge şeridi, sekmeli belge alanı ve komut çubuğu.","An icon rail, document tabs and a command bar.",
            new("#FFFFFF","#F3F5F9","#DBE1E9","#192334","#505D72","#1755A5","#DCEAFF"),
            new("#202632","#191E29","#343F52","#F0F4FA","#AEBAD0","#A8CAFF","#293F60"),"Segoe UI",8,32,18,49,40,39,34),
        new(InterfaceKind.Mac,"macOS","Gruplu kaynak listesi ve pencere boyunca uzanan araç çubuğu.","A grouped source list and a unified window toolbar.",
            new("#FFFFFF","#ECEEF2","#D6DAE1","#20242C","#535D6D","#225DAC","#D8E7FA"),
            new("#22252B","#272B34","#3D4350","#F4F4F8","#B6BECA","#A6CAFF","#35496A"),"SF Pro Text",7,30,17,54,33,45,34),
        new(InterfaceKind.Gnome,"GNOME","Ortalanmış başlık, görünüm seçici ve sade eylemler.","A centered header, view switcher and compact actions.",
            new("#FFFFFF","#F2F3F5","#D9DCE3","#242633","#51576A","#24589B","#DDEBFA"),
            new("#23242A","#2C2F37","#474B56","#F5F5F7","#BAC0CF","#A5C6FB","#3B4E68"),"Adwaita Sans",10,34,18,54,37,38,32),
        new(InterfaceKind.Plasma,"KDE Plasma","Menü çubuğu, sık kullanılan komutlar ve yoğun bölmeler.","A menu bar, frequent commands and compact panes.",
            new("#FCFDFF","#EAF0F5","#CAD4DF","#212C38","#4F5F70","#215789","#DBE9F7"),
            new("#232A34","#1B232D","#3B495C","#F0F5FC","#BAC8D7","#99C8F7","#30465D"),"Noto Sans",4,28,17,39,32,29,30),
        new(InterfaceKind.Cinnamon,"Cinnamon","Geleneksel menü, sık kullanılan dosya işlemleri ve klasör ağacı.","A traditional menu, file actions and a folder tree.",
            new("#FFFEFA","#EFF2E8","#D1D9C7","#282E25","#505C49","#3F662D","#DFEBD6"),
            new("#242922","#1D241C","#3C4838","#EDF3E8","#B4C1AC","#B4DDA0","#354730"),"Noto Sans",4,30,17,40,36,33,31)
    ];

    public static InterfaceDesign Get(InterfaceKind kind) => All.FirstOrDefault(item=>item.Kind==kind)??All[0];

    public static InterfaceKind[] Recommendations(bool windows,bool mac,bool linux,string desktops)
    {
        if(windows)return [InterfaceKind.Windows,InterfaceKind.Classic];
        if(mac)return [InterfaceKind.Mac,InterfaceKind.Classic];
        if(linux)
        {
            if(desktops.Contains("cinnamon",StringComparison.OrdinalIgnoreCase))return [InterfaceKind.Cinnamon,InterfaceKind.Classic];
            if(desktops.Contains("kde",StringComparison.OrdinalIgnoreCase) || desktops.Contains("plasma",StringComparison.OrdinalIgnoreCase))
                return [InterfaceKind.Plasma,InterfaceKind.Classic];
            if(desktops.Contains("gnome",StringComparison.OrdinalIgnoreCase) || desktops.Contains("unity",StringComparison.OrdinalIgnoreCase))
                return [InterfaceKind.Gnome,InterfaceKind.Classic];
            return [InterfaceKind.Classic,InterfaceKind.Gnome];
        }
        return [InterfaceKind.Classic];
    }

    public static InterfaceKind[] RecommendedForHost() => Recommendations(OperatingSystem.IsWindows(),OperatingSystem.IsMacOS(),
        OperatingSystem.IsLinux(),string.Join(" ",new[]{"XDG_CURRENT_DESKTOP","XDG_SESSION_DESKTOP","DESKTOP_SESSION"}
            .Select(Environment.GetEnvironmentVariable)));
}

