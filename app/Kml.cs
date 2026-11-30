using System.Xml.Linq;

namespace FormulaPpk;

static class Kml
{
    public static void Export(List<Solution> rows,string path)
    {
        XNamespace ns="http://www.opengis.net/kml/2.2";
        XElement E(string tag,object value)=>new(ns+tag,value);
        string Style(int q)=>q==1?"fix":q==2?"float":"other";
        string Coordinate(Solution r)=>r.Lon.ToString("G17",Data.Inv)+","+r.Lat.ToString("G17",Data.Inv)+",0";
        XElement Mark(List<Solution> points)
        {
            var r=points[0];
            return new(ns+"Placemark",E("name",$"{Style(r.Q)} {r.Gpst:HH:mm:ss.fff} GPST"),
                E("description",$"GPST {r.Gpst:yyyy-MM-dd HH:mm:ss.fff} - {points[^1].Gpst:yyyy-MM-dd HH:mm:ss.fff}; Q={r.Q}. Ground-clamped display. Original ellipsoidal heights are in CSV/POS. FIX is not an accuracy guarantee."),
                E("styleUrl","#"+Style(r.Q)),
                new XElement(ns+(points.Count>1?"LineString":"Point"),E("altitudeMode","clampToGround"),E("coordinates",string.Join(" ",points.Select(Coordinate)))));
        }
        var doc=new XElement(ns+"Document",E("name","Formula PPK trajectory"),E("description","Green=FIX, orange=FLOAT, gray=other. Missing intervals are not connected. Times in descriptions are GPST, not UTC."));
        foreach(var (id,color) in new[]{("fix","ff228b22"),("float","ff008cff"),("other","ff808080")})
            doc.Add(new XElement(ns+"Style",new XAttribute("id",id),new XElement(ns+"IconStyle",E("color",color),E("scale",0.5)),new XElement(ns+"LineStyle",E("color",color),E("width",3))));
        var lines=new XElement(ns+"Folder",E("name","Trajectory"));
        var gaps=rows.Zip(rows.Skip(1),(a,b)=>(b.Gpst-a.Gpst).TotalSeconds).Where(t=>t>0).Order().ToArray();
        double maxGap=gaps.Length==0?1:Math.Max(1,3*gaps[gaps.Length/2]);
        var segment=new List<Solution>();
        foreach(var r in rows)
        {
            if(segment.Count>0 && (r.Q!=segment[^1].Q || r.Gpst<=segment[^1].Gpst || (r.Gpst-segment[^1].Gpst).TotalSeconds>maxGap))
            {
                var previous=segment[^1];
                bool continuous=r.Gpst>previous.Gpst && (r.Gpst-previous.Gpst).TotalSeconds<=maxGap;
                if(segment.Count>1)lines.Add(Mark(segment));segment.Clear();
                if(continuous)segment.Add(previous with { Q=r.Q });
            }
            segment.Add(r);
        }
        if(segment.Count>1)lines.Add(Mark(segment));doc.Add(lines);
        new XDocument(new XDeclaration("1.0","utf-8",null),new XElement(ns+"kml",doc)).Save(path);
    }
}
