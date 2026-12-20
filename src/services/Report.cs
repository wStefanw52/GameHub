using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;

sealed partial class Store
{
    public void ExportPlayers(Stream stream){
        var players=Accounts().OrderByDescending(x=>x.seconds);
        using var zip=new ZipArchive(stream,ZipArchiveMode.Create,true);
        void Write(string file,XElement document){
            using var output=zip.CreateEntry(file).Open();
            document.Save(output,SaveOptions.DisableFormatting);
        }
        XNamespace types="http://schemas.openxmlformats.org/package/2006/content-types";
        XNamespace rel="http://schemas.openxmlformats.org/package/2006/relationships";
        XNamespace sheet="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        XNamespace links="http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        XElement TypeEntry(string path,string kind)=>new(types+"Override",new XAttribute("PartName",path),
            new XAttribute("ContentType","application/vnd.openxmlformats-officedocument.spreadsheetml."+kind+"+xml"));
        Write("[Content_Types].xml",new XElement(types+"Types",
            new XElement(types+"Default",new XAttribute("Extension","rels"),new XAttribute("ContentType","application/vnd.openxmlformats-package.relationships+xml")),
            TypeEntry("/xl/workbook.xml","sheet.main"),TypeEntry("/xl/worksheets/sheet1.xml","worksheet")));
        XElement Link(string kind,string file)=>new(rel+"Relationships",new XElement(rel+"Relationship",
            new XAttribute("Id","rId1"),new XAttribute("Type",links.NamespaceName+"/"+kind),new XAttribute("Target",file)));
        Write("_rels/.rels",Link("officeDocument","xl/workbook.xml"));
        Write("xl/_rels/workbook.xml.rels",Link("worksheet","worksheets/sheet1.xml"));
        Write("xl/workbook.xml",new XElement(sheet+"workbook",new XElement(sheet+"sheets",new XElement(sheet+"sheet",
            new XAttribute("name","Игроки"),new XAttribute("sheetId",1),new XAttribute(links+"id","rId1")))));
        var rows=new XElement(sheet+"sheetData");
        void Row(params object[] values)=>rows.Add(new XElement(sheet+"row",values.Select(v=>v is string
            ?new XElement(sheet+"c",new XAttribute("t","inlineStr"),new XElement(sheet+"is",new XElement(sheet+"t",v)))
            :new XElement(sheet+"c",new XElement(sheet+"v",v)))));
        Row("Имя","Роль","Доступ","Игры","Сеансы","Секунды","Награды");
        foreach(var p in players){
            var until=Suspended(p.id);
            Row(p.name,p.admin?"Администратор":"Игрок",p.locked?"Закрыт":until?.ToString("до dd.MM.yyyy HH:mm")??"Открыт",
                Number("SELECT count(*) FROM games WHERE owner=$p0 AND id NOT IN (SELECT game FROM trash)",p.id),
                Number("SELECT count(*) FROM visits v JOIN games g ON g.id=v.game WHERE owner=$p0 AND g.id NOT IN (SELECT game FROM trash)",p.id),p.seconds,
                Number("SELECT count(*) FROM awards WHERE owner=$p0",p.id));
        }
        Write("xl/worksheets/sheet1.xml",new XElement(sheet+"worksheet",new XElement(sheet+"cols",new XElement(sheet+"col",
            new XAttribute("min",1),new XAttribute("max",7),new XAttribute("width",26),new XAttribute("customWidth",1))),rows));
    }
}
