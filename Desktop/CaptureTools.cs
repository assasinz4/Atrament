using System.Runtime.InteropServices;
using System.Text;
using Avalonia.Input.Platform;
namespace Atrament;
internal sealed partial class Shell
{
    private async void ClipPage()
    {
        if(work==null||!Flush())return;
        var workspace=work;var current=page;
        try{
            var raw=await Clipboard!.TryGetTextAsync()??"";
            if(work!=workspace||current!=page)return;
            var title=Box();var address=Box();var content=Box();content.AcceptsReturn=true;
            content.TextWrapping=TextWrapping.Wrap;content.MinHeight=170;content.MaxHeight=230;
            var rich=new Fragment();
            var parts=raw.ReplaceLineEndings("\n").Split('\n',4);
            if(parts.Length==4&&parts[0]=="AtramentClip/1"){
                title.Text=parts[1];address.Text=parts[2];rich=Interchange.Html(parts[3]);
            }else{
                var bytes=await Clipboard!.TryGetValueAsync(HtmlFormat);
                if(work!=workspace||current!=page)return;
                if(bytes!=null){
                    var html=Encoding.UTF8.GetString(bytes);
                    address.Text=html.ReplaceLineEndings("\n").Split('\n').FirstOrDefault(x=>x.StartsWith("SourceURL:"))?[10..].Trim()??"";
                    rich=await ReadClip(false);
                }
            }
            if(work!=workspace||current!=page)return;
            var text=rich.Blocks.Count>0?string.Join("\n",rich.Blocks.Select(x=>x.Text)):raw;
            content.Text=text;
            if(string.IsNullOrWhiteSpace(title.Text))title.Text=text.Split('\n')[0].TakeText(64);
            var append=new CheckBox{Content=L("Açık sayfaya ekle","Append to current page"),IsEnabled=page is {ReadOnly:false}};
            var hint=Label(L("Tarayıcıdan kopyalayın veya Atrament Clipper kullanın. Metni değiştirirseniz düz metin kaydedilir.","Copy in your browser or use Atrament Clipper. Editing the preview saves plain text."),13,Muted);
            hint.TextWrapping=TextWrapping.Wrap;
            Form("Web Clipper",new StackPanel {Children={hint,FieldRow(L("Başlık","Title"),title),FieldRow("URL",address),content,append}},()=>{
                if(work!=workspace||page!=current||string.IsNullOrWhiteSpace(content.Text)||!Flush())return false;
                var source=address.Text?.Trim()??"";
                if(source!=""&&(!UrlSpan.Safe(source)||new Uri(source).Scheme=="mailto"))throw new InvalidDataException("URL");
                if(content.Text!=text||rich.Blocks.Count==0){
                    rich=new Fragment();
                    foreach(var line in content.Text.ReplaceLineEndings("\n").Split('\n'))rich.Blocks.Add(Block.New() with {Text=line});
                }
                var blocks=rich.Blocks.ToList();
                if(source!="")blocks.Insert(0,Block.New() with {Text=source,Urls=[new(0,source.Length,source)],Layout=new(Citation:title.Text+" · "+source)});
                if(append.IsChecked==true&&page is {ReadOnly:false}){
                    var previous=page;page=work.Import(page with {Blocks=[..page.Blocks,..blocks]},rich);CurrentHistory.Record(previous);
                }else page=work.Import(Page.New() with {Title=title.Text??"",Blocks=blocks,Data=Details.Empty with {World=new(Role.Research)}},rich);
                view=View.Pages;Draw();return true;
            });
        }catch(Exception ex){Error(ex.Message);}
    }
    [DllImport("winmm.dll",CharSet=CharSet.Unicode)]
    private static extern uint mciSendString(string command,StringBuilder? result,int length,IntPtr callback);
    [DllImport("winmm.dll",CharSet=CharSet.Unicode)]
    private static extern bool mciGetErrorString(uint code,StringBuilder text,int length);
    private void RecordSound()=>RecordSoundCore(null);
    private void RecordSoundCore(Block? audio)
    {
        if(work==null||page==null||!Flush()||audio==null&&page.ReadOnly)return;
        if(!OperatingSystem.IsWindows())throw new PlatformNotSupportedException();
        var window=Dialog09(audio?.Text??L("Ses kaydı","Voice recorder"),480,320);
        string alias="atr"+Guid.NewGuid().ToString("N"),file=Path.Combine(Path.GetTempPath(),alias+".wav");
        var info=Label(audio?.Text??L("Mikrofon · en fazla 8 dakika","Microphone · up to 8 minutes"),15,Ink,true);
        info.TextWrapping=TextWrapping.Wrap;
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(500)};
        bool running=false,recording=false;
        void Mci(string cmd){
            var code=mciSendString(cmd,null,0,IntPtr.Zero);
            if(code==0)return;
            var details=new StringBuilder(256);mciGetErrorString(code,details,details.Capacity);
            throw new InvalidOperationException(details.ToString());
        }
        void Release(){timer.Stop();mciSendString("close "+alias,null,0,IntPtr.Zero);running=recording=false;}
        var start=ActionButton(L("● Kaydet","● Record"),()=>{});var play=ActionButton("▶",()=>{});
        var stop=ActionButton("■",()=>{});var save=ActionButton(L("Sayfaya ekle","Attach"),()=>{},primary:true);
        start.IsVisible=save.IsVisible=audio==null;
        void Buttons(){
            save.IsEnabled=play.IsEnabled=!running&&File.Exists(file);stop.IsEnabled=running;
            start.IsEnabled=!running&&!File.Exists(file);
        }
        void Safe(Action a){try{a();}catch(Exception ex){Release();info.Text=ex.Message;}Buttons();}
        void Stop(){
            if(!running)return;
            Mci($"stop {alias}");
            if(recording)Mci($"save {alias} \"{file}\"");
            Release();info.Text=L("Durduruldu","Stopped");Buttons();
        }
        var elapsed=new System.Diagnostics.Stopwatch();
        timer.Tick+=(_,_)=>Safe(()=>{
            info.Text=(recording?"●  ":"▶  ")+elapsed.Elapsed.ToString(@"mm\:ss");
            var s=new StringBuilder(64);
            if(elapsed.Elapsed.TotalSeconds>=479 || mciSendString($"status {alias} mode",s,s.Capacity,IntPtr.Zero)==0&&s.ToString()=="stopped")Stop();
        });
        start.Click+=(_,_)=>Safe(()=>{
            Mci($"open new type waveaudio alias {alias}");
            Mci($"set {alias} time format milliseconds bitspersample 16 channels 1 samplespersec 16000 alignment 2 bytespersec 32000");
            Mci($"record {alias} to 480000");running=recording=true;elapsed.Restart();timer.Start();
        });
        stop.Click+=(_,_)=>Safe(Stop);
        play.Click+=(_,_)=>Safe(()=>{Mci($"open \"{file}\" type waveaudio alias {alias}");Mci($"play {alias}");running=true;elapsed.Restart();timer.Start();});
        save.Click+=(_,_)=>Safe(()=>{
            var previous=page;page=work.Attach(previous,$"Atrament-{DateTime.Now:yyyyMMdd-HHmmss}.wav",File.ReadAllBytes(file));
            CurrentHistory.Record(previous);RefreshList();ShowEditor(page.Blocks.Count-1);window.Close();
        });
        window.Content=new StackPanel{Spacing=24,Margin=new Thickness(26),Children={info,Row(start,play,stop),save}};
        window.Closed+=(_,_)=>{Release();Guard(()=>File.Delete(file));};
        if(audio!=null)File.WriteAllBytes(file,work.ReadAsset(audio));Buttons();_=window.ShowDialog(this);
    }
}
