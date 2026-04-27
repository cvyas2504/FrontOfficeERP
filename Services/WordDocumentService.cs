using System.Xml.Linq;
using System.IO.Compression;

namespace FrontOfficeERP.Services
{
    public class WordDocumentService
    {
        /// <summary>
        /// Parse a .docx file and extract all text content + tables as HTML.
        /// No external NuGet package needed - .docx is just a ZIP with XML inside.
        /// </summary>
        public async Task<WordExtractResult> ParseAsync(Stream fileStream, string fileName)
        {
            var result = new WordExtractResult { FileName = fileName, UploadedAt = DateTime.Now };

            try
            {
                // .docx files are ZIP archives containing word/document.xml
                using var archive = new ZipArchive(fileStream, ZipArchiveMode.Read, true);

                var docEntry = archive.GetEntry("word/document.xml");
                if (docEntry == null)
                {
                    result.Error = "Invalid .docx file: word/document.xml not found inside.";
                    return result;
                }

                using var docStream = docEntry.Open();
                var xdoc = XDocument.Load(docStream);

                // Word XML namespace
                var w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";

                // Extract the document body
                var body = xdoc.Root?.Element(XName.Get("body", w));
                if (body == null)
                {
                    result.Error = "Invalid .docx: no body element found.";
                    return result;
                }

                var htmlParts = new List<string>();
                var plainParts = new List<string>();

                // Process each child element of the body
                foreach (var element in body.Elements())
                {
                    var localName = element.Name.LocalName;

                    if (localName == "p")
                    {
                        // Paragraph
                        var text = GetParagraphText(element, w);
                        var isBold = element.Descendants(XName.Get("b", w)).Any() ||
                                    element.Descendants(XName.Get("bCs", w)).Any();

                        if (!string.IsNullOrWhiteSpace(text))
                        {
                            plainParts.Add(text);
                            if (isBold)
                                htmlParts.Add("<h4 style='margin:4px 0;font-weight:700;color:#e2e8f0;'>" + EscapeHtml(text) + "</h4>");
                            else
                                htmlParts.Add("<p style='margin:3px 0;color:#cbd5e1;line-height:1.5;'>" + EscapeHtml(text) + "</p>");
                        }
                    }
                    else if (localName == "tbl")
                    {
                        // Table
                        var tableResult = ExtractTable(element, w);
                        if (!string.IsNullOrEmpty(tableResult.Html))
                        {
                            htmlParts.Add(tableResult.Html);
                            plainParts.Add(tableResult.Plain);
                        }
                    }
                }

                // Also extract from headers (useful for title)
                foreach (var headerEntry in archive.Entries.Where(e => e.FullName.StartsWith("word/header") && e.FullName.EndsWith(".xml")))
                {
                    using var headerStream = headerEntry.Open();
                    var headerDoc = XDocument.Load(headerStream);
                    var headerBody = headerDoc.Root?.Element(XName.Get("body", w));
                    if (headerBody != null)
                    {
                        foreach (var p in headerBody.Descendants(XName.Get("p", w)))
                        {
                            var text = GetParagraphText(p, w);
                            if (!string.IsNullOrWhiteSpace(text))
                            {
                                plainParts.Insert(0, text);
                                htmlParts.Insert(0, "<p style='margin:3px 0;color:#94a3b8;font-style:italic;font-size:0.85rem;'>" + EscapeHtml(text) + "</p>");
                            }
                        }
                    }
                }

                result.HtmlContent = string.Join("\n", htmlParts);
                result.PlainText = string.Join("\n", plainParts);
                result.Success = true;
                result.RowCount = result.PlainText.Split('\n').Length;
            }
            catch (Exception ex)
            {
                result.Error = "Failed to parse Word file: " + ex.Message;
                result.Success = false;
            }

            return result;
        }

        private string GetParagraphText(XElement paragraph, string w)
        {
            var textNodes = paragraph.Descendants(XName.Get("t", w));
            return string.Join("", textNodes.Select(t => t.Value));
        }

        private TableResult ExtractTable(XElement table, string w)
        {
            var rows = table.Elements(XName.Get("tr", w)).ToList();
            if (rows.Count == 0) return new TableResult();

            var htmlRows = new List<string>();
            var plainRows = new List<string>();

            for (int i = 0; i < rows.Count; i++)
            {
                var cells = rows[i].Elements(XName.Get("tc", w)).ToList();
                if (cells.Count == 0) continue;

                var isHeader = i == 0;
                var htmlCells = new List<string>();
                var plainCells = new List<string>();

                foreach (var cell in cells)
                {
                    // Handle merged cells (gridSpan)
                    var gridSpan = cell.Descendants(XName.Get("gridSpan", w)).FirstOrDefault();
                    var span = gridSpan?.Attribute(XName.Get("val", w))?.Value;
                    var spanAttr = !string.IsNullOrEmpty(span) && span != "1" ? " colspan=\"" + span + "\"" : "";

                    var cellText = string.Join(" ", cell.Descendants(XName.Get("p", w)).Select(p => GetParagraphText(p, w))).Trim();
                    plainCells.Add(cellText);

                    if (isHeader)
                        htmlCells.Add("<th" + spanAttr + " style='padding:8px 12px;background:rgba(99,102,241,0.3);color:#e2e8f0;font-weight:700;font-size:0.82rem;border:1px solid rgba(99,102,241,0.25);white-space:nowrap;'>" + EscapeHtml(cellText) + "</th>");
                    else
                        htmlCells.Add("<td" + spanAttr + " style='padding:7px 12px;color:#cbd5e1;font-size:0.8rem;border:1px solid rgba(100,116,139,0.2);'>" + EscapeHtml(cellText) + "</td>");
                }

                var bgColor = i % 2 == 0 ? "rgba(30,41,59,0.5)" : "rgba(15,23,42,0.5)";
                htmlRows.Add("<tr style=\"background:" + bgColor + ";\">" + string.Join("", htmlCells) + "</tr>");
                plainRows.Add(string.Join(" | ", plainCells));
            }

            var html = "<table style='width:100%;border-collapse:collapse;margin:8px 0;'>" + string.Join("", htmlRows) + "</table>";
            var plain = string.Join("\n", plainRows);

            return new TableResult { Html = html, Plain = plain };
        }

        private string EscapeHtml(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
        }

        private class TableResult
        {
            public string Html { get; set; } = "";
            public string Plain { get; set; } = "";
        }
    }

    public class WordExtractResult
    {
        public bool Success { get; set; }
        public string? Error { get; set; }
        public string FileName { get; set; } = "";
        public string HtmlContent { get; set; } = "";
        public string PlainText { get; set; } = "";
        public DateTime UploadedAt { get; set; }
        public int RowCount { get; set; }
    }
}
