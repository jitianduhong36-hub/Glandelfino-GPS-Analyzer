namespace FormulaPpk;

static class Checks
{
    public static void Run()
    {
        var dir=Path.Combine(Path.GetTempPath(),"FormulaPpkTest_"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
        try
        {
            void Assert(bool b,string message){if(!b)throw new Exception("Test failed: "+message);}
            Assert(Data.Crc(System.Text.Encoding.ASCII.GetBytes("123456789"))==0x31c3,"CRC reference vector");
            var block=new byte[16];block[0]=36;block[1]=64;BitConverter.GetBytes((ushort)4027).CopyTo(block,4);BitConverter.GetBytes((ushort)16).CopyTo(block,6);BitConverter.GetBytes(Data.Crc(block.AsSpan(4))).CopyTo(block,2);
            string sbf=Path.Combine(dir,"test.sbf");File.WriteAllBytes(sbf,block);Assert(Data.CheckSbf(sbf,_=>{},default)==1,"MeasEpoch CRC");
            block[14]^=1;File.WriteAllBytes(sbf,block);bool rejected=false;try{Data.CheckSbf(sbf,_=>{},default);}catch{rejected=true;}Assert(rejected,"Corrupt SBF rejection");
            string Header(string content,string label)=>content.PadRight(60)+label+"\n";
            string obs=Header("     3.03           OBSERVATION DATA    G","RINEX VERSION / TYPE")+Header("G    2 C1C L1C","SYS / # / OBS TYPES")+Header("","END OF HEADER")+"> 2026 10 12 11 00 00.0000000  0  1\nG01  123\n> 2026 10 12 11 00 30.0000000  0  1\nG01  123\n";
            string rnx=Path.Combine(dir,"test.obs");File.WriteAllText(rnx,obs);var info=Data.ReadRinex(rnx,true);Assert(info.Epochs==2 && info.Interval==30,"RINEX 3 epochs");
            string v2=Header("     2.11           OBSERVATION DATA    G","RINEX VERSION / TYPE")+Header("     2    C1    L1","# / TYPES OF OBSERV")+Header("","END OF HEADER")+" 26 10 12 11  0  0.0000000  0  1G01\n  123 123\n 26 10 12 11  0 30.0000000  0  1G01\n  123 123\n";
            File.WriteAllText(rnx,v2);var info2=Data.ReadRinex(rnx,true);Assert(info2.Epochs==2 && info2.Interval==30,"RINEX 2 epochs");
            Assert(Pipeline.Profile(new Settings(),[-3745690,3645922,3642758]).Contains("pos1-frequency=2"),"Numeric frequency option");
            Assert(SensorExport.Time("2440","126000000")=="2026-10-12 11:00:00.0000000","GPS week and TOW conversion");
            Assert(SensorExport.Time("65535","4294967295")=="","Invalid GPS time");
            foreach(string name in new[]{"../escape","CON","bad.","bad ","a/b","a:b"}) {bool refused=false;try{Pipeline.OutputName(name);}catch{refused=true;}Assert(refused,"Unsafe output name: "+name);}
            Assert(Pipeline.OutputName("走行01")=="走行01","Japanese output name");
            string raw=Path.Combine(dir,"raw"),converted=Path.Combine(dir,"converted");Directory.CreateDirectory(raw);
            File.WriteAllText(Path.Combine(raw,"input.sbf_SBF_ExtSensorMeas1.txt"),"WNc [w],TOW [0.001 s],Type,Source,SensorModel,AccelerationX [m/s²],AccelerationY [m/s²],AccelerationZ [m/s²],AngularRateX [°/s],AngularRateY [°/s],AngularRateZ [°/s],Sensor Saturated,Sanity Check,ObsInfo\n-----\n2440,126000000,0,32,10,1,2,9.8,,,,0,0,1\n2440,126000000,1,32,10,,,,0.1,0.2,0.3,0,0,1\n");
            File.WriteAllText(Path.Combine(raw,"input.sbf_SBF_INSNavGeod1.txt"),"WNc [w],TOW [0.001 s],Heading [°],Pitch [°],Roll [°],Error\n-----\n2440,126000000,10,-20000000000,1,28\n2440,126000100,11,2,1,0\n");
            SensorExport.ConvertTables(raw,converted,_=>{},default);
            Assert(File.ReadAllLines(Path.Combine(converted,"acceleration.csv"))[1].Contains(",1,2,9.8,"),"Acceleration axes and units");
            Assert(File.ReadAllLines(Path.Combine(converted,"angular_rate.csv"))[1].Contains(",0.1,0.2,0.3,"),"Angular rate selection");
            var attitude=File.ReadAllLines(Path.Combine(converted,"attitude.csv"));Assert(attitude[1].Contains(",10,,1,28,") && attitude[1].EndsWith(",0") && attitude[2].EndsWith(",1"),"Missing attitude and error flag preservation");
            string pos=Path.Combine(dir,"solution.pos");File.WriteAllText(pos,"% GPST latitude longitude height Q ns sdn sde sdu sdne sdeu sdun age ratio\n2026/10/12 11:00:00.000 35.0 139.0 10.0 1 10 0.1 0.1 0.2 0 0 0 0 4.5\n2026/10/12 11:00:30.000 35.0001 139.0001 10.1 2 9 0.2 0.2 0.3 0 0 0 0 2.0\n");
            Results.Export(dir,default);Assert(File.Exists(Path.Combine(dir,"trajectory.png")),"PNG export");Assert(File.ReadAllLines(Path.Combine(dir,"trajectory.csv")).Length==3,"CSV rows");
            var kml=System.Xml.Linq.XDocument.Load(Path.Combine(dir,"trajectory.kml"));System.Xml.Linq.XNamespace kn="http://www.opengis.net/kml/2.2";
            Assert(kml.Root?.Name==kn+"kml","KML namespace");Assert(kml.Descendants(kn+"coordinates").First().Value.StartsWith("139,35,0 "),"KML longitude latitude order");
            Assert(!kml.Descendants(kn+"Point").Any(),"KML does not create point pins");
            var track=Results.Read(pos);track[1]=track[1] with{Q=1,Gpst=track[0].Gpst.AddSeconds(0.1)};track.Add(track[1] with{Gpst=track[1].Gpst.AddSeconds(0.1)});track.Add(track[1] with{Gpst=track[1].Gpst.AddMinutes(1)});
            Kml.Export(track,Path.Combine(dir,"gap.kml"));var split=System.Xml.Linq.XDocument.Load(Path.Combine(dir,"gap.kml"));Assert(split.Descendants(kn+"LineString").Count()==1 && split.Descendants(kn+"LineString").Single().Element(kn+"coordinates")!.Value.Split(' ').Length==3,"KML gap splitting");
            File.WriteAllText(pos,"% no solution\n");rejected=false;try{Results.Read(pos);}catch{rejected=true;}Assert(rejected,"Empty solutions rejection");
            using(var window=new MainWindow()) {window.ShowInTaskbar=false;window.StartPosition=System.Windows.Forms.FormStartPosition.Manual;window.Location=new(-20000,-20000);window.Show();System.Windows.Forms.Application.DoEvents();using var image=new System.Drawing.Bitmap(window.Width,window.Height);window.DrawToBitmap(image,new System.Drawing.Rectangle(0,0,window.Width,window.Height));Directory.CreateDirectory("validation");image.Save(Path.GetFullPath("validation/ui-preview.png"));window.Hide();}
            using(var window=new SettingsWindow(new Settings())) {window.ShowInTaskbar=false;window.StartPosition=System.Windows.Forms.FormStartPosition.Manual;window.Location=new(-20000,-20000);window.Show();System.Windows.Forms.Application.DoEvents();using var image=new System.Drawing.Bitmap(window.Width,window.Height);window.DrawToBitmap(image,new System.Drawing.Rectangle(0,0,window.Width,window.Height));image.Save(Path.GetFullPath("validation/settings-preview.png"));window.Hide();}
            File.WriteAllText(Path.Combine(Environment.CurrentDirectory,"self-test-result.txt"),"PASS: CRC, SBF corruption, RINEX 2/3 timing, frequency profile, POS/CSV/PNG, empty solution rejection, GPS week/TOW, sensor axes, gyro selection, missing attitude/status, output name validation, UI render");
        }
        finally{Directory.Delete(dir,true);}
    }
}
