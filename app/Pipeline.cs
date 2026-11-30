using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace FormulaPpk;

static class Pipeline
{
    public static async Task<string> Run(Inputs input, Settings s, Action<string> progress, CancellationToken ct)
    {
        s.Validate(input.RunPpk,input.ExportSensors);
        if(!input.RunPpk && !input.ExportSensors && !input.CopySbf) throw new Exception("出力する項目を選択してください。");
        foreach(var file in input.RunPpk?new[]{input.Rover,input.Base,input.Nav}:new[]{input.Rover}) if(!File.Exists(file)) throw new Exception($"入力ファイルが見つかりません: {file}");
        if(string.IsNullOrWhiteSpace(input.Output)) throw new Exception("出力フォルダーを指定してください。");
        string name=OutputName(input.Name.Length==0?Path.GetFileNameWithoutExtension(input.Rover):input.Name);
        string output=Path.Combine(Path.GetFullPath(input.Output),name+"_"+DateTime.Now.ToString("yyyyMMdd_HHmmss")+"_"+Guid.NewGuid().ToString("N")[..6]);
        Directory.CreateDirectory(output);
        string work=Path.Combine(Path.GetTempPath(),"FormulaPpk_"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        string logPath=Path.Combine(output,name+"_processing.log");
        using var log=new StreamWriter(logPath,false,Encoding.UTF8){AutoFlush=true};
        var uiClock=Stopwatch.StartNew();
        void Note(string message) {lock(log) {log.WriteLine($"{DateTime.Now:O} {message}"); if(!message.StartsWith("processing :") || uiClock.ElapsedMilliseconds>250){progress(message);uiClock.Restart();}}}
        bool ok=false;
        try
        {
            if(work.Any(c=>c>127)) throw new Exception("RTKLIB互換性のため、WindowsのTEMPを英数字のみのパスに設定してください。");
            File.WriteAllText(Path.Combine(work,"inputs.json"),JsonSerializer.Serialize(new { input, settings=s },new JsonSerializerOptions{WriteIndented=true}));
            Note("1/6 SBFの生観測値とCRCを検査中…");
            Data.CheckSbf(input.Rover,Note,ct,input.RunPpk);
            ct.ThrowIfCancellationRequested();
            // Validate base inputs before the potentially lengthy sensor extraction.
            var baseInfo = input.RunPpk ? PrepareBase(input,work,ct,Note) : null;
            string stagedSbf=Path.Combine(work,"input.sbf");
            try {
                using var src=File.OpenRead(input.Rover);
                using var dst=File.Create(stagedSbf);
                await src.CopyToAsync(dst,81920,ct);
            } catch {
                if(File.Exists(stagedSbf)) File.Delete(stagedSbf);
                throw;
            }
            if(input.ExportSensors)
            {
                Note("1/6 加速度・角速度・姿勢・受信機状態を抽出中…（SBF全期間）");
                await SensorExport.Run(s.SensorConverter,work,Note,ct);
            }
            if(!input.RunPpk){ok=true;Note("6/6 SBFデータ抽出が完了しました（PPKは実行していません）。");return output;}
            if(baseInfo is null) throw new InvalidOperationException("基準局の観測データを確認できません。");
            Note("2/6 SBF → rover RINEX 3.03 変換中…");
            await Exec(s.Converter,["-V"],work,Note,ct);
            // Explicit output names must be used in separate invocations: -nOP with -o overwrites.
            await Exec(s.Converter,["-f","input.sbf","-o","rover.obs","-R303","-nO"],work,Note,ct);
            var rover=Data.ReadRinex(Path.Combine(work,"rover.obs"),true);
            Note($"Rover: {rover.Start:yyyy-MM-dd HH:mm:ss.fff} ～ {rover.End:HH:mm:ss.fff} GPST / {rover.Epochs:N0} epochs / {rover.Interval:G} s");
            Note($"Base : {baseInfo.Start:yyyy-MM-dd HH:mm:ss} ～ {baseInfo.End:HH:mm:ss} GPST / {baseInfo.Interval:G} s");
            DateTime start=rover.Start>baseInfo.Start?rover.Start:baseInfo.Start, end=rover.End<baseInfo.End?rover.End:baseInfo.End;
            if(start>end) throw new Exception("Roverと基準局の観測時刻が重なりません。同じ日時の基準局データを指定してください（時刻はGPST）。");
            Note($"3/6 共通時間のみ解析: {start:yyyy-MM-dd HH:mm:ss.fff} ～ {end:HH:mm:ss.fff} GPST");
            if(start>rover.Start || end<rover.End) Note("注意: 基準局データのないRover区間は出力しません。全走行を解析するには追加の基準局データが必要です。");
            if(baseInfo.Interval>=30) Note("注意: 基準局は30秒以上の間隔です。高頻度の移動体解析ではFIX率や精度が低下する場合があります。");
            if(s.MaxAge<baseInfo.Interval) Note("注意: 最大補正齢が基準局の観測間隔より短いため、解が欠落する可能性があります。");
            double[] xyz=string.IsNullOrWhiteSpace(s.BaseXyz)?baseInfo.Xyz:Data.Parts(s.BaseXyz.Replace(',',' ')).Select(Data.Num).ToArray();
            if(xyz.Length!=3 || xyz.Any(v=>!double.IsFinite(v)) || Math.Sqrt(xyz.Sum(v=>v*v)) is < 6000000 or > 7000000) throw new Exception("基準局のECEF座標が無効です。設定にX Y Z（m）を入力するか、有効なAPPROX POSITION XYZを含むRINEXを使ってください。");
            string profile=Profile(s,xyz);
            File.WriteAllText(Path.Combine(work,"kinematic.conf"),profile,Encoding.ASCII);
            File.WriteAllText(Path.Combine(work,"coverage.json"),JsonSerializer.Serialize(new{rover,baseStation=baseInfo,analysisStartGpst=start,analysisEndGpst=end,baseEcef=xyz},new JsonSerializerOptions{WriteIndented=true}));
            Note("4/6 RTKLIB Kinematic PPK解析中…");
            await Exec(s.Solver,["-k","kinematic.conf","-o","solution.pos","-ts",start.ToString("yyyy/MM/dd"),start.ToString("HH:mm:ss.fff"),"-te",end.ToString("yyyy/MM/dd"),end.ToString("HH:mm:ss.fff"),"rover.obs","base.obs","base.nav"],work,Note,ct);
            Note("5/6 CSV・KML・軌跡画像を生成中…");
            var summary=Results.Export(work,ct);
            Note(summary);
            Note("6/6 完了。結果を保存しました。");
            ok=true;
            return output;
        }
        catch(OperationCanceledException) {Note("中止しました。途中のデータとログを保存します。");throw;}
        catch(Exception e) {Note("エラー: "+e.Message); throw new Exception(e.Message+Environment.NewLine+"ログ: "+logPath,e);}
        finally
        {
            try
            {
                foreach(string file in Directory.GetFiles(work,"*",SearchOption.AllDirectories))
                {
                    string relative=Path.GetRelativePath(work,file);
                    if(relative=="input.sbf"){if(!input.CopySbf)continue;relative="source.sbf";}
                    string target=Path.Combine(output,name+"_"+relative);Directory.CreateDirectory(Path.GetDirectoryName(target)!);File.Copy(file,target,false);
                }
                File.WriteAllText(Path.Combine(output,name+"_status.txt"),ok?"Completed":"Failed or cancelled");
                Directory.Delete(work,true);
            }
            catch(Exception e) {Note($"結果の保存・一時ファイルの整理に失敗: {e.Message}。一時データ: {work}");throw new IOException("結果保存に失敗しました。一時データを保持しています: "+work,e);}
        }
    }
    public static string OutputName(string name)
    {
        if(string.IsNullOrWhiteSpace(name) || name.Length>80 || name!=name.Trim() || name.EndsWith('.') || name.IndexOfAny(Path.GetInvalidFileNameChars())>=0 || name is "." or ".." || System.Text.RegularExpressions.Regex.IsMatch(name,@"^(CON|PRN|AUX|NUL|COM[0-9¹²³]|LPT[0-9¹²³])($|\.)",System.Text.RegularExpressions.RegexOptions.IgnoreCase)) throw new Exception("出力名は80文字以内で指定してください。\\ / : * ? 等、末尾の点・空白、Windows予約名は使用できません。");
        return name;
    }
    static Rinex PrepareBase(Inputs input,string work,CancellationToken ct,Action<string> note)
    {
        note("基準局の観測・航法RINEXを検査中…");
        Rinex info;
        try {
            Unpack(input.Base,Path.Combine(work,"base.obs"),ct);
            info=Data.ReadRinex(Path.Combine(work,"base.obs"),true);
        } catch(OperationCanceledException) {throw;}
        catch(Exception e) {throw new Exception($"基準局の観測RINEXを確認できません: {Path.GetFileName(input.Base)}。観測ファイル（例: .o.gz）を選択してください。詳細: {e.Message}",e);}
        try {
            Unpack(input.Nav,Path.Combine(work,"base.nav"),ct);
            Data.ReadRinex(Path.Combine(work,"base.nav"),false);
        } catch(OperationCanceledException) {throw;}
        catch(Exception e) {throw new Exception($"航法RINEXを確認できません: {Path.GetFileName(input.Nav)}。航法ファイル（例: .n.gz）を選択してください。詳細: {e.Message}",e);}
        return info;
    }
    static void Unpack(string from,string to,CancellationToken ct)
    {
        using var src=File.OpenRead(from); using var dst=File.Create(to);
        using Stream source=from.EndsWith(".gz",StringComparison.OrdinalIgnoreCase) ? new GZipStream(src,CompressionMode.Decompress) : src;
        byte[] buffer=new byte[81920]; int count;
        while((count=source.Read(buffer,0,buffer.Length))>0) {ct.ThrowIfCancellationRequested();dst.Write(buffer,0,count);}
        ct.ThrowIfCancellationRequested();
    }
    public static string Profile(Settings s,double[] xyz)
    {
        var b=new StringBuilder();
        if(s.ExtraProfile.Length>0)
        {
            foreach(var raw in File.ReadLines(s.ExtraProfile))
            {
                var line=raw.Split('#')[0].Trim(); if(line.Length==0)continue;
                string key=line.Split('=')[0].Trim();
                if(!(key.StartsWith("pos1-") || key.StartsWith("pos2-") || key.StartsWith("stats-"))) throw new Exception("追加プロファイルではpos1-/pos2-/stats-のみ指定できます: "+key);
                b.AppendLine(line);
            }
        }
        void Add(string key,object value)=>b.AppendLine(key+"="+Convert.ToString(value,Data.Inv));
        Add("pos1-posmode","kinematic"); Add("pos1-frequency",s.Frequencies);
        Add("pos1-soltype",s.Direction); Add("pos1-elmask",s.Elevation); Add("pos1-navsys",s.Systems);
        Add("pos1-ionoopt","brdc"); Add("pos1-tropopt","saas"); Add("pos1-sateph","brdc");
        Add("pos2-armode","continuous"); Add("pos2-gloarmode","off"); Add("pos2-arthres",s.Ratio); Add("pos2-maxage",s.MaxAge);
        Add("out-solformat","llh"); Add("out-outhead","on"); Add("out-outopt","on"); Add("out-timesys","gpst"); Add("out-timeform","hms"); Add("out-timendec",3); Add("out-degform","deg"); Add("out-height","ellipsoidal"); Add("out-solstatic","all");
        Add("ant2-postype","xyz"); for(int i=0;i<3;i++) Add("ant2-pos"+(i+1),xyz[i]);
        Add("ant1-anttype",""); Add("ant2-anttype",""); Add("ant1-antdele",0); Add("ant1-antdeln",0); Add("ant1-antdelu",0); Add("ant2-antdele",0); Add("ant2-antdeln",0); Add("ant2-antdelu",0);
        return b.ToString();
    }
    internal static async Task Exec(string exe,string[] args,string work,Action<string> log,CancellationToken ct)
    {
        var psi=new ProcessStartInfo(exe){WorkingDirectory=work,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var a in args)psi.ArgumentList.Add(a);
        log(Path.GetFileName(exe)+" "+string.Join(" ",args));
        using var p=Process.Start(psi) ?? throw new Exception("外部ツールを起動できません。");
        using var stop=ct.Register(()=>{try{if(!p.HasExited)p.Kill(true);}catch(InvalidOperationException){}});
        int invalid=0;
        void Line(string text){if(text.Contains("invalid option",StringComparison.OrdinalIgnoreCase))Interlocked.Exchange(ref invalid,1);log(text);}
        async Task Drain(StreamReader r) {char[] buffer=new char[4096];int n;var pending=new StringBuilder(); while((n=await r.ReadAsync(buffer))>0){ foreach(char c in buffer.AsSpan(0,n)){if(c is '\r' or '\n'){if(pending.Length>0){Line(pending.ToString());pending.Clear();}}else pending.Append(c);} if(pending.Length>8192){Line(pending.ToString());pending.Clear();}} if(pending.Length>0)Line(pending.ToString());}
        await Task.WhenAll(Drain(p.StandardOutput),Drain(p.StandardError),p.WaitForExitAsync());
        ct.ThrowIfCancellationRequested();
        if(invalid!=0)throw new Exception("外部ツールが無効な設定項目を検出しました。processing.logとkinematic.confを確認してください。");
        if(p.ExitCode!=0)throw new Exception($"{Path.GetFileName(exe)} が終了コード {p.ExitCode} で停止しました。processing.logを確認してください。");
    }
}
