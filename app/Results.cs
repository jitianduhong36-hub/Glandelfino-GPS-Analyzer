using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text.Json;

namespace FormulaPpk;

record Solution(DateTime Gpst,double Lat,double Lon,double Height,int Q,int Satellites,double[] Fields);
static class Results
{
    public static List<Solution> Read(string path)
    {
        if(!File.Exists(path))throw new Exception("RTKLIBが.posファイルを生成しませんでした。");
        var rows=new List<Solution>();
        foreach(var line in File.ReadLines(path))
        {
            if(string.IsNullOrWhiteSpace(line)||line.TrimStart().StartsWith('%'))continue;
            var p=Data.Parts(line);
            if(p.Length<15)throw new Exception(".posの列数が想定と異なります。LLH/GPST形式が必要です。");
            var time=DateTime.ParseExact(p[0]+" "+p[1],"yyyy/MM/dd HH:mm:ss.FFFFFFF",Data.Inv);
            var f=p.Skip(2).Select(Data.Num).ToArray();
            if(f.Any(v=>!double.IsFinite(v)) || Math.Abs(f[0])>90 || Math.Abs(f[1])>180)throw new Exception(".posに不正な座標または数値があります。");
            rows.Add(new(time,f[0],f[1],f[2],(int)f[3],(int)f[4],f));
        }
        if(rows.Count==0)throw new Exception("有効な測位解が0件です。観測時間・航法データ・共通衛星・最大補正齢を確認してください。.posとログを保存しました。");
        return rows;
    }
    public static string Export(string work,CancellationToken ct)
    {
        var rows=Read(Path.Combine(work,"solution.pos"));ct.ThrowIfCancellationRequested();
        using(var csv=new StreamWriter(Path.Combine(work,"trajectory.csv"),false,new System.Text.UTF8Encoding(true)))
        {
            csv.WriteLine("time_gpst,latitude_deg,longitude_deg,ellipsoidal_height_m,quality,satellites,sdn_m,sde_m,sdu_m,sdne_m,sdeu_m,sdun_m,age_s,ratio");
            foreach(var r in rows)csv.WriteLine(r.Gpst.ToString("yyyy-MM-dd HH:mm:ss.fff",Data.Inv)+","+string.Join(",",r.Fields.Select(v=>v.ToString("G17",Data.Inv))));
        }
        int fix=rows.Count(r=>r.Q==1),floating=rows.Count(r=>r.Q==2);
        var summary=new{epochs=rows.Count,fix,fixPercent=100.0*fix/rows.Count,floatEpochs=floating,other=rows.Count-fix-floating,qualityCounts=rows.GroupBy(r=>r.Q).ToDictionary(g=>g.Key,g=>g.Count()),firstGpst=rows[0].Gpst,lastGpst=rows[^1].Gpst,note="FIX率の分母は出力された解のみ。解がない時刻を含まない。FIXは精度保証ではありません。"};
        File.WriteAllText(Path.Combine(work,"summary.json"),JsonSerializer.Serialize(summary,new JsonSerializerOptions{WriteIndented=true}));
        Plot(rows,Path.Combine(work,"trajectory.png"));
        Kml.Export(rows,Path.Combine(work,"trajectory.kml"));
        return $"出力解 {rows.Count:N0}件 / FIX {100.0*fix/rows.Count:F1}% / FLOAT {100.0*floating/rows.Count:F1}%（出力解が分母・精度保証ではありません）";
    }
    static double[] Ecef(Solution r)
    {
        double lat=r.Lat*Math.PI/180,lon=r.Lon*Math.PI/180,n=6378137/Math.Sqrt(1-0.00669437999014*Math.Sin(lat)*Math.Sin(lat));
        return [(n+r.Height)*Math.Cos(lat)*Math.Cos(lon),(n+r.Height)*Math.Cos(lat)*Math.Sin(lon),(n*(1-0.00669437999014)+r.Height)*Math.Sin(lat)];
    }
    static void Plot(List<Solution> rows,string path)
    {
        var origin=Ecef(rows[0]);double lat=rows[0].Lat*Math.PI/180,lon=rows[0].Lon*Math.PI/180;
        var points=rows.Select(r=>{var a=Ecef(r);double x=a[0]-origin[0],y=a[1]-origin[1],z=a[2]-origin[2];return (E:-Math.Sin(lon)*x+Math.Cos(lon)*y,N:-Math.Sin(lat)*Math.Cos(lon)*x-Math.Sin(lat)*Math.Sin(lon)*y+Math.Cos(lat)*z,r.Q);}).ToArray();
        double emin=points.Min(p=>p.E),emax=points.Max(p=>p.E),nmin=points.Min(p=>p.N),nmax=points.Max(p=>p.N);
        double scale=Math.Min(880/Math.Max(emax-emin,1),540/Math.Max(nmax-nmin,1));
        double ec=(emin+emax)/2,nc=(nmin+nmax)/2;
        using var bmp=new Bitmap(1100,760);using var g=Graphics.FromImage(bmp);g.Clear(Color.White);g.SmoothingMode=SmoothingMode.AntiAlias;
        using var font=new Font("Segoe UI",12);using var title=new Font("Segoe UI",19,FontStyle.Bold);using var grid=new Pen(Color.Gainsboro);
        g.DrawString("Formula PPK - local ENU trajectory",title,Brushes.Black,65,20);
        g.DrawString("FIX: green   FLOAT: orange   Other: gray | Points only; no basemap",font,Brushes.Black,65,65);
        for(int i=0;i<=5;i++)
        {
            float x=100+i*176,y=120+i*108;g.DrawLine(grid,x,120,x,660);g.DrawLine(grid,100,y,980,y);
            g.DrawString((ec+(x-540)/scale).ToString("F1",Data.Inv),font,Brushes.DimGray,x-25,665);
            g.DrawString((nc+(390-y)/scale).ToString("F1",Data.Inv),font,Brushes.DimGray,15,y-10);
        }
        foreach(var p in points) {float x=(float)(540+(p.E-ec)*scale),y=(float)(390-(p.N-nc)*scale);g.FillEllipse(p.Q==1?Brushes.ForestGreen:p.Q==2?Brushes.DarkOrange:Brushes.Gray,x-2,y-2,4,4);}
        g.DrawString("East [m] relative to first solution",font,Brushes.Black,380,700);g.DrawString("North [m]",font,Brushes.Black,15,95);
        g.DrawString($"GPST {rows[0].Gpst:yyyy-MM-dd HH:mm:ss} - {rows[^1].Gpst:HH:mm:ss} | Equal axis scale",font,Brushes.DimGray,100,733);
        bmp.Save(path,ImageFormat.Png);
    }
}
