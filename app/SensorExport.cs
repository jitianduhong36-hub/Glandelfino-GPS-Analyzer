using Microsoft.VisualBasic.FileIO;
using System.Text;
using System.Text.Json;

namespace FormulaPpk;

// Register new message types here; conversion preserves vendor field names and units.
static class SensorExport
{
    public static readonly string[] Messages = ["INSNavGeod1","ExtSensorMeas1","AttEuler1","AttCovEuler1","IMUSetup1","VelSensorSetup","ExtSensorInfo1","ExtSensorStatus2","PVTGeodetic1","PVTGeodetic2","PosCovGeodetic1","DOP2","ReceiverStatus2","QualityInd","ReceiverSetup1"];
    public static async Task Run(string converter,string work,Action<string> log,CancellationToken ct)
    {
        string raw=Path.Combine(work,"sensor_raw");Directory.CreateDirectory(raw);
        await Pipeline.Exec(converter,["-V"],work,log,ct);
        // -r retains numeric statuses and raw scaling documented in the column titles.
        await Pipeline.Exec(converter,["-f","input.sbf","-p","sensor_raw","-m",..Messages,"-t","-A","-r","-S"],work,log,ct);
        ConvertTables(raw,Path.Combine(work,"sensors"),log,ct);
        Directory.Delete(raw,true);
    }
    static StreamWriter Writer(string file) => new(file,false,new UTF8Encoding(true));
    static string Cell(string s) => s.IndexOfAny([',','"','\r','\n'])>=0?"\""+s.Replace("\"","\"\"")+"\"":s;
    static void Row(StreamWriter w,IEnumerable<string> cells)=>w.WriteLine(string.Join(",",cells.Select(Cell)));
    static string Clean(string s)=>double.TryParse(s,System.Globalization.NumberStyles.Float,Data.Inv,out double v) && (!double.IsFinite(v) || v == -20000000000)?"":s;
    public static string Time(string week,string tow)
    {
        if(!int.TryParse(week,out int w) || w<0 || w>=65535 || !double.TryParse(tow,System.Globalization.NumberStyles.Float,Data.Inv,out double t) || !double.IsFinite(t) || t<0 || t>=604800000)return "";
        return new DateTime(1980,1,6).AddDays(w*7).AddTicks((long)Math.Round(t*10000)).ToString("yyyy-MM-dd HH:mm:ss.fffffff",Data.Inv);
    }
    public static void ConvertTables(string raw,string output,Action<string> log,CancellationToken ct)
    {
        Directory.CreateDirectory(output);Directory.CreateDirectory(Path.Combine(output,"blocks"));
        using var accel=Writer(Path.Combine(output,"acceleration.csv"));
        using var gyro=Writer(Path.Combine(output,"angular_rate.csv"));
        using var attitude=Writer(Path.Combine(output,"attitude.csv"));
        Row(accel,["time_gpst","gps_week","tow_ms","source","sensor_model","ax_m_s2","ay_m_s2","az_m_s2","sensor_saturated","sanity_check","obs_info"]);
        Row(gyro,["time_gpst","gps_week","tow_ms","source","sensor_model","wx_deg_s","wy_deg_s","wz_deg_s","sensor_saturated","sanity_check","obs_info"]);
        Row(attitude,["time_gpst","gps_week","tow_ms","message_source","heading_deg","pitch_deg","roll_deg","error","mode","pvt_mode","attitude_mode","imu_orientation_converged","heading_ambiguity_fixed","angles_present_error_zero"]);
        var counts=new Dictionary<string,long>();long accelerations=0,angularRates=0,angles=0,completeAngles=0;DateTime? first=null,last=null;
        foreach(string file in Directory.GetFiles(raw,"*_SBF_*.txt"))
        {
            ct.ThrowIfCancellationRequested();
            string stem=Path.GetFileNameWithoutExtension(file);string message=stem[(stem.IndexOf("_SBF_",StringComparison.Ordinal)+5)..];
            using var parser=new TextFieldParser(file,Encoding.UTF8){TextFieldType=FieldType.Delimited,HasFieldsEnclosedInQuotes=true,TrimWhiteSpace=false};parser.SetDelimiters(",");
            string[] header=parser.ReadFields() ?? throw new Exception("SBF CSVヘッダーがありません: "+message);
            if(!header.Contains("WNc [w]") || !header.Contains("TOW [0.001 s]"))throw new Exception("bin2ascの時間列が想定と異なります。対応バージョンを確認してください: "+message);
            var index=header.Select((h,i)=>(h,i)).GroupBy(x=>x.h).ToDictionary(g=>g.Key,g=>g.First().i);
            using var csv=Writer(Path.Combine(output,"blocks",message+".csv"));Row(csv,new[]{"time_gpst"}.Concat(header));
            long n=0;
            while(!parser.EndOfData)
            {
                ct.ThrowIfCancellationRequested();var row=parser.ReadFields();if(row==null)continue;
                if(row.Length==1 && row[0].All(c=>c=='-'))continue;
                if(row.Length!=header.Length)throw new Exception($"bin2ascの列数不一致: {message}, 行 {parser.LineNumber}");
                row=row.Select(Clean).ToArray();
                string Get(string key)=>index.TryGetValue(key,out int i)?row[i]:"";
                string Value(string prefix)=>index.FirstOrDefault(p=>p.Key.StartsWith(prefix+" [",StringComparison.Ordinal)).Key is string k?Get(k):Get(prefix);
                string week=Get("WNc [w]"),tow=Get("TOW [0.001 s]"),time=Time(week,tow);
                if(time.Length>0){var t=DateTime.Parse(time,Data.Inv);first=!first.HasValue||t<first?t:first;last=!last.HasValue||t>last?t:last;}
                Row(csv,new[]{time}.Concat(row));n++;
                if(message=="ExtSensorMeas1")
                {
                    if(Get("Type")=="0") {Row(accel,[time,week,tow,Get("Source"),Get("SensorModel"),Value("AccelerationX"),Value("AccelerationY"),Value("AccelerationZ"),Get("Sensor Saturated"),Get("Sanity Check"),Get("ObsInfo")]);accelerations++;}
                    if(Get("Type")=="1") {Row(gyro,[time,week,tow,Get("Source"),Get("SensorModel"),Value("AngularRateX"),Value("AngularRateY"),Value("AngularRateZ"),Get("Sensor Saturated"),Get("Sanity Check"),Get("ObsInfo")]);angularRates++;}
                }
                if(message is "INSNavGeod1" or "AttEuler1")
                {
                    string h=Value("Heading"),p=Value("Pitch"),r=Value("Roll");bool complete=time.Length>0&&h.Length>0&&p.Length>0&&r.Length>0&&Get("Error")=="0";
                    Row(attitude,[time,week,tow,message,h,p,r,Get("Error"),Get("Mode"),Get("PVTMode"),Get("AttitudeMode"),Get("IMU orientation converged"),Get("Heading ambiguity fixed"),complete?"1":"0"]);angles++;if(complete)completeAngles++;
                }
            }
            counts[message]=n;log($"SBF抽出: {message} {n:N0}行");
        }
        foreach(string file in Directory.GetFiles(raw))if(!Path.GetFileName(file).Contains("_SBF_"))File.Copy(file,Path.Combine(output,Path.GetFileName(file)),false);
        long decoderErrors=Directory.GetFiles(raw,"*Errors*").Sum(f=>File.ReadLines(f).LongCount(l=>l.Contains("Error",StringComparison.OrdinalIgnoreCase)));
        if(decoderErrors>0)log($"注意: bin2ascのデコード診断 {decoderErrors:N0}行。対象外ブロックのエラーも含みます。sensors内のErrors/Summaryを確認してください。");
        var missing=Messages.Where(m=>!counts.ContainsKey(m)).ToArray();
        var summary=new{schemaVersion=1,messageRows=counts,absentMessages=missing,accelerationRows=accelerations,angularRateRows=angularRates,attitudeRows=angles,completeAnglesErrorZero=completeAngles,firstGpst=first,lastGpst=last,decoderDiagnosticLines=decoderErrors,leverArmPostCorrectionApplied=false,scope="Full original SBF; not clipped to PPK interval. Original receiver solutions; not PPK+INS reprocessing.",acceleration="Original sensor-axis measurements, including gravity response; no vehicle-frame rotation, gravity removal or lever-arm correction applied.",attitude="Vendor Heading/Pitch/Roll in degrees. Sources are kept separate; status columns must be checked. angles_present_error_zero is not an accuracy guarantee.",missingValues="Floating-point SBF DoNotUse -2e10 becomes an empty CSV cell. Other numeric status/scaled raw fields retain their vendor column units. No interpolation or resampling."};
        File.WriteAllText(Path.Combine(output,"manifest.json"),JsonSerializer.Serialize(summary,new JsonSerializerOptions{WriteIndented=true}));
        log($"SBF抽出完了: 加速度 {accelerations:N0}行 / 角速度 {angularRates:N0}行 / 姿勢 {angles:N0}行（3角あり・Error=0: {completeAngles:N0}行）");
        if(accelerations==0 || completeAngles==0)log("注意: 加速度または3角が揃う姿勢がありません。ログに記録された項目だけを出力します。");
    }
}
