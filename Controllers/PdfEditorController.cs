using Microsoft.AspNetCore.Mvc;
using iTextSharp.text;
using iTextSharp.text.pdf;

namespace FrontOfficeERP.Controllers
{
    public class PdfEditorController : Controller
    {
        private readonly IWebHostEnvironment _env;

        public PdfEditorController(IWebHostEnvironment env)
        {
            _env = env;
        }

        public IActionResult Index()
        {
            return View();
        }

        // ==================== HELPER: Safe path resolver ====================
        private string? ResolveSafePdfPath(string? pdfFilePath)
        {
            if (string.IsNullOrEmpty(pdfFilePath)) return null;
            var normalized = pdfFilePath.Replace("\\", "/").TrimStart('/');
            if (!normalized.StartsWith("uploads/pdf/")) return null;
            if (normalized.Contains("..")) return null;
            var fullPath = Path.Combine(_env.WebRootPath, normalized);
            if (!fullPath.StartsWith(_env.WebRootPath)) return null;
            return fullPath;
        }

        // ==================== HELPER: Parse hex color to BaseColor ====================
        private static BaseColor ParseColor(string hex, BaseColor fallback)
        {
            try
            {
                if (string.IsNullOrEmpty(hex)) return fallback;
                hex = hex.TrimStart('#');
                if (hex.Length == 6)
                    return new BaseColor(
                        Convert.ToInt32(hex.Substring(0, 2), 16),
                        Convert.ToInt32(hex.Substring(2, 4), 16),
                        Convert.ToInt32(hex.Substring(4, 6), 16));
            }
            catch { }
            return fallback;
        }

        // ==================== UPLOAD ====================
        [HttpPost]
        public async Task<IActionResult> UploadPdf(IFormFile file)
        {
            if (file == null || file.Length == 0)
                return Json(new { success = false, message = "No file selected" });

            var ext = Path.GetExtension(file.FileName)?.ToLowerInvariant();
            if (ext != ".pdf")
                return Json(new { success = false, message = "Only PDF files are allowed." });

            var uploads = Path.Combine(_env.WebRootPath, "uploads", "pdf");
            Directory.CreateDirectory(uploads);

            var fileName = $"{Guid.NewGuid()}.pdf";
            var filePath = Path.Combine(uploads, fileName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            int pageCount = 0;
            try
            {
                using var reader = new PdfReader(filePath);
                pageCount = reader.NumberOfPages;
            }
            catch { }

            return Json(new { success = true, filePath = $"/uploads/pdf/{fileName}", fileName, pageCount });
        }

        // ==================== EDIT: Add Text ====================
        [HttpPost]
        public IActionResult EditText(string pdfFilePath, string editText, float fontSize, string fontColor)
        {
            try
            {
                var fullPath = ResolveSafePdfPath(pdfFilePath);
                if (fullPath == null) return Json(new { success = false, message = "Invalid file path." });
                if (!System.IO.File.Exists(fullPath)) return Json(new { success = false, message = "PDF not found." });
                if (string.IsNullOrWhiteSpace(editText)) return Json(new { success = false, message = "Text is required." });

                var uploads = Path.Combine(_env.WebRootPath, "uploads", "pdf");
                Directory.CreateDirectory(uploads);

                var outputStream = new MemoryStream();
                using (var reader = new PdfReader(fullPath))
                using (var stamper = new PdfStamper(reader, outputStream))
                {
                    var bf = BaseFont.CreateFont(BaseFont.HELVETICA, BaseFont.WINANSI, BaseFont.EMBEDDED);
                    float fSize = fontSize > 0 ? fontSize : 12;
                    var color = ParseColor(fontColor, BaseColor.BLACK);

                    for (int i = 1; i <= reader.NumberOfPages; i++)
                    {
                        var cb = stamper.GetOverContent(i);
                        cb.SetColorFill(color);
                        cb.BeginText();
                        cb.SetFontAndSize(bf, fSize);
                        var rect = reader.GetPageSize(i);
                        cb.ShowTextAligned(PdfContentByte.ALIGN_CENTER, editText, rect.Width / 2f, 40f, 0f);
                        cb.EndText();
                    }
                }

                var resultFileName = $"Edited_{Guid.NewGuid()}.pdf";
                var resultPath = Path.Combine(uploads, resultFileName);
                System.IO.File.WriteAllBytes(resultPath, outputStream.ToArray());

                return Json(new { success = true, filePath = $"/uploads/pdf/{resultFileName}", message = "Text added successfully!" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error: " + ex.Message });
            }
        }

        // ==================== EDIT: Add Watermark ====================
        [HttpPost]
        public IActionResult AddWatermark(string pdfFilePath, string watermarkText, float fontSize, float opacity)
        {
            try
            {
                var fullPath = ResolveSafePdfPath(pdfFilePath);
                if (fullPath == null) return Json(new { success = false, message = "Invalid file path." });
                if (!System.IO.File.Exists(fullPath)) return Json(new { success = false, message = "PDF not found." });
                if (string.IsNullOrWhiteSpace(watermarkText)) return Json(new { success = false, message = "Watermark text is required." });

                var uploads = Path.Combine(_env.WebRootPath, "uploads", "pdf");
                Directory.CreateDirectory(uploads);

                var outputStream = new MemoryStream();
                using (var reader = new PdfReader(fullPath))
                using (var stamper = new PdfStamper(reader, outputStream))
                {
                    var bf = BaseFont.CreateFont(BaseFont.HELVETICA_BOLD, BaseFont.WINANSI, BaseFont.EMBEDDED);
                    float fSize = fontSize > 0 ? fontSize : 48f;
                    float fillOpacity = opacity > 0 && opacity <= 1 ? opacity : 0.3f;

                    for (int i = 1; i <= reader.NumberOfPages; i++)
                    {
                        var cb = stamper.GetOverContent(i);
                        // Save state, set transparency
                        var gs = new PdfGState();
                        gs.FillOpacity = fillOpacity;
                        cb.SetGState(gs);

                        cb.SetColorFill(new BaseColor(180, 180, 180));
                        cb.BeginText();
                        cb.SetFontAndSize(bf, fSize);
                        var rect = reader.GetPageSize(i);
                        // Diagonal watermark (45 degrees)
                        cb.ShowTextAligned(PdfContentByte.ALIGN_CENTER, watermarkText,
                            rect.Width / 2f, rect.Height / 2f, 45f);
                        cb.EndText();
                    }
                }

                var resultFileName = $"Edited_Watermark_{Guid.NewGuid()}.pdf";
                var resultPath = Path.Combine(uploads, resultFileName);
                System.IO.File.WriteAllBytes(resultPath, outputStream.ToArray());

                return Json(new { success = true, filePath = $"/uploads/pdf/{resultFileName}", message = "Watermark added!" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error: " + ex.Message });
            }
        }

        // ==================== EDIT: Add Page Numbers ====================
        [HttpPost]
        public IActionResult AddPageNumbers(string pdfFilePath)
        {
            try
            {
                var fullPath = ResolveSafePdfPath(pdfFilePath);
                if (fullPath == null) return Json(new { success = false, message = "Invalid file path." });
                if (!System.IO.File.Exists(fullPath)) return Json(new { success = false, message = "PDF not found." });

                var uploads = Path.Combine(_env.WebRootPath, "uploads", "pdf");
                Directory.CreateDirectory(uploads);

                var outputStream = new MemoryStream();
                using (var reader = new PdfReader(fullPath))
                using (var stamper = new PdfStamper(reader, outputStream))
                {
                    var bf = BaseFont.CreateFont(BaseFont.HELVETICA, BaseFont.WINANSI, BaseFont.EMBEDDED);
                    var totalPages = reader.NumberOfPages;

                    for (int i = 1; i <= totalPages; i++)
                    {
                        var cb = stamper.GetOverContent(i);
                        cb.SetColorFill(new BaseColor(100, 100, 100));
                        cb.BeginText();
                        cb.SetFontAndSize(bf, 9);
                        var rect = reader.GetPageSize(i);
                        cb.ShowTextAligned(PdfContentByte.ALIGN_CENTER,
                            $"Page {i} of {totalPages}", rect.Width / 2f, 25f, 0f);
                        cb.EndText();
                    }
                }

                var resultFileName = $"Edited_PageNums_{Guid.NewGuid()}.pdf";
                var resultPath = Path.Combine(uploads, resultFileName);
                System.IO.File.WriteAllBytes(resultPath, outputStream.ToArray());

                return Json(new { success = true, filePath = $"/uploads/pdf/{resultFileName}", message = "Page numbers added!" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error: " + ex.Message });
            }
        }

        // ==================== EDIT: Rotate Pages ====================
        [HttpPost]
        public IActionResult RotatePages(string pdfFilePath, int rotationDegrees, int? pageNumber)
        {
            try
            {
                if (rotationDegrees != 90 && rotationDegrees != 180 && rotationDegrees != 270)
                    return Json(new { success = false, message = "Rotation must be 90, 180, or 270 degrees." });

                var fullPath = ResolveSafePdfPath(pdfFilePath);
                if (fullPath == null) return Json(new { success = false, message = "Invalid file path." });
                if (!System.IO.File.Exists(fullPath)) return Json(new { success = false, message = "PDF not found." });

                var uploads = Path.Combine(_env.WebRootPath, "uploads", "pdf");
                Directory.CreateDirectory(uploads);

                var outputStream = new MemoryStream();
                using (var reader = new PdfReader(fullPath))
                using (var stamper = new PdfStamper(reader, outputStream))
                {
                    int startPage = pageNumber.HasValue ? pageNumber.Value : 1;
                    int endPage = pageNumber.HasValue ? pageNumber.Value : reader.NumberOfPages;

                    for (int i = startPage; i <= endPage; i++)
                    {
                        var pageDict = reader.GetPageN(i);
                        pageDict.Put(PdfName.ROTATE, new PdfNumber(rotationDegrees));
                    }
                }

                var resultFileName = $"Edited_Rotated_{Guid.NewGuid()}.pdf";
                var resultPath = Path.Combine(uploads, resultFileName);
                System.IO.File.WriteAllBytes(resultPath, outputStream.ToArray());

                return Json(new { success = true, filePath = $"/uploads/pdf/{resultFileName}", message = $"Pages rotated {rotationDegrees} degrees!" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error: " + ex.Message });
            }
        }

        // ==================== EDIT: Split PDF ====================
        [HttpPost]
        public IActionResult SplitPdf(string pdfFilePath, int splitType, int rangeStart, int rangeEnd)
        {
            try
            {
                var fullPath = ResolveSafePdfPath(pdfFilePath);
                if (fullPath == null) return Json(new { success = false, message = "Invalid file path." });
                if (!System.IO.File.Exists(fullPath)) return Json(new { success = false, message = "PDF not found." });

                var uploads = Path.Combine(_env.WebRootPath, "uploads", "pdf");
                Directory.CreateDirectory(uploads);
                var splitFiles = new List<object>();

                using (var reader = new PdfReader(fullPath))
                {
                    int totalPages = reader.NumberOfPages;

                    if (splitType == 1) // Individual pages
                    {
                        for (int i = 1; i <= totalPages; i++)
                        {
                            var output = new MemoryStream();
                            var document = new Document(reader.GetPageSize(i));
                            var copy = new PdfCopy(document, output);
                            copy.Open();
                            copy.AddPage(copy.GetImportedPage(reader, i));
                            copy.Close();

                            var splitFileName = $"Split_Page{i}_{Guid.NewGuid():N}.pdf";
                            var splitPath = Path.Combine(uploads, splitFileName);
                            System.IO.File.WriteAllBytes(splitPath, output.ToArray());
                            splitFiles.Add(new { fileName = splitFileName, page = i, filePath = $"/uploads/pdf/{splitFileName}" });
                        }
                    }
                    else if (splitType == 2) // By range
                    {
                        if (rangeStart < 1 || rangeEnd > totalPages || rangeStart > rangeEnd)
                            return Json(new { success = false, message = $"Invalid range. PDF has {totalPages} pages." });

                        var output = new MemoryStream();
                        var document = new Document(reader.GetPageSize(Math.Min(rangeStart, totalPages)));
                        var copy = new PdfCopy(document, output);
                        copy.Open();

                        for (int i = rangeStart; i <= rangeEnd; i++)
                        {
                            copy.AddPage(copy.GetImportedPage(reader, i));
                        }
                        copy.Close();

                        var splitFileName = $"Split_P{rangeStart}-{rangeEnd}_{Guid.NewGuid():N}.pdf";
                        var splitPath = Path.Combine(uploads, splitFileName);
                        System.IO.File.WriteAllBytes(splitPath, output.ToArray());
                        splitFiles.Add(new { fileName = splitFileName, pages = $"{rangeStart}-{rangeEnd}", filePath = $"/uploads/pdf/{splitFileName}" });
                    }
                }

                return Json(new { success = true, message = $"Split into {splitFiles.Count} file(s)!", files = splitFiles });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error: " + ex.Message });
            }
        }

        // ==================== EDIT: Delete Pages ====================
        [HttpPost]
        public IActionResult DeletePages(string pdfFilePath, string pagesToDelete)
        {
            try
            {
                var fullPath = ResolveSafePdfPath(pdfFilePath);
                if (fullPath == null) return Json(new { success = false, message = "Invalid file path." });
                if (!System.IO.File.Exists(fullPath)) return Json(new { success = false, message = "PDF not found." });
                if (string.IsNullOrWhiteSpace(pagesToDelete))
                    return Json(new { success = false, message = "Specify pages to delete (e.g., 1,3,5)" });

                var pageNumbers = new HashSet<int>();
                foreach (var p in pagesToDelete.Split(',', StringSplitOptions.RemoveEmptyEntries))
                {
                    if (int.TryParse(p.Trim(), out int pn))
                        pageNumbers.Add(pn);
                }

                if (pageNumbers.Count == 0)
                    return Json(new { success = false, message = "No valid page numbers provided." });

                var uploads = Path.Combine(_env.WebRootPath, "uploads", "pdf");
                Directory.CreateDirectory(uploads);

                var output = new MemoryStream();
                using (var reader = new PdfReader(fullPath))
                {
                    var document = new Document(reader.GetPageSize(1));
                    var copy = new PdfCopy(document, output);
                    copy.Open();

                    for (int i = 1; i <= reader.NumberOfPages; i++)
                    {
                        if (!pageNumbers.Contains(i))
                        {
                            copy.AddPage(copy.GetImportedPage(reader, i));
                        }
                    }
                    copy.Close();
                }

                var resultFileName = $"Edited_DeletedPages_{Guid.NewGuid()}.pdf";
                var resultPath = Path.Combine(uploads, resultFileName);
                System.IO.File.WriteAllBytes(resultPath, output.ToArray());

                return Json(new { success = true, filePath = $"/uploads/pdf/{resultFileName}", message = $"Deleted {pageNumbers.Count} page(s)." });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error: " + ex.Message });
            }
        }

        // ==================== CONVERT: PDF to Excel ====================
        [HttpPost]
        public IActionResult ConvertToExcel(string pdfFilePath)
        {
            try
            {
                var fullPath = ResolveSafePdfPath(pdfFilePath);
                if (fullPath == null) return Json(new { success = false, message = "Invalid file path." });
                if (!System.IO.File.Exists(fullPath)) return Json(new { success = false, message = "PDF file not found" });

                using var reader = new PdfReader(fullPath);
                var sb = new System.Text.StringBuilder();

                for (int i = 1; i <= reader.NumberOfPages; i++)
                {
                    var pageText = iTextSharp.text.pdf.parser.PdfTextExtractor.GetTextFromPage(reader, i);
                    sb.AppendLine(pageText);
                }

                using var workbook = new ClosedXML.Excel.XLWorkbook();
                var worksheet = workbook.Worksheets.Add("PDF Content");

                var lines = sb.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < lines.Length; i++)
                {
                    worksheet.Cell(i + 1, 1).Value = lines[i].Trim();
                }

                using var stream = new MemoryStream();
                workbook.SaveAs(stream);

                var excelFileName = $"Converted_{Guid.NewGuid()}.xlsx";
                var excelPath = Path.Combine(_env.WebRootPath, "uploads", "excel", excelFileName);
                var excelDir = Path.GetDirectoryName(excelPath);
                if (!string.IsNullOrEmpty(excelDir))
                    Directory.CreateDirectory(excelDir);
                System.IO.File.WriteAllBytes(excelPath, stream.ToArray());

                return Json(new { success = true, filePath = $"/uploads/excel/{excelFileName}" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        // ==================== CONVERT: PDF to Word ====================
        [HttpPost]
        public IActionResult ConvertToWord(string pdfFilePath)
        {
            try
            {
                var fullPath = ResolveSafePdfPath(pdfFilePath);
                if (fullPath == null) return Json(new { success = false, message = "Invalid file path." });
                if (!System.IO.File.Exists(fullPath)) return Json(new { success = false, message = "PDF file not found" });

                using var reader = new PdfReader(fullPath);
                var sb = new System.Text.StringBuilder();

                for (int i = 1; i <= reader.NumberOfPages; i++)
                {
                    var pageText = iTextSharp.text.pdf.parser.PdfTextExtractor.GetTextFromPage(reader, i);
                    sb.AppendLine(pageText);
                    sb.AppendLine();
                }

                var encodedText = System.Net.WebUtility.HtmlEncode(sb.ToString());
                var wordContent = $@"
                <html xmlns:o='urn:schemas-microsoft-com:office:office' 
                      xmlns:w='urn:schemas-microsoft-com:office:word'>
                <head><meta charset='utf-8'></head>
                <body style='font-family:Calibri;font-size:11pt;'>
                    <h1>Converted PDF Document</h1>
                    <pre style='white-space:pre-wrap;'>{encodedText}</pre>
                </body></html>";

                var wordFileName = $"Converted_{Guid.NewGuid()}.doc";
                var wordPath = Path.Combine(_env.WebRootPath, "uploads", "word", wordFileName);
                var wordDir = Path.GetDirectoryName(wordPath);
                if (!string.IsNullOrEmpty(wordDir))
                    Directory.CreateDirectory(wordDir);
                System.IO.File.WriteAllText(wordPath, wordContent);

                return Json(new { success = true, filePath = $"/uploads/word/{wordFileName}" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        // ==================== MERGE: Multiple PDFs ====================
        [HttpPost]
        public async Task<IActionResult> MergePdfs(List<IFormFile> files)
        {
            try
            {
                if (files == null || files.Count < 2)
                    return Json(new { success = false, message = "Select at least 2 PDF files" });

                var uploads = Path.Combine(_env.WebRootPath, "uploads", "pdf");
                Directory.CreateDirectory(uploads);

                var outputStream = new MemoryStream();
                var pdfCopy = new PdfCopy(new Document(), outputStream);
                pdfCopy.Open();

                foreach (var file in files)
                {
                    var ext = Path.GetExtension(file.FileName)?.ToLowerInvariant();
                    if (ext != ".pdf") continue;

                    var tempPath = Path.Combine(uploads, $"temp_{Guid.NewGuid()}.pdf");
                    using (var fs = new FileStream(tempPath, FileMode.Create))
                    {
                        await file.CopyToAsync(fs);
                    }

                    var reader = new PdfReader(tempPath);
                    for (int i = 1; i <= reader.NumberOfPages; i++)
                    {
                        pdfCopy.AddPage(pdfCopy.GetImportedPage(reader, i));
                    }
                    reader.Close();
                    System.IO.File.Delete(tempPath);
                }

                pdfCopy.Close();

                var mergedFileName = $"Merged_{Guid.NewGuid()}.pdf";
                var mergedPath = Path.Combine(uploads, mergedFileName);
                System.IO.File.WriteAllBytes(mergedPath, outputStream.ToArray());

                return Json(new { success = true, filePath = $"/uploads/pdf/{mergedFileName}" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }
    }
}
