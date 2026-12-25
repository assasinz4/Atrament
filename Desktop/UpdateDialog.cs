namespace Atrament;

internal sealed partial class Shell
{
    private async void CheckAtStartup()
    {
        if(prefs.Updates is not {Ready:true,Automatic:true} settings)return;
        try
        {
            var catalog=await UpdateSource.Check(settings);
            if(IsVisible && prefs.Updates==settings && UpdateSource.Available(catalog,settings).FirstOrDefault() is {} release)
            {
                message.Text=t["new08"]+" · "+release.Version+" · "+t["settings"]+" → "+t["updates"];
                banner.IsVisible=true;
            }
        }
        catch(Exception ex){if(IsVisible)Error(ex.Message);}
    }

    private async void UpdateDialog()
    {
        try
        {
            var initial=prefs.Updates??new();
            var channel=Choices(["Stable","Preview"],initial.Channel=="Stable"?0:1);
            var source=Box(initial.Source);
            var key=Box(initial.PublicKey);key.AcceptsReturn=true;key.Height=85;key.TextWrapping=TextWrapping.Wrap;
            var automatic=new CheckBox {Content=t["auto08"],IsChecked=initial.Automatic};
            var window=new Window {Title=t["updates"],Width=590,Height=655,MinWidth=460,MinHeight=380,
                RequestedThemeVariant=RequestedThemeVariant,Background=Paper,WindowStartupLocation=WindowStartupLocation.CenterOwner};
            var notice=Label(initial.Ready?"":t["trusted08"],13,Muted);notice.TextWrapping=TextWrapping.Wrap;
            var list=new StackPanel {Spacing=8};
            var fields=new StackPanel {Spacing=10,Children={Input("feed08",source),Input("key08",key),Row(channel,automatic)}};
            using var cancel=new CancellationTokenSource();
            var token=cancel.Token;
            UpdateSettings Save()
            {
                var next=new UpdateSettings(source.Text?.Trim()??"",key.Text?.Trim()??"",channel.SelectedItem as string??"Preview",automatic.IsChecked==true);
                if(next.PublicKey.Contains("PRIVATE KEY"))throw new InvalidDataException(t["trusted08"]);
                prefs=prefs with {Updates=next};prefs.Write();return next;
            }
            var check=ActionButton(t["check08"],()=>{},primary:true);
            var save=ActionButton(t["save"],()=>{Save();window.Close();});
            void Busy(bool busy){fields.IsEnabled=save.IsEnabled=check.IsEnabled=list.IsEnabled=!busy;}
            check.Click+=async (_,_)=>
            {
                try
                {
                    Busy(true);list.Children.Clear();notice.Text="…";
                    var settings=Save();
                    if(!settings.Ready){notice.Text=t["trusted08"];return;}
                    var catalog=await UpdateSource.Check(settings,token);
                    if(token.IsCancellationRequested)return;
                    foreach(var release in UpdateSource.Available(catalog,settings))
                    {
                        var notes=Label(release.Notes,14,Ink);notes.TextWrapping=TextWrapping.Wrap;
                        var install=ActionButton(t["install08"],()=>{},"download");
                        install.Click+=async (_,_)=>
                        {
                            try
                            {
                                if(settings!=Save() || !Flush()){notice.Text=t["check08"];return;}
                                Busy(true);notice.Text="…";
                                await UpdateSource.Install(settings,catalog,release,token);
                                notice.Text=t["installed08"];list.Children.Clear();
                            }
                            catch(Exception ex){notice.Text=ex.Message;}
                            finally{Busy(false);}
                        };
                        list.Children.Add(new StackPanel {Spacing=6,Children={Label(release.Version+" · "+release.Channel,17,Accent,true),notes,install}});
                    }
                    notice.Text=list.Children.Count==0?t["latest08"]:t["new08"];
                }
                catch(Exception ex){notice.Text=ex.Message;}
                finally{Busy(false);}
            };
            window.Content=new ScrollViewer {Content=new StackPanel {Spacing=14,Margin=new Thickness(24),Children={
                Label("Atrament "+AppVersion+"  ·  "+t["updates"],21,Ink,true),fields,Row(save,check),notice,list}}};
            await window.ShowDialog(this);
            cancel.Cancel();
        }
        catch(Exception ex){Error(ex.Message);}
    }
}
