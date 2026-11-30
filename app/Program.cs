namespace FormulaPpk;

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length > 0)
        {
            try
            {
                if (args[0] == "--self-test") { Checks.Run(); return 0; }
                if(args[0]=="--kml" && args.Length==3){Kml.Export(Results.Read(args[1]),args[2]);return 0;}
                if(args[0]=="--extract" && args.Length is 4 or 5){Pipeline.Run(new(args[1],"","",args[2],args.Length==5?args[4]:"",true,true,false),Settings.Read(args[3]),Console.WriteLine,CancellationToken.None).GetAwaiter().GetResult();return 0;}
                if (args.Length is < 6 or > 7 || args[0] != "--process") throw new Exception("--process rover.sbf base.obs[.gz] base.nav[.gz] output-folder settings.json [output-name] / --extract rover.sbf output-folder settings.json [output-name]");
                var settings = Settings.Read(args[5]);
                Pipeline.Run(new(args[1], args[2], args[3], args[4],args.Length==7?args[6]:""), settings, Console.WriteLine, CancellationToken.None).GetAwaiter().GetResult();
                return 0;
            }
            catch (Exception e) { File.WriteAllText(Path.Combine(Environment.CurrentDirectory, "last-error.txt"), e.ToString()); return 1; }
        }
        ApplicationConfiguration.Initialize();
        Application.Run(new MainWindow());
        return 0;
    }
}
