using Microsoft.AspNetCore.Mvc;
using FrontOfficeERP.Models;
using FrontOfficeERP.Services;

namespace FrontOfficeERP.Controllers
{
    public class WordFormatterController : Controller
    {
        private readonly ThesisFormatterService _thesisFormatter;
        private readonly AuthService _auth;

        public WordFormatterController(ThesisFormatterService thesisFormatter, AuthService auth)
        {
            _thesisFormatter = thesisFormatter;
            _auth = auth;
        }

        private bool IsAdmin()
        {
            if (HttpContext.Session.GetInt32("IsAdmin") == 1) return true;
            if (HttpContext.Session.GetString("Role") == "Admin") return true;
            return false;
        }

        // GET: /WordFormatter
        [HttpGet]
        public IActionResult Index()
        {
            var userId = _auth.GetCurrentUserId();
            if (userId <= 0)
                return RedirectToAction("Login", "Account");

            return View(new ThesisFormatSettings());
        }

        // POST: /WordFormatter/Generate
        [HttpPost]
        public IActionResult Generate([FromForm] ThesisFormatSettings settings)
        {
            var userId = _auth.GetCurrentUserId();
            if (userId <= 0)
                return Json(new { success = false, message = "Not logged in." });

            try
            {
                var (fileBytes, fileName, errorMessage) = _thesisFormatter.GenerateThesis(settings);

                if (!string.IsNullOrEmpty(errorMessage))
                    return Json(new { success = false, message = errorMessage });

                return File(fileBytes, "application/vnd.openxmlformats-officedocument.wordprocessingml.document", fileName);
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error: " + ex.Message });
            }
        }

        // POST: /WordFormatter/UploadAndFormat
        [HttpPost]
        [RequestSizeLimit(50_000_000)] // 50 MB max
        public async Task<IActionResult> UploadAndFormat([FromForm] ThesisFormatSettings settings, IFormFile? uploadedFile)
        {
            var userId = _auth.GetCurrentUserId();
            if (userId <= 0)
                return Json(new { success = false, message = "Not logged in." });

            try
            {
                if (uploadedFile == null || uploadedFile.Length == 0)
                    return Json(new { success = false, message = "Please select a Word file (.docx) to upload." });

                // Validate file extension
                var ext = System.IO.Path.GetExtension(uploadedFile.FileName).ToLowerInvariant();
                if (ext != ".docx")
                    return Json(new { success = false, message = "Only .docx files are supported. Please upload a Microsoft Word document." });

                using var ms = new MemoryStream();
                await uploadedFile.CopyToAsync(ms);
                var fileBytes = ms.ToArray();

                var (resultBytes, fileName, errorMessage) = _thesisFormatter.FormatExistingDocument(fileBytes, uploadedFile.FileName, settings);

                if (!string.IsNullOrEmpty(errorMessage))
                    return Json(new { success = false, message = errorMessage });

                return File(resultBytes, "application/vnd.openxmlformats-officedocument.wordprocessingml.document", fileName);
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error: " + ex.Message });
            }
        }

        // GET: /WordFormatter/LoadPreset?preset=APA
        [HttpGet]
        public JsonResult LoadPreset(string preset)
        {
            if (ThesisPresets.Templates.TryGetValue(preset, out var settings))
            {
                return Json(new
                {
                    success = true,
                    data = new
                    {
                        settings.PaperSize, settings.Orientation,
                        settings.MarginTop, settings.MarginBottom, settings.MarginLeft, settings.MarginRight,
                        settings.BodyFontFamily, settings.HeadingFontFamily,
                        settings.BodyFontSize, settings.BodyLineSpacing, settings.BodyTextAlignment,
                        settings.ChapterTitleFontSize, settings.SectionHeadingFontSize,
                        settings.SubsectionHeadingFontSize, settings.SubSubsectionFontSize,
                        settings.ChapterTitleBold, settings.ChapterTitleUppercase,
                        settings.SectionHeadingBold, settings.SubsectionBold, settings.SubsectionItalic,
                        settings.SubSubsectionBold,
                        settings.FirstLineIndent, settings.ParagraphSpacingAfter,
                        settings.HeadingSpacingBefore, settings.HeadingSpacingAfter,
                        settings.PreliminaryPageNumberFormat, settings.MainPageNumberFormat,
                        settings.PageNumberPosition,
                        settings.IncludeTitlePage, settings.IncludeTableOfContents,
                        settings.IncludeListOfFigures, settings.IncludeListOfTables,
                        settings.IncludeListOfAbbreviations, settings.IncludeAcknowledgement,
                        settings.IncludeAbstract, settings.IncludeDeclaration, settings.IncludeCertificate,
                        settings.FigureCaptionPrefix, settings.TableCaptionPrefix,
                        settings.CaptionFontSize, settings.CaptionBold,
                        settings.TocHeadingLevels, settings.TocIncludePageNumbers, settings.TocLeaderChar,
                        settings.CitationStyle,
                        settings.BlockQuoteLeftIndent, settings.BlockQuoteRightIndent,
                        settings.BlockQuoteLineSpacing
                    }
                });
            }
            return Json(new { success = false, message = "Preset not found." });
        }
    }
}
