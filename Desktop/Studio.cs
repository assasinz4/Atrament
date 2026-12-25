using Avalonia.Input;
using Avalonia.Interactivity;
namespace Atrament;
internal sealed partial class Shell
{
    private string L(string tr,string en)=>prefs.Language=="tr"?tr:en;
    private StackPanel FieldRow(string name,Control field)=>new(){Spacing=4,Children={Label(name,12,Muted,true),field}};
    private Window Dialog09(string name,int w=860,int h=620)=>new(){Title=name,Width=w,Height=h,MinWidth=420,MinHeight=310,
        Background=Paper,Foreground=Ink,FontFamily=InterfaceFont,RequestedThemeVariant=RequestedThemeVariant,WindowStartupLocation=WindowStartupLocation.CenterOwner};
    private Button StudioMenu()
    {
        var compact=Design.Kind is InterfaceKind.Mac or InterfaceKind.Gnome;
        var menu=compact?ActionButton(L("Araçlar","Tools"),()=>{},"more",true):
            ActionButton(L("Araçlar  ⌄","Tools  ⌄"),()=>{});
        var items=new List<(string,Action)> {
            (L("Komut paleti","Command palette")+"    "+KeyFor("palette"),OpenCommandPalette),
            (L("Sayfada bul","Find on page")+"    "+KeyFor("find"),()=>FindOpen()),
            (L("Yer imleri ve hatırlatıcılar","Bookmarks and reminders"),PinList),
            (LinkMapName+"    "+KeyFor("linkMap"),()=>LinkMap()),
            (L("Aramayı kaydet","Bookmark search"),()=>PinDialog(null,false)),
            ("Kanban",()=>Board(false)),(L("Grafikler","Charts"),()=>Board(true)),
            (L("Klavye kısayolları","Keyboard shortcuts"),ShortcutDialog)};
        if(page!=null)
        {
            items.Insert(3,(L("Hatırlatıcı ekle","Set reminder"),()=>PinDialog(activeBlock,true)));
            items.Insert(4,(L("Sayfalı görünüm","Paged view"),Paged));
            if(!page.ReadOnly){
                items.Insert(5,(L("Tuval ve çizim","Canvas and ink"),()=>CanvasDialog(activeBlock)));
                items.Insert(6,(L("Gömülü Kanban ekle","Embed live Kanban"),()=>EmbedBoardDialog(false)));
                items.Insert(7,(L("Gömülü grafik ekle","Embed live chart"),()=>EmbedBoardDialog(true)));
                if(OperatingSystem.IsWindows()) items.Insert(8,(L("Ses kaydı","Audio recorder"),RecordSound));
                items.Add((L("Kaynakça oluştur","Generate bibliography"),Bibliography));
                items.Add((L("Paragraf ve dipnot","Paragraph and footnote"),()=>ParagraphDialog(activeBlock)));
            }
        }
        Menu(menu,items.Select(i=>(i.Item1,(Action)(()=>Guard(i.Item2)))).ToArray());return menu;
    }
    private Dictionary<string,(string Name,string Key,Action Run)> Commands()=>new()
    {
        ["reopen"]=(L("Kapatılan sekmeyi aç","Reopen closed tab"),"Ctrl+Shift+T",ReopenTab),
        ["palette"]=(L("Komut paleti","Command palette"),"Ctrl+Shift+P",OpenCommandPalette),
        ["linkMap"]=(LinkMapName,OperatingSystem.IsMacOS()?"Ctrl+Alt+G":"Ctrl+G",()=>LinkMap()),
        ["link"]=(L("İç bağlantı ekle","Insert internal link"),"Ctrl+L",AddNoteLink),
        ["markdown"]=(L("Markdown kaynağı","Markdown source"),"Ctrl+Shift+M",ToggleMarkdown),
        ["find"]=(L("Sayfada bul","Find on page"),"Ctrl+F",()=>FindOpen()),
        ["search"]=(t["search"],"Ctrl+K",FocusWorkspaceSearch),
        ["new"]=(t["new"],"Ctrl+N",()=>NewPage()),["batch"]=(L("Toplu işlemler","Batch actions"),OperatingSystem.IsMacOS()?"Ctrl+Shift+H":"Ctrl+H",BatchDialog),
        ["save"]=(t["save"],"Ctrl+S",()=>Flush()),["focus"]=(L("Odak modu","Focus mode"),"F11",ToggleFocus),
        ["pins"]=(L("Yer imleri","Bookmarks"),"Ctrl+Shift+D",PinList),
        ["pin"]=(L("Yer imi ekle","Bookmark block"),"Ctrl+D",()=>PinDialog(activeBlock,false)),
        ["board"]=("Kanban","Ctrl+Shift+K",()=>Board(false)),["print"]=(L("Sayfalı görünüm","Paged view"),"Ctrl+P",Paged),
        ["canvas"]=(L("Tuval","Canvas"),"Ctrl+Shift+G",()=>CanvasDialog(activeBlock)),
        ["paragraph"]=(L("Paragraf","Paragraph"),"Ctrl+Alt+P",()=>ParagraphDialog(activeBlock)),
        ["clip"]=("Web Clipper","Ctrl+Shift+L",ClipPage)
    };
    private static KeyModifiers PrimaryModifier=>OperatingSystem.IsMacOS()?KeyModifiers.Meta:KeyModifiers.Control;
    private static string HostShortcut(string gesture)=>OperatingSystem.IsMacOS()?gesture.Replace("Ctrl+","Meta+",StringComparison.OrdinalIgnoreCase):gesture;
    private string BatchCommandName()=>L("Toplu işlemler","Batch actions")+" · "+KeyFor("batch");
    private string ShortcutFor(string id)=>HostShortcut(prefs.Shortcuts?.GetValueOrDefault(id)??Commands()[id].Key);
    private string KeyFor(string id)=>OperatingSystem.IsMacOS()?ShortcutFor(id).Replace("Meta+","⌘+",StringComparison.OrdinalIgnoreCase):ShortcutFor(id);
    private string HostShortcutLabel(string label)=>OperatingSystem.IsMacOS()?label.Replace("Ctrl+","⌘+",StringComparison.Ordinal):label;
    private void ShortcutDialog()
    {
        var panel=new StackPanel();var inputs=new Dictionary<string,TextBox>();var commands=Commands();
        panel.Children.Add(ActionButton(L("Varsayılanları getir","Restore defaults"),()=>{foreach(var (key,box) in inputs)box.Text=HostShortcut(commands[key].Key);}));
        foreach(var (id,c) in commands)
        {
            var input=Box(ShortcutFor(id));inputs.Add(id,input);
            panel.Children.Add(GridOf("*,158","Auto",(Label(c.Name,13,Ink),0,0),(input,1,0)));
        }
        Form(L("Klavye kısayolları","Keyboard shortcuts"),panel,()=>{
            var result=new Dictionary<string,string>();
            var used=new HashSet<KeyGesture>("Ctrl+A Ctrl+C Ctrl+V Ctrl+X Ctrl+Z Ctrl+Y Ctrl+B Ctrl+I Ctrl+U Ctrl+O Ctrl+W Ctrl+Q Ctrl+J Ctrl+Tab Ctrl+Enter Ctrl+Shift+Z Ctrl+Shift+Tab Alt+F4".Split(' ').Select(key=>KeyGesture.Parse(HostShortcut(key))));
            foreach(var (id,box) in inputs){
                var gesture=KeyGesture.Parse(HostShortcut(box.Text??""));
                if(gesture.Key==Key.None || (!gesture.KeyModifiers.HasFlag(PrimaryModifier) && gesture.Key is not (>=Key.F1 and <=Key.F12))
                    || !used.Add(gesture) || OperatingSystem.IsMacOS() && gesture.KeyModifiers.HasFlag(KeyModifiers.Control) ||
                    gesture.KeyModifiers==(PrimaryModifier|KeyModifiers.Alt)&&gesture.Key is >=Key.D1 and <=Key.D6)
                    throw new ArgumentException(L("Çakışan veya geçersiz tuş · ","Reserved or invalid shortcut · ")+box.Text);
                result.Add(id,OperatingSystem.IsMacOS()?HostShortcut(box.Text!.Trim()).Replace("Meta+","Ctrl+",StringComparison.OrdinalIgnoreCase):box.Text!.Trim());
            }
            SetPrefs(prefs with {Shortcuts=result});return true;
        });
    }
    private void StudioKeys(object? sender,KeyEventArgs e)
    {
        if(work==null||e.Handled)return;
        if(picking!=null){Guard(()=>PickKey(e));if(e.Handled)return;}
        if(findPanel.IsVisible && e.Key==Key.Escape){CloseFind();e.Handled=true;return;}
        if(e.KeyModifiers.HasFlag(PrimaryModifier)||e.Key is >=Key.F1 and <=Key.F12)
        {
            foreach(var (id,c) in Commands())
            {
                if(!KeyGesture.Parse(HostShortcut(prefs.Shortcuts?.GetValueOrDefault(id)??c.Key)).Matches(e))continue;
                e.Handled=true;Guard(c.Run);return;
            }
            if(!InSource && e.KeyModifiers==(PrimaryModifier|KeyModifiers.Alt)&&e.Key is >=Key.D1 and <=Key.D6 && fields.Any(f=>f.IsFocused))
            {e.Handled=true;Guard(()=>Heading(activeBlock,1+(int)e.Key-(int)Key.D1));return;}
        }
        if(!InSource)RangeKeys(e);
    }

    private Border findPanel=new(){IsVisible=false};
    private TextBox? findInput;
    private TextBox? lastMatch;
    private void CloseFind(){findPanel.IsVisible=false;findInput=null;if(lastMatch!=null)lastMatch.Focus();else if(page!=null&&activeBlock<fields.Count)fields[activeBlock].Focus();}
    private void FindOpen(string? query=null)
    {
        if(MapActive && mapTab?.Search is {} filter){filter.Focus();filter.SelectAll();return;}
        if(page==null)return;
        ClearRange();
        restoreToken++;
        var input=Box();findInput=input;lastMatch=null;
        input.PlaceholderText=L("Sayfada bul","Find on page");
        var counter=Label("",12,Muted);int at=-1;
        void Locate(int step)
        {
            if(page==null || findInput!=input)return;
            var q=input.Text??"";
            var results=new List<(TextBox Box,int Index,int Offset)>();
            void Read(TextBox box,int index){
                if(q=="" || box.Text is not string value)return;
                for(int start=0;start<=value.Length-q.Length;){
                    int offset=value.IndexOf(q,start,StringComparison.OrdinalIgnoreCase);
                    if(offset<0)break;
                    results.Add((box,index,offset));start=offset+q.Length;
                }
            }
            Read(titleBox,-1);
            for(int i=0;i<fields.Count;i++)if(page.Blocks[i].Kind is not (BlockTypes.Query or BlockTypes.Sheet))Read(fields[i],i);
            int n=results.Count;
            if(n==0){counter.Text="0 / 0";at=-1;if(lastMatch!=null)lastMatch.SelectionStart=lastMatch.SelectionEnd;lastMatch=null;return;}
            at=step==0?0:(at+step+n)%n;
            counter.Text=$"{at+1} / {n}";
            var (box,index,pos)=results[at];
            foreach(var f in fields.Prepend(titleBox))if(f!=box && f.SelectionStart!=f.SelectionEnd)f.SelectionStart=f.SelectionEnd;
            lastMatch=box;if(index>=0)activeBlock=index;
            box.ClearSelectionOnLostFocus=false;box.SelectionStart=pos;box.SelectionEnd=Math.Min(pos+q.Length,box.Text?.Length??0);
            box.BringIntoView();Dispatcher.UIThread.Post(()=>{if(input==findInput)box.BringIntoView();},DispatcherPriority.Loaded);
        }
        input.TextChanged+=(_,_)=>Locate(0);
        input.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){Locate(e.KeyModifiers.HasFlag(KeyModifiers.Shift)?-1:1);e.Handled=true;}};
        var actions=Row(counter,ActionButton("↑",()=>Locate(-1)),ActionButton("↓",()=>Locate(1)),ActionButton(t["close"],CloseFind,"close",true));
        findPanel.Child=GridOf("*,Auto","Auto",(input,0,0),(actions,1,0));findPanel.IsVisible=true;
        input.Text=query??(fields.ElementAtOrDefault(activeBlock)?.SelectedText??"");
        input.Focus();input.SelectAll();Locate(0);
    }
    private void PinDialog(int? index,bool alarm)
    {
        if(work==null || !Flush() || index!=null&&page==null)return;
        var block=index.HasValue?page!.Blocks.ElementAtOrDefault(index.Value):null;
        var q=search.Text??"";
        var name=Box(block==null?q:DisplayName(page!.Title)+" · "+block.Text.ReplaceLineEndings(" ")[..Math.Min(block.Text.ReplaceLineEndings(" ").Length,48)]);
        var when=Box(DateTime.Now.AddHours(1).ToString("yyyy-MM-dd HH:mm"));
        var panel=new StackPanel {Children={Input("name",name)}};
        var term=Box(q);
        if(block==null)panel.Children.Add(FieldRow("title:  type:  path:  tag:  has:  text:  property:",term));
        if(alarm)panel.Children.Add(FieldRow("yyyy-MM-dd HH:mm",when));
        Form(alarm?L("Hatırlatıcı","Reminder"):L("Yer imi","Bookmark"),panel,()=>{
            DateTime date=default;
            if(alarm&&(!DateTime.TryParse(when.Text,out date)||date<=DateTime.Now))throw new ArgumentException(L("İleri bir saat seçin","Choose a future time"));
            work.Pin(new(Guid.NewGuid(),name.Text??"",block==null?null:page!.Id,block?.Id,block==null?term.Text:null,alarm?date:null,view));
            status.Text="✓ "+name.Text;return true;
        });
    }
    private void PinList()
    {
        if(work==null||!Flush())return;
        var win=Dialog09(L("Yer imleri ve hatırlatıcılar","Bookmarks and reminders"),580,460);
        var list=new StackPanel {Spacing=8,Margin=new Thickness(20)};
        foreach(var p in work.Pins())
        {
            var go=ActionButton((p.Due?.ToString("g")+"  ")+p.Name,()=>{
                win.Close();
                if(p.Page is Guid id)Jump(new(id,p.Block??Guid.Empty));
                else {view=p.View;focusMode=collapsed=false;if(Bounds.Width<1050)inspectorOpen=false;Draw();search.Text=p.Search;search.Focus();}
            });
            var row=GridOf("*,Auto","Auto",(go,0,0));
            var remove=ActionButton(t["remove"],()=>{work.Unpin(p.Id);list.Children.Remove(row);},"close",true);
            Grid.SetColumn(remove,1);row.Children.Add(remove);list.Children.Add(row);
        }
        if(list.Children.Count==0)list.Children.Add(Label(t["none"],15,Muted));
        win.Content=new ScrollViewer {Content=list};_=win.ShowDialog(this);
    }
    private readonly DispatcherTimer reminderTimer=new(){Interval=TimeSpan.FromSeconds(10)};
    private readonly HashSet<Guid> announced=[];
    private void InstallStudio()
    {
        reminderTimer.Tick+=(_,_)=>Guard(()=>{
            if(work==null || !IsEnabled || banner.IsVisible)return;
            var due=work.Pins(DateTime.Now).FirstOrDefault(x=>!announced.Contains(x.Id));
            if(due==null)return;
            announced.Add(due.Id);message.Text=L("Hatırlatıcı · ","Reminder · ")+due.Name+"   "+due.Due?.ToString("g");
            banner.IsVisible=true;
        });
        Opened+=(_,_)=>reminderTimer.Start();
        Closed+=(_,_)=>reminderTimer.Stop();
        AddHandler(TextInputEvent,(_,e)=>{if(selection!=null&&page?.ReadOnly==false && fields.Any(f=>f.IsFocused) && !string.IsNullOrEmpty(e.Text))
            {e.Handled=true;Guard(()=>ReplaceRange(e.Text));}},RoutingStrategies.Tunnel);
    }
}
