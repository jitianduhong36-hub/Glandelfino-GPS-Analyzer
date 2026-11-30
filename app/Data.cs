using System.Globalization;
using System.Text.RegularExpressions;

namespace FormulaPpk;

static class Data
{
    public static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    public static double Num(string s) => double.Parse(s.Replace('D','E'), Inv);
    public static string[] Parts(string s) => s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
    public static ushort Crc(ReadOnlySpan<byte> bytes)
    {
        ushort crc = 0;
        foreach (byte b in bytes) { crc ^= (ushort)(b << 8); for (int i=0;i<8;i++) crc = (ushort)((crc & 0x8000) != 0 ? (crc << 1) ^ 0x1021 : crc << 1); }
        return crc;
    }
    public static long CheckSbf(string path, Action<string> log, CancellationToken ct, bool requireMeasurements = true)
    {
        using var f = File.OpenRead(path);
        var buf = new byte[65536];
        long count=0, meas=0, bad=0, skipped=0;
        while (f.Position < f.Length)
        {
            ct.ThrowIfCancellationRequested();
            long start = f.Position;
            int a=f.ReadByte(), b=f.ReadByte();
            if (a!=36 || b!=64) { f.Position=start+1; skipped++; continue; }
            buf[0]=36; buf[1]=64;
            if (f.Read(buf,2,6)!=6) { bad++; break; }
            int len=BitConverter.ToUInt16(buf,6);
            if (len<8 || len%4!=0 || start+len>f.Length) { bad++; f.Position=start+1; continue; }
            f.ReadExactly(buf.AsSpan(8,len-8));
            if (Crc(buf.AsSpan(4,len-4))!=BitConverter.ToUInt16(buf,2)) { bad++; f.Position=start+1; continue; }
            count++;
            if ((BitConverter.ToUInt16(buf,4)&8191)==4027) meas++;
        }
        log($"SBF: CRC正常 {count:N0} blocks / MeasEpoch {meas:N0} / 不正 {bad} / 読み飛ばし {skipped} bytes");
        if(count==0) throw new Exception("CRC正常なSBFブロックがありません。");
        if (meas==0 && requireMeasurements) throw new Exception("CRC正常な MeasEpoch（生観測値）がありません。このSBFではPPK解析できません。SBF抽出のみを選択すると姿勢・IMUの抽出を試せます。");
        if (bad>0 && (count==0 || (double)bad/(count+bad)>0.01)) throw new Exception("SBFの不正ブロック率が1%を超えています。元ログを確認してください。");
        if (bad>0) log("注意: SBFにCRC不一致または不完全なブロックがあります。変換ツールが扱える正常な観測のみで解析します。欠測と結果品質を確認してください。");
        if (skipped>0) log("注意: SBF以外のデータを読み飛ばしました（混在ログなど）。");
        return meas;
    }
    static DateTime Epoch(string[] p)
    {
        int y=int.Parse(p[0],Inv); if(y<100) y+=y<80?2000:1900;
        return new DateTime(y,int.Parse(p[1],Inv),int.Parse(p[2],Inv),int.Parse(p[3],Inv),int.Parse(p[4],Inv),0).AddTicks((long)Math.Round(Num(p[5])*TimeSpan.TicksPerSecond));
    }
    public static Rinex ReadRinex(string file, bool obs)
    {
        using var r = new StreamReader(file);
        string first = r.ReadLine() ?? "";
        if (first.Length<61 || !first.Contains("RINEX VERSION / TYPE")) throw new Exception($"RINEX形式ではありません: {Path.GetFileName(file)}。圧縮・CRINEX形式を確認してください。");
        double version=Num(first[..9]);
        if (version<2 || version>=4) throw new Exception("簡易モードはRINEX 2 / 3に対応しています。");
        char type=first[20];
        if (obs ? type!='O' : !(type is 'N' or 'G' or 'H' or 'J' or 'L')) throw new Exception($"RINEXの種類が違います: {Path.GetFileName(file)}");
        double[] xyz=[]; double interval=0; bool phase=false, end=false; string timeSystem="GPS";
        string? line;
        while ((line=r.ReadLine())!=null)
        {
            string label=line.Length>=60?line[60..].Trim():"";
            if(label=="END OF HEADER") {end=true;break;}
            if(label=="APPROX POSITION XYZ") xyz=Parts(line[..60]).Select(Num).ToArray();
            if(label=="INTERVAL") interval=Num(line[..10]);
            if(label=="TIME OF FIRST OBS" && line.Length>=51) timeSystem=line.Substring(48,3).Trim();
            if(label is "SYS / # / OBS TYPES" or "# / TYPES OF OBSERV") phase |= Regex.IsMatch(line[..60], @"\bL[1-9]");
        }
        if(!end) throw new Exception("RINEXヘッダーが途中で終了しています。");
        if(!obs) { if(!r.ReadToEnd().Any(char.IsDigit)) throw new Exception("航法ファイルにデータがありません。"); return new(default,default,0,xyz,interval); }
        if(!phase) throw new Exception("搬送波位相（L観測値）がありません。PPKには位相観測が必要です。");
        if(timeSystem!="" && timeSystem!="GPS") throw new Exception($"簡易モードはGPS時刻の観測に対応します。検出: {timeSystem}");
        DateTime? start=null, last=null, previous=null; int count=0; double minInterval=double.MaxValue;
        while((line=r.ReadLine())!=null)
        {
            string[]? p=null; int flag;
            if(version>=3 && line.StartsWith('>')) { p=Parts(line[1..]); if(p.Length<8) throw new Exception("RINEX観測エポックが不正です。"); flag=int.Parse(p[6],Inv); }
            else if(version<3 && line.Length>=32 && Regex.IsMatch(line, @"^\s\d{2}\s+\d{1,2}\s+\d{1,2}\s+\d{1,2}\s+\d{1,2}\s+\d{1,2}\.")) { p=Parts(line[..26]); flag=int.Parse(line.Substring(28,1),Inv); }
            else continue;
            if(flag>1) continue;
            var t=Epoch(p);
            if(previous.HasValue && t>previous) minInterval=Math.Min(minInterval,(t-previous.Value).TotalSeconds);
            previous=t; start = !start.HasValue || t<start ? t : start; last = !last.HasValue || t>last ? t : last; count++;
        }
        if(count==0) throw new Exception("RINEXに有効な観測エポックがありません。");
        return new(start!.Value,last!.Value,count,xyz,minInterval<double.MaxValue?minInterval:interval);
    }
}
record Rinex(DateTime Start, DateTime End, int Epochs, double[] Xyz, double Interval);
