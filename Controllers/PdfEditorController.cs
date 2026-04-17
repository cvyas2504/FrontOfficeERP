using Microsoft.AspNetCore.Mvc;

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

        [HttpPost]
        public async Task<IActionResult> UploadPdf(IFormFile file)
        {
            if (file == null || file.Length == 0) return Json(new { success = false, message = "No file selected" });

            var uploads = Path.Combine(_env.WebRootPath, "uploads", "pdf");
            Directory.CreateDirectory(uploads);

            var fileName = $"{Guid.NewGuid()}_{Path.GetFileName(file.FileName)}";
            var filePath = Path.Combine(uploads, fileName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            return Json(new { success = true, filePath = $"/uploads/pdf/{fileName}", fileName });
        }

        [HttpPost]
        public IActionResult ConvertToExcel(string pdfFilePath)
        {
            try
            {
                // Use iTextSharp to extract text from PDF
                var fullPath = Path.Combine(_env.WebRootPath, pdfFilePath.TrimStart('/'));
                if (!System.IO.File.Exists(fullPath)) return Json(new { success = false, message = "PDF file not found" });

                using var reader = new iTextSharp.text.pdf.PdfReader(fullPath);
                var sb = new System.Text.StringBuilder();

                for (int i = 1; i <= reader.NumberOfPages; i++)
                {
                    var pageText = iTextSharp.text.pdf.parser.PdfTextExtractor.GetTextFromPage(reader, i);
                    sb.AppendLine(pageText);
                }

                // Create Excel from extracted text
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

        [HttpPost]
        public IActionResult ConvertToWord(string pdfFilePath)
        {
            try
            {
                var fullPath = Path.Combine(_env.WebRootPath, pdfFilePath.TrimStart('/'));
                if (!System.IO.File.Exists(fullPath)) return Json(new { success = false, message = "PDF file not found" });

                using var reader = new iTextSharp.text.pdf.PdfReader(fullPath);
                var sb = new System.Text.StringBuilder();

                for (int i = 1; i <= reader.NumberOfPages; i++)
                {
                    var pageText = iTextSharp.text.pdf.parser.PdfTextExtractor.GetTextFromPage(reader, i);
                    sb.AppendLine(pageText);
                    sb.AppendLine();
                }

                // Create a simple Word document (HTML-based .doc)
                var wordContent = $@"
                <html xmlns:o='urn:schemas-microsoft-com:office:office' 
                      xmlns:w='urn:schemas-microsoft-com:office:word'>
                <head><meta charset='utf-8'></head>
                <body style='font-family:Calibri;font-size:11pt;'>
                    <h1>Converted PDF Document</h1>
                    <pre style='white-space:pre-wrap;'>{System.Web.HttpUtility.HtmlEncode(sb.ToString())}</pre>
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

        [HttpPost]
        public async Task<IActionResult> MergePdfs(List<IFormFile> files)
        {
            try
            {
                if (files == null || files.Count < 2) return Json(new { success = false, message = "Select at least 2 PDF files" });

                var uploads = Path.Combine(_env.WebRootPath, "uploads", "pdf");
                Directory.CreateDirectory(uploads);

                var outputStream = new MemoryStream();
                var pdfCopy = new iTextSharp.text.pdf.PdfCopy(
                    new iTextSharp.text.Document(), outputStream);

                pdfCopy.Open();

                foreach (var file in files)
                {
                    var tempPath = Path.Combine(uploads, $"temp_{Guid.NewGuid()}.pdf");
                    using (var fs = new FileStream(tempPath, FileMode.Create))
                    {
                        await file.CopyToAsync(fs);
                    }

                    var reader = new iTextSharp.text.pdf.PdfReader(tempPath);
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
