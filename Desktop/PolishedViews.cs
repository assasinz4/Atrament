using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Platform.Storage;

namespace Atrament;

internal sealed partial class Shell
{
    private void OpenCommandPalette()
    {
        if (work == null || !Flush()) return;
        var win = Dialog09(L("Komut paleti", "Command palette"), 580, 460);
        var input = new TextBox
        {
            PlaceholderText = L("Komut veya sayfa adı yazın…", "Type a command or page title…"),
            PlaceholderForeground = Muted,
            FontSize = 15,
            Padding = new Thickness(12, 10)
        };
        var list = new ListBox { Background = Paper, BorderThickness = new Thickness(0) };

        var allActions = new List<(string Id,string Group,string Title,string Hint,Action Run)>();
        var commandGroup=L("Komutlar","Commands");
        var workspaceGroup=L("Çalışma alanı","Workspace");
        var pageGroup=L("Sayfalar","Pages");
        var recentGroup=L("Son kullanılanlar","Recent");
        foreach(var (id,cmd) in Commands())
            if(id!="palette")allActions.Add((id,commandGroup,cmd.Name,KeyFor(id),cmd.Run));
        void Extra(string id,string title,Action run)=>allActions.Add((id,workspaceGroup,title,"",run));
        Extra("atlas",t["Atlas"],AtlasMenuAction);
        Extra("shortcuts",L("Klavye kısayolları","Keyboard shortcuts"),ShortcutDialog);
        Extra("chart",L("Grafikler","Charts"),()=>Board(true));
        Extra("settings",t["updates"],UpdateDialog);
        foreach(var (label,run) in WorkspaceCommands())
        {
            if(label.Contains(KeyFor("palette")) || label==BatchCommandName())continue;
            // Only stable command identifiers are persisted, never page titles or search text.
            Extra("menu-"+run.Method.Name,label,run);
        }
        if(page is {ReadOnly:false})
        {
            Extra("embedBoard",L("Gömülü Kanban ekle","Embed live Kanban"),()=>EmbedBoardDialog(false));
            Extra("embedChart",L("Gömülü grafik ekle","Embed live chart"),()=>EmbedBoardDialog(true));
            Extra("diff",t["documentReview"],ReviewDialog);
            Extra("layout",t["design"],DesignDialog);
        }
        var docs=work.List().ToDictionary(p=>p.Id);
        string Folder(PageInfo doc)
        {
            var names=new Stack<string>();
            var visited=new HashSet<Guid>();
            while(doc.Parent is Guid parent && visited.Add(parent) && docs.TryGetValue(parent,out var next))
            {names.Push(DisplayName(next.Title));doc=next;}
            return names.Count==0?t["root"]:string.Join(" / ",names);
        }
        foreach(var p in docs.Values)
            allActions.Add((p.Id.ToString(),pageGroup,DisplayName(p.Title),Folder(p),()=>OpenTab(p.Id)));

        var count=Label("",12,Muted);
        var clear=ActionButton(L("Aramayı temizle","Clear search"),()=>{input.Text="";input.Focus();});
        var visible=allActions.Take(0).ToList();
        bool running=false;
        void Execute()
        {
            if(running || list.SelectedIndex<0 || list.SelectedIndex>=visible.Count)return;
            running=true;
            var action=visible[list.SelectedIndex];
            if(action.Group!=pageGroup)
            {
                recentActions.Remove(action.Id);recentActions.Insert(0,action.Id);
                if(recentActions.Count>8)recentActions.RemoveAt(8);
            }
            win.Close();
            Dispatcher.UIThread.Post(()=>Guard(action.Run));
        }
        void Refresh()
        {
            string q=input.Text?.Trim()??"";
            const StringComparison cmp=StringComparison.CurrentCultureIgnoreCase;
            var recent=recentDocs.Take(4).Select(id=>id.ToString()).Concat(recentActions.Take(4)).ToList();
            int Rank(string title,string id)=>q.Length==0?(recent.Contains(id)?0:1):
                title.Equals(q,cmp)?0:title.StartsWith(q,cmp)?1:2;
            var results=allActions.Where(a=>q=="" || a.Title.Contains(q,cmp) || a.Hint.Contains(q,cmp) || a.Group.Contains(q,cmp))
                .OrderBy(a=>Rank(a.Title,a.Id)).ThenBy(a=>q==""?recent.IndexOf(a.Id):0).ThenBy(a=>a.Group==pageGroup?2:a.Group==workspaceGroup?1:0).ToList();
            visible=results.Take(35).ToList();
            count.Text=visible.Count==0?L("Eşleşme yok","No matches"):
                $"{visible.Count} / {results.Count}"+(results.Count>35?L(" · Daha fazla sonuç için aramayı daraltın"," · Refine your search to see more"):"");
            clear.IsVisible=q.Length>0;
            list.Items.Clear();string group="";
            foreach(var a in visible)
            {
                var heading=q.Length==0 && recent.Contains(a.Id)?recentGroup:a.Group;
                var row=new StackPanel {Spacing=4};
                if(group!=heading){group=heading;row.Children.Add(Label(group,12,Accent,true));}
                var hint=Label(a.Hint,12,Muted);hint.MaxWidth=205;
                var name=Label(a.Title,14,Ink);
                row.Children.Add(GridOf("*,Auto","Auto",(name,0,0),(hint,1,0)));
                var item=new ListBoxItem{Content=row,HorizontalContentAlignment=HorizontalAlignment.Stretch};
                item.Resources["ListBoxItemSelectedBackground"]=Tint;
                ToolTip.SetTip(item,a.Title+"  "+a.Hint);
                int index=list.Items.Count;
                item.AddHandler(TappedEvent,(_,e)=>{list.SelectedIndex=index;e.Handled=true;Execute();},Avalonia.Interactivity.RoutingStrategies.Bubble,true);
                list.Items.Add(item);
            }
            if(visible.Count>0){list.SelectedIndex=0;list.ScrollIntoView(0);}
        }

        input.TextChanged += (_, _) => Refresh();
        input.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { win.Close(); e.Handled = true; }
            else if (e.Key == Key.Enter) { Execute(); e.Handled = true; }
            else if (e.Key == Key.Down && visible.Count > 0) { list.SelectedIndex = (list.SelectedIndex + 1) % visible.Count; e.Handled = true; }
            else if (e.Key == Key.Up && visible.Count > 0) { list.SelectedIndex = (list.SelectedIndex - 1 + visible.Count) % visible.Count; e.Handled = true; }
        };
        list.SelectionChanged+=(_,_)=>{if(list.SelectedIndex>=0)list.ScrollIntoView(list.SelectedIndex);};
        list.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Execute(); e.Handled = true; } else if (e.Key == Key.Escape) { win.Close(); e.Handled = true; } };

        win.Content = new Border
        {
            Padding = new Thickness(14), Background=Paper,
            Child = GridOf("*", "Auto,*,Auto", (input, 0, 0), (list, 0, 1),(GridOf("*,Auto","Auto",(count,0,0),(clear,1,0)),0,2))
        };
        win.Opened += (_, _) => { Refresh(); input.Focus(); };
        _ = win.ShowDialog(this);
    }

    private void OpenSlashMenu(TextBox box, int index)
    {
        if (page is not { ReadOnly: false } || index < 0 || index >= page.Blocks.Count) return;
        void ClearAnd(Action<int> run)
        {
            var blocks = page!.Blocks.ToArray();
            blocks[index] = blocks[index].Edit("");
            Changed(page with { Blocks = blocks });
            run(index);
        }
        var flyout = new MenuFlyout();
        void Add(string label, Action run)
        {
            var item = new MenuItem { Header = label };
            item.Click += (_, _) => Guard(run);
            flyout.Items.Add(item);
        }
        Add("#  " + L("Başlık 1", "Heading 1"), () => ClearAnd(i => Heading(i, 1)));
        Add("##  " + L("Başlık 2", "Heading 2"), () => ClearAnd(i => Heading(i, 2)));
        Add("☑  " + t["task"], () => ClearAnd(i => ConvertBlock(i, BlockTypes.Task)));
        Add("❞  " + t["quote"], () => ClearAnd(i => ConvertBlock(i, BlockTypes.Quote)));
        Add("</>  " + L("Kod bloğu", "Code block"), () => ClearAnd(i => SetBlock(i, page!.Blocks[i] with { Layout = (page.Blocks[i].Layout ?? new()) with { Fence = "text" } })));
        if (Enabled(Modules.Sheets))
            Add("⊞  " + t["sheet"], () => ClearAnd(i => { SetBlock(i, Block.New(BlockTypes.Sheet)); }));
        Add("📎  " + t["file"], () => ClearAnd(_ => AddFile(false)));
        Add("🎨  " + L("Tuval ve çizim", "Canvas and ink"), () => ClearAnd(i => CanvasDialog(i)));
        Add("▦  " + L("Gömülü Kanban", "Embedded Kanban"), () => EmbedBoardDialog(false,index));
        Add("📊  " + L("Gömülü Grafik", "Embedded Chart"), () => EmbedBoardDialog(true,index));
        flyout.ShowAt(box, true);
    }

    private void EmbedBoardDialog(bool chart,int? replace=null)
    {
        if (work == null || page is not { ReadOnly: false } || !Flush()) return;
        var names = work.Index().Entries.Values.SelectMany(x => x.Info.Facts).Where(Workspace.LaneField).Select(f => f.Name).Distinct().Order().ToArray();
        var prop = Box(names.FirstOrDefault() ?? L("Durum", "Status"));
        var lanes = Box(L("Yapılacak, Devam ediyor, Bitti", "To do, In progress, Done"));
        var filter = Box("");
        var chartMode = Choices([L("Çubuk", "Bar"), L("Çizgi", "Line"), L("Pasta", "Pie")]);
        var panel = new StackPanel { Spacing = 8, Children = { FieldRow(L("Özellik adı", "Property name"), prop), FieldRow(L("Filtre (opsiyonel)", "Filter (optional)"), filter) } };
        panel.Children.Add(chart ? FieldRow(L("Grafik türü", "Chart type"), chartMode) : FieldRow(L("Sütunlar (virgülle)", "Lanes (comma-separated)"), lanes));
        Form(chart ? L("Gömülü grafik ekle", "Embed live chart") : L("Gömülü Kanban ekle", "Embed live Kanban"), panel, () =>
        {
            if (string.IsNullOrWhiteSpace(prop.Text)) return false;
            var spec = new EmbeddedViewSpec(chart ? "chart" : "kanban", prop.Text.Trim(), lanes.Text ?? "", filter.Text ?? "", chartMode.SelectedIndex);
            if(replace is int at) SetBlock(at,spec.AsBlock() with {Id=page.Blocks[at].Id});
            else Insert(spec.AsBlock(), page.Blocks.Count);
            return true;
        });
    }

    private Control RenderEmbeddedView(EmbeddedViewSpec spec, int index)
    {
        var entries = work!.Index().Entries;
        var cards = work.List(View.Pages, spec.Filter ?? "").Where(x => !x.Folder && entries.ContainsKey(x.Id)).Select(x =>
        {
            var f = entries[x.Id].Info.Facts.Where(a => a.Name == spec.Property).ToList();
            return (item: x, lane: f.FirstOrDefault()?.Value ?? "", edit: !x.Locked && (f.Count == 0 || f.Count == 1 && Workspace.LaneField(f[0])));
        }).ToList();

        var emptyLabel = L("Atanmamış", "Unassigned");
        string LaneTitle(string s) => s == "" ? emptyLabel : s;
        Control content;
        if (spec.ViewType == "chart")
        {
            var data = cards.GroupBy(x => x.lane).Select(g => (LaneTitle(g.Key), (double)g.Count())).ToList();
            content = new ScrollViewer { MaxHeight = 420, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, Content = Plot(data, spec.ChartMode) };
        }
        else
        {
            var cols = Row(); cols.Spacing = 10; cols.VerticalAlignment = VerticalAlignment.Top;
            var laneNames = (spec.Lanes ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Concat(cards.Select(c => c.lane)).Prepend("").Distinct().ToList();
            foreach (var lane in laneNames)
            {
                var group = cards.Where(x => x.lane == lane).ToList();
                var stack = new StackPanel { Spacing = 6 };
                stack.Children.Add(Label($"{LaneTitle(lane).TakeText(20)}  ·  {group.Count}", 13, Accent, true));
                foreach (var c in group)
                {
                    var cardId = c.item.Id;
                    var open = ActionButton(DisplayName(c.item.Title).TakeText(20), () => OpenTab(cardId));
                    var move = ActionButton("⇄", () => { }, "expanded", true);
                    move.IsEnabled = c.edit && !page!.ReadOnly;
                    Menu(move, laneNames.Where(v => v != lane).Select(v => (LaneTitle(v), (Action)(() => Guard(() =>
                    {
                        if(!Flush())return;
                        work.MoveCard(cardId, spec.Property, lane, v);
                        if (page?.Id == cardId) page = work.Load(cardId);
                        ShowEditor(index);
                    })))).ToArray());
                    stack.Children.Add(new Border
                    {
                        Background = Paper, CornerRadius = new CornerRadius(5), Padding = new Thickness(4),
                        Child = GridOf("*,Auto", "Auto", (open, 0, 0), (move, 1, 0))
                    });
                }
                cols.Children.Add(new Border
                {
                    Background = Side, CornerRadius = new CornerRadius(8), Padding = new Thickness(8), Width = 200,
                    MinHeight = 140, VerticalAlignment = VerticalAlignment.Top, Child = stack
                });
            }
            content = new ScrollViewer { MaxHeight = 360, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, Content = cols };
        }

        var title = (spec.ViewType == "chart" ? L("Canlı Grafik", "Live Chart") : L("Canlı Kanban", "Live Kanban")) + "  ·  " + spec.Property + (string.IsNullOrWhiteSpace(spec.Filter) ? "" : "  ·  "+spec.Filter);
        var openFull = ActionButton(L("Tam pencere", "Full window"), () => Board(spec.ViewType == "chart",spec));
        var header = GridOf("*,Auto", "Auto", (Label(title, 13, Accent, true), 0, 0), (openFull, 1, 0));
        return new Border
        {
            Background = Paper, BorderBrush = Rule, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10), Margin = new Thickness(0, 6),
            Child = new StackPanel { Spacing = 8, Children = { header, content } }
        };
    }

    private void PurgeCurrentPage()
    {
        if (work == null || page is not { Trashed: true } current) return;
        var confirm = new CheckBox { Content = L("Bu sayfayı ve tüm bloklarını geri dönüşü olmadan sil", "Permanently delete this page and all its blocks") };
        Form(L("Kalıcı olarak sil", "Delete permanently"), new StackPanel { Spacing = 8, Children = { Label(DisplayName(current.Title), 15, Accent, true), confirm } }, () =>
        {
            if (confirm.IsChecked != true) return false;
            work.DeletePermanently(current.Id);
            tabs.Remove(current.Id);
            histories.Remove(current.Id);
            page = null;
            SelectView(View.Trash);
            status.Text = L("Sayfa kalıcı olarak silindi", "Page permanently deleted");
            return true;
        });
    }

    private void EmptyTrashDialog()
    {
        if (work == null || !Flush()) return;
        var trashed = work.List(View.Trash);
        if (trashed.Count == 0) { status.Text = L("Çöp kutusu zaten boş", "Trash is already empty"); return; }
        var confirm = new CheckBox { Content = L($"{trashed.Count} sayfayı kalıcı olarak sil", $"Permanently delete {trashed.Count} page(s)") };
        Form(L("Çöp kutusunu boşalt", "Empty trash"), new StackPanel { Spacing = 8, Children = { Label(L("Bu işlem geri alınamaz. Gerekirse önce yedek alın.", "This cannot be undone. Create a backup first if needed."), 13, Muted), confirm } }, () =>
        {
            if (confirm.IsChecked != true) return false;
            int removed = work.EmptyTrash();
            if (page?.Trashed == true) page = null;
            SelectView(View.Trash);
            status.Text = L($"{removed} sayfa kalıcı olarak silindi", $"Permanently deleted {removed} page(s)");
            return true;
        });
    }

    private void ChangePasswordDialog()=>WorkspaceDestination(true);

    private async void WorkspaceDestination(bool copy=false)
    {
        if(!Flush() || copy && work==null)return;
        var source=work;
        var dialog=Dialog09(copy?L("Kopya kaydet","Save copy"):t["create"],510,445);
        dialog.Name="WorkspaceDestination";
        var protect=new CheckBox {Name="ProtectWorkspace",IsChecked=copy,
            Content=copy?L("Kopyayı yeni parolayla şifrele","Encrypt copy with a new password"):CreateEncryptedName};
        var password=new TextBox {Name="NewPassword",PasswordChar='●',MaxLength=1024};
        var confirm=new TextBox {Name="RepeatPassword",PasswordChar='●',MaxLength=1024};
        var passBox=new StackPanel {Spacing=8,Children={
            FieldRow(L("Parola · en az 12 karakter","Password · at least 12 characters"),password),
            FieldRow(L("Parolayı doğrula","Confirm password"),confirm)}};
        var notice=Label("",13,Muted);notice.TextWrapping=TextWrapping.Wrap;
        var destination=new TextBox {Name="DestinationPath",PlaceholderText=L("Dosya konumu","File destination")};
        var error=Label("",13,Accent);error.TextWrapping=TextWrapping.Wrap;
        var save=ActionButton(t["save"],()=>{},primary:true);save.Name="ConfirmDestination";
        void Update()
        {
            bool secure=protect.IsChecked==true;
            passBox.IsVisible=secure;
            notice.Text=(copy?L("Özgün dosya değişmeyecek. ","The original will stay unchanged. "):"")+
                (secure?L("Dosyayı açmak için bu parola gerekir.","Keep this password to open the file."):
                L("Dosya şifresiz kaydedilecek.","The file will be saved without encryption."));
            if(!secure)password.Text=confirm.Text="";
        }
        protect.IsCheckedChanged+=(_,_)=>Update();Update();
        async Task Browse()
        {
            var picked=await dialog.StorageProvider.SaveFilePickerAsync(new(){
                Title=L("Konum seç","Choose location"),DefaultExtension="atrament",
                SuggestedFileName=copy?Path.GetFileNameWithoutExtension(source!.FilePath)+"-copy.atrament":"Atrament.atrament",
                FileTypeChoices=[new FilePickerFileType("Atrament"){Patterns=["*.atrament"]}]});
            if(picked?.TryGetLocalPath() is string path)destination.Text=path;
        }
        var browse=ActionButton(L("Konum seç…","Browse…"),async()=>{try{await Browse();}catch(Exception ex){error.Text=FriendlyError(ex.Message);}});
        save.Click+=async(_,_)=>{
            try
            {
                save.IsEnabled=false;
                var pass=protect.IsChecked==true?password.Text??"":null;
                if(pass!=null)
                {
                    if(pass!=confirm.Text){error.Text=L("Parolalar eşleşmiyor.","Passwords do not match.");return;}
                    try{Workspace.ValidateNewPassword(pass);}catch(ArgumentException){error.Text=L("En az 12 karakter kullanın.","Use at least 12 characters.");return;}
                }
                if(string.IsNullOrWhiteSpace(destination.Text))await Browse();
                if(!dialog.IsVisible || string.IsNullOrWhiteSpace(destination.Text))return;
                string path=destination.Text.Trim();
                if(!Path.IsPathFullyQualified(path)){error.Text=L("Tam dosya yolunu seçin.","Choose a full path.");return;}
                if(!path.EndsWith(".atrament",StringComparison.OrdinalIgnoreCase))path+=".atrament";
                if(File.Exists(path)){error.Text=t["exists"];return;}
                if(!Flush() || source!=work)return;
                if(copy)
                {
                    source!.ExportWithPassword(path,pass);
                    status.Text=t["saved"]+" · "+Path.GetFileName(path);
                    dialog.Close();
                }
                else
                {
                    var next=Workspace.Create(path,Path.GetFileNameWithoutExtension(path),pass);
                    dialog.Close();
                    SwitchWorkspace(next,true);
                }
            }
            catch(Exception ex){if(dialog.IsVisible)error.Text=FriendlyError(ex.Message);else Error(ex.Message);}
            finally{save.IsEnabled=true;}
        };
        var cancel=ActionButton(t["cancel"],dialog.Close);cancel.IsCancel=true;
        var buttons=Row(cancel,save);buttons.HorizontalAlignment=HorizontalAlignment.Right;
        dialog.Content=new ScrollViewer{Background=Paper,Content=new StackPanel{Spacing=12,Margin=new Thickness(22),Children={
            GridOf("*,Auto","Auto",(destination,0,0),(browse,1,0)),protect,notice,passBox,error,buttons}}};
        try{await dialog.ShowDialog(this);}finally{password.Text=confirm.Text="";}
    }

    private string BackupNowLabel=>L("Şimdi yedekle · son 5 kopya","Back up now · keep last 5");
    private string BackupListLabel=>L("Yedek geçmişi","Backup history");
    private void BackupList()
    {
        if(work==null)return;
        var files=work.BackupHistory();
        var win=Dialog09(BackupListLabel,540,410);
        var rows=new StackPanel{Margin=new Thickness(18),Spacing=10};
        rows.Children.Add(Label(files.Length==0?L("Henüz geçmişe kaydedilen bir yedek yok.","No rolling backups yet."):
            L("Son başarılı yedek · ","Last successful backup · ")+File.GetLastWriteTime(files[0]).ToString("g"),16,Ink,true));
        foreach(var file in files)
        {
            rows.Children.Add(Label($"{File.GetLastWriteTime(file):G}    ·    {new FileInfo(file).Length/1024d:N0} KB",13,Muted));
            rows.Children.Add(new TextBox{Text=file,IsReadOnly=true});
        }
        var note=Label(L("Eski sürümlerin yedekleri .backups klasöründe korunur.","Older backups remain in the .backups folder."),13,Muted);
        note.TextWrapping=TextWrapping.Wrap;rows.Children.Add(note);
        rows.Children.Add(ActionButton(BackupNowLabel,()=>{RollingBackupNow();win.Close();BackupList();}));
        win.Content=new ScrollViewer{Content=rows};_=win.ShowDialog(this);
    }

    private void RollingBackupNow()
    {
        if (work == null || !Flush()) return;
        var saved = work.RollingBackup(5);
        status.Text = L("Yedek alındı · ", "Backup saved · ") + File.GetLastWriteTime(saved).ToString("g");
    }

    private Control MatrixView(WorldIndex index, Action<Guid> go)
    {
        var kinds = index.Entries.Values.Select(e => e.Info.Kind).Where(k => k.Length > 0).Distinct().Order().ToList();
        var filter = Choices(kinds.Prepend(L("Tüm varlıklar", "All entities")));
        var host = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 460 };
        var needle=Box();needle.PlaceholderText=L("Sütun ara","Find column");
        int offset=0;
        var previous=ActionButton("←",()=>{});
        var next=ActionButton("→",()=>{});
        ToolTip.SetTip(previous,L("Önceki sütunlar","Previous columns"));ToolTip.SetTip(next,L("Sonraki sütunlar","Next columns"));
        var counter=Label("",12,Muted);
        previous.Click+=(_,_)=>{offset=Math.Max(0,offset-40);Render();};
        next.Click+=(_,_)=>{offset+=40;Render();};
        void Render()
        {
            var kind = filter.SelectedIndex <= 0 ? null : kinds[filter.SelectedIndex - 1];
            var matrix = AppearanceMatrix.Build(index,kind,needle.Text?.Trim(),offset);
            previous.IsEnabled=offset>0;next.IsEnabled=offset+40<matrix.TotalColumns;
            counter.Text=matrix.TotalColumns==0?"0 / 0":$"{offset+1}–{offset+matrix.Columns.Length} / {matrix.TotalColumns}";
            host.Offset=default;
            if (matrix.Scenes.Length == 0 || matrix.Columns.Length == 0)
            {
                host.Content = !string.IsNullOrWhiteSpace(needle.Text)?Label(L("Eşleşme yok","No results")):Label(L("Matris için Kitap/Bölüm/Sahne rolünde sayfalar ve bağlı varlıklar gerekir.", "Matrix requires pages with Book/Chapter/Scene roles and linked entities."), 13, Muted);
                return;
            }
            var grid = new Grid { ColumnSpacing = 1, RowSpacing = 1, Background = Rule, HorizontalAlignment = HorizontalAlignment.Left };
            grid.ColumnDefinitions.Add(new ColumnDefinition(170, GridUnitType.Pixel));
            grid.RowDefinitions.Add(new RowDefinition(34, GridUnitType.Pixel));
            var corner = new Border { Background = Side, Padding = new Thickness(6), Child = Label(L("Sahne \\ Varlık", "Scene \\ Entity"), 12, Muted, true) };
            grid.Children.Add(corner);
            for (int c = 0; c < matrix.Columns.Length; c++)
            {
                var col = matrix.Columns[c];
                grid.ColumnDefinitions.Add(new ColumnDefinition(110, GridUnitType.Pixel));
                var btn = ActionButton(DisplayName(col.Title).TakeText(14), () => go(col.Id));
                btn.FontSize = 12;ToolTip.SetTip(btn,DisplayName(col.Title));
                var hdr = new Border { Background = Side, Child = btn };
                Grid.SetColumn(hdr, c + 1);
                grid.Children.Add(hdr);
            }
            for (int r = 0; r < matrix.Scenes.Length; r++)
            {
                var scene = matrix.Scenes[r];
                grid.RowDefinitions.Add(new RowDefinition(34, GridUnitType.Pixel));
                var rowBtn = ActionButton($"{scene.Meta.Order} · {DisplayName(scene.Title).TakeText(18)}", () => go(scene.Id));
                rowBtn.FontSize = 12;
                var rh = new Border { Background = Side, Child = rowBtn };
                Grid.SetRow(rh, r + 1);
                grid.Children.Add(rh);
                for (int c = 0; c < matrix.Columns.Length; c++)
                {
                    var cell = matrix.Cells[r, c];
                    var text = !cell.Present ? "·" : cell.EarlySpoiler ? "⚠ " + cell.Labels.TakeText(10) : "✓ " + cell.Labels.TakeText(10);
                    var color = !cell.Present ? Muted : cell.EarlySpoiler ? Brush.Parse(dark ? "#FFAB9D" : "#B91C1C") : Accent;
                    var lbl = Label(text, 12, color, cell.Present);
                    lbl.HorizontalAlignment = HorizontalAlignment.Center;
                    var box = new Border { Background = cell.Present ? Tint : Paper, Padding = new Thickness(4), Child = lbl };
                    if (cell.Present) ToolTip.SetTip(box, cell.EarlySpoiler ? L("Erken spoiler uyarısı · ", "Early spoiler warning · ") + cell.Labels : cell.Labels);
                    Grid.SetRow(box, r + 1); Grid.SetColumn(box, c + 1);
                    grid.Children.Add(box);
                }
            }
            host.Content = grid;
        }
        filter.SelectionChanged += (_, _) => {offset=0;Render();};
        needle.TextChanged+=(_,_)=>{offset=0;Render();};
        Render();
        return new StackPanel { Spacing = 10, Children = { GridOf("Auto,*,Auto","Auto",(filter,0,0),(needle,1,0),(Row(previous,counter,next),2,0)), host } };
    }
}
