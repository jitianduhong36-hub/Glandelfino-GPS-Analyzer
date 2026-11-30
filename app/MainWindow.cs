using System.Diagnostics;

namespace FormulaPpk;

sealed class MainWindow : Form
{
    readonly TextBox rover=new(),basis=new(),nav=new(),output=new(),log=new(),outputName=new(){Text="run01"};
    readonly CheckBox ppk=new(){Text="PPK解析",Checked=true,AutoSize=true}, sensors=new(){Text="加速度・姿勢などのCSV",Checked=true,AutoSize=true}, source=new(){Text="元のSBFも保存",Checked=true,AutoSize=true};
    readonly Button run=new(){Text="解析開始",AutoSize=true},cancel=new(){Text="中止",Enabled=false,AutoSize=true},settingsButton=new(){Text="設定",AutoSize=true},open=new(){Text="結果フォルダー",AutoSize=true,Enabled=false};
    readonly Label status=new(){Text="ファイルを選択してください。",AutoSize=true};
    Settings settings;CancellationTokenSource? cts;string? result;
    public MainWindow()
    {
        Text="Formula GNSS Post Processor";MinimumSize=new(850,680);Size=new(1050,800);Font=new("Yu Gothic UI",10);StartPosition=FormStartPosition.CenterScreen;
        try{settings=Settings.Read();}catch{settings=new();}
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=12,Padding=new Padding(22)};
        layout.ColumnStyles.Add(new(SizeType.Absolute,155));layout.ColumnStyles.Add(new(SizeType.Percent,100));layout.ColumnStyles.Add(new(SizeType.Absolute,100));
        layout.Controls.Add(new Label{Text="Formula GNSS  /  PPK",AutoSize=true,Font=new Font(Font.FontFamily,20,FontStyle.Bold)},0,0);layout.SetColumnSpan(layout.GetControlFromPosition(0,0)!,3);
        var hint=new Label{Text="PPKと加速度・姿勢の一括出力。PPKを外すと、基準局データなしでSBF抽出ができます。",AutoSize=true,Margin=new Padding(0,10,0,20)};layout.Controls.Add(hint,0,1);layout.SetColumnSpan(hint,3);
        AddFile(layout,2,"Rover SBF",rover,"SBF|*.sbf|すべて|*.*");AddFile(layout,3,"基準局 観測RINEX",basis,"RINEX / gzip|*.obs;*.rnx;*.*o;*.gz|すべて|*.*");AddFile(layout,4,"航法RINEX",nav,"RINEX / gzip|*.nav;*.rnx;*.*n;*.gz|すべて|*.*");
        output.Text=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"FormulaPpkResults");
        layout.Controls.Add(new Label{Text="出力先",AutoSize=true},0,5);output.Dock=DockStyle.Fill;layout.Controls.Add(output,1,5);var browse=new Button{Text="選択",AutoSize=true};browse.Click+=(_,_)=>{using var d=new FolderBrowserDialog();if(d.ShowDialog()==DialogResult.OK)output.Text=d.SelectedPath;};layout.Controls.Add(browse,2,5);
        layout.Controls.Add(new Label{Text="出力名（拡張子なし）",AutoSize=true},0,6);outputName.Dock=DockStyle.Fill;layout.Controls.Add(outputName,1,6);
        var options=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill};options.Controls.AddRange([ppk,sensors,source]);layout.Controls.Add(options,0,7);layout.SetColumnSpan(options,3);
        var buttons=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,Margin=new Padding(0,18,0,12)};buttons.Controls.AddRange([run,cancel,settingsButton,open]);layout.Controls.Add(buttons,0,8);layout.SetColumnSpan(buttons,3);
        layout.Controls.Add(status,0,9);layout.SetColumnSpan(status,3);
        log.Multiline=true;log.ReadOnly=true;log.ScrollBars=ScrollBars.Both;log.WordWrap=false;log.Dock=DockStyle.Fill;log.BackColor=Color.FromArgb(245,247,249);layout.Controls.Add(log,0,10);layout.SetColumnSpan(log,3);layout.RowStyles.Clear();for(int i=0;i<10;i++)layout.RowStyles.Add(new(SizeType.AutoSize));layout.RowStyles.Add(new(SizeType.Percent,100));
        var note=new Label{Text="GPST • 姿勢は受信機の記録値 • レバーアーム追加補正なし • 元SBFは内容を変更せず保存",AutoSize=true,Margin=new Padding(0,10,0,0)};layout.Controls.Add(note,0,11);layout.SetColumnSpan(note,3);layout.RowStyles.Add(new(SizeType.AutoSize));Controls.Add(layout);
        ppk.CheckedChanged+=(_,_)=>{basis.Enabled=nav.Enabled=ppk.Checked;};
        run.Click+=async(_,_)=>await Start();cancel.Click+=(_,_)=>cts?.Cancel();settingsButton.Click+=(_,_)=>{using var d=new SettingsWindow(settings);if(d.ShowDialog(this)==DialogResult.OK)settings=d.Value;};open.Click+=(_,_)=>{if(result!=null)Process.Start(new ProcessStartInfo(result){UseShellExecute=true});};
        FormClosing+=(_,e)=>{if(cts!=null){e.Cancel=true;cts.Cancel();status.Text="中止処理が終わってから閉じてください。";}};
    }
    static void AddFile(TableLayoutPanel l,int row,string label,TextBox box,string filter)
    {
        l.Controls.Add(new Label{Text=label,AutoSize=true,Margin=new Padding(0,7,0,10)},0,row);box.Dock=DockStyle.Fill;l.Controls.Add(box,1,row);var b=new Button{Text="選択",AutoSize=true};b.Click+=(_,_)=>{using var d=new OpenFileDialog{Filter=filter};if(d.ShowDialog()==DialogResult.OK)box.Text=d.FileName;};l.Controls.Add(b,2,row);
    }
    async Task Start()
    {
        var inputs=new Inputs(rover.Text,basis.Text,nav.Text,output.Text,outputName.Text,sensors.Checked,source.Checked,ppk.Checked);
        cts=new();run.Enabled=settingsButton.Enabled=false;cancel.Enabled=true;open.Enabled=false;log.Clear();result=null;
        var reporter=new Progress<string>(s=>{if(log.TextLength>180000)log.Clear();log.AppendText(s+Environment.NewLine);if(s.Contains("/6") || s.StartsWith("注意") || s.StartsWith("出力解"))status.Text=s;});
        try{result=await Task.Run(()=>Pipeline.Run(inputs,settings,((IProgress<string>)reporter).Report,cts.Token));status.Text="完了。選択した出力と解析ログを保存しました。";open.Enabled=true;}
        catch(OperationCanceledException){status.Text="中止しました。";}
        catch(Exception e){status.Text="解析できませんでした。ログを確認してください。";MessageBox.Show(this,e.Message,"解析エラー",MessageBoxButtons.OK,MessageBoxIcon.Error);}
        finally{cts.Dispose();cts=null;run.Enabled=settingsButton.Enabled=true;cancel.Enabled=false;}
    }
}

sealed class SettingsWindow : Form
{
    public Settings Value {get;private set;}
    readonly Dictionary<string,TextBox> fields=new();
    public SettingsWindow(Settings s)
    {
        Value=s;Text="設定 / 外部ツールとKinematicプロファイル";Size=new(880,660);MinimumSize=Size;Font=new("Yu Gothic UI",10);StartPosition=FormStartPosition.CenterParent;
        var panel=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(20),ColumnCount=3,AutoScroll=true};panel.ColumnStyles.Add(new(SizeType.Absolute,230));panel.ColumnStyles.Add(new(SizeType.Percent,100));panel.ColumnStyles.Add(new(SizeType.Absolute,75));
        void Field(string key,string label,string value,bool file=false){int row=panel.RowCount++;panel.Controls.Add(new Label{Text=label,AutoSize=true},0,row);var box=new TextBox{Text=value,Dock=DockStyle.Fill};fields[key]=box;panel.Controls.Add(box,1,row);if(file){var b=new Button{Text="参照"};b.Click+=(_,_)=>{using var d=new OpenFileDialog();if(d.ShowDialog()==DialogResult.OK)box.Text=d.FileName;};panel.Controls.Add(b,2,row);}}
        Field("converter","sbf2rin.exe",s.Converter,true);Field("sensorConverter","bin2asc.exe（SBFデータ抽出）",s.SensorConverter,true);Field("solver","rnx2rtkp.exe",s.Solver,true);Field("freq","周波数 (1 / 2 / 3)",s.Frequencies.ToString());Field("elev","仰角マスク (deg)",s.Elevation.ToString(Data.Inv));Field("ratio","AR ratio閾値",s.Ratio.ToString(Data.Inv));Field("age","最大補正齢 (秒)",s.MaxAge.ToString(Data.Inv));Field("systems","衛星系ビット和 (GPS=1)",s.Systems.ToString());Field("direction","forward / backward / combined",s.Direction);Field("xyz","基準局 ECEF X Y Z (m・任意)",s.BaseXyz);Field("profile","追加 .conf (任意)",s.ExtraProfile,true);
        var help=new Label{Text="衛星系: GPS=1, SBAS=2, GLONASS=4, Galileo=8, QZSS=16, BeiDou=32, NavIC=64\n初期設定はGPS・2周波。ECEF空欄時はRINEXヘッダー座標を使用。\n追加.confはpos1-/pos2-/stats-のみ。画面の設定項目は追加.confより優先します。",AutoSize=true,MaximumSize=new(780,0),Margin=new Padding(0,15,0,15)};int hr=panel.RowCount++;panel.Controls.Add(help,0,hr);panel.SetColumnSpan(help,3);
        var save=new Button{Text="保存",AutoSize=true};panel.Controls.Add(save,1,panel.RowCount++);save.Click+=(_,_)=>{try{var n=new Settings{Converter=fields["converter"].Text,SensorConverter=fields["sensorConverter"].Text,Solver=fields["solver"].Text,Frequencies=int.Parse(fields["freq"].Text),Elevation=Data.Num(fields["elev"].Text),Ratio=Data.Num(fields["ratio"].Text),MaxAge=Data.Num(fields["age"].Text),Systems=int.Parse(fields["systems"].Text),Direction=fields["direction"].Text.Trim(),BaseXyz=fields["xyz"].Text.Trim(),ExtraProfile=fields["profile"].Text};n.Validate(false,false);n.Save();Value=n;DialogResult=DialogResult.OK;Close();}catch(Exception e){MessageBox.Show(e.Message,"設定を確認してください");}};Controls.Add(panel);
    }
}
