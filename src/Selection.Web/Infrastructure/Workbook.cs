using System.IO.Compression;
using System.Xml.Linq;

namespace Selection.Infrastructure;

// 仅需一张纯文本工作表。用 BCL 打包 Open XML，学号保留前导零，用户文本不解释为公式。
public static class Workbook
{
    public static byte[] Create(List<string[]> rows)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            void Part(string path, XElement root)
            {
                using var entry = zip.CreateEntry(path).Open();
                root.Save(entry, SaveOptions.DisableFormatting);
            }
            XNamespace ct = "http://schemas.openxmlformats.org/package/2006/content-types";
            XNamespace rel = "http://schemas.openxmlformats.org/package/2006/relationships";
            XNamespace doc = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
            XNamespace sheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            var mime = "application/vnd.openxmlformats-officedocument.spreadsheetml.";
            Part("[Content_Types].xml", new XElement(ct + "Types",
                new XElement(ct + "Default", new XAttribute("Extension", "rels"), new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
                new XElement(ct + "Override", new XAttribute("PartName", "/xl/workbook.xml"), new XAttribute("ContentType", mime + "sheet.main+xml")),
                new XElement(ct + "Override", new XAttribute("PartName", "/xl/worksheets/sheet1.xml"), new XAttribute("ContentType", mime + "worksheet+xml"))));
            XElement Link(string type, string target) => new(rel + "Relationships", new XElement(rel + "Relationship",
                new XAttribute("Id", "rId1"), new XAttribute("Type", doc.NamespaceName + "/" + type), new XAttribute("Target", target)));
            Part("_rels/.rels", Link("officeDocument", "xl/workbook.xml"));
            Part("xl/_rels/workbook.xml.rels", Link("worksheet", "worksheets/sheet1.xml"));
            Part("xl/workbook.xml", new XElement(sheet + "workbook", new XAttribute(XNamespace.Xmlns + "r", doc.NamespaceName),
                new XElement(sheet + "sheets", new XElement(sheet + "sheet", new XAttribute("name", "毕设双选名单"),
                    new XAttribute("sheetId", "1"), new XAttribute(doc + "id", "rId1")))));
            int[] widths = [12, 18, 16, 30, 14, 48, 28];
            Part("xl/worksheets/sheet1.xml", new XElement(sheet + "worksheet",
                new XElement(sheet + "cols", widths.Select((width, i) => new XElement(sheet + "col",
                    new XAttribute("min", i + 1), new XAttribute("max", i + 1), new XAttribute("width", width), new XAttribute("customWidth", 1)))),
                new XElement(sheet + "sheetData", rows.Select((row, i) => new XElement(sheet + "row", new XAttribute("r", i + 1),
                    row.Select((value, j) => new XElement(sheet + "c", new XAttribute("r", $"{(char)('A' + j)}{i + 1}"),
                        new XAttribute("t", "inlineStr"), new XElement(sheet + "is", new XElement(sheet + "t", value)))))))));
        }
        return stream.ToArray();
    }
}
