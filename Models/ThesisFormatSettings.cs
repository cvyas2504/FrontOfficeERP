using System.ComponentModel.DataAnnotations;

namespace FrontOfficeERP.Models
{
    public class ThesisFormatSettings
    {
        // ─── Title Page ───────────────────────────────────────
        [Required, MaxLength(300)]
        public string ThesisTitle { get; set; } = "";

        [Required, MaxLength(150)]
        public string AuthorName { get; set; } = "";

        [MaxLength(150)]
        public string? CoSupervisorName { get; set; }

        [Required, MaxLength(150)]
        public string SupervisorName { get; set; } = "";

        [Required, MaxLength(200)]
        public string DepartmentName { get; set; } = "";

        [Required, MaxLength(200)]
        public string UniversityName { get; set; } = "";

        [MaxLength(100)]
        public string? FacultyName { get; set; }

        [MaxLength(100)]
        public string? DegreeName { get; set; } = "Doctor of Philosophy";

        [MaxLength(50)]
        public string? SubmissionMonth { get; set; } = "April";

        public int SubmissionYear { get; set; } = DateTime.Now.Year;

        [MaxLength(20)]
        public string? EnrollmentNo { get; set; }

        // ─── Page Setup ──────────────────────────────────────
        public string PaperSize { get; set; } = "A4"; // A4, Letter, Legal
        public string Orientation { get; set; } = "Portrait"; // Portrait, Landscape

        // Margins in inches (Word uses twips, 1 inch = 1440 twips)
        public decimal MarginTop { get; set; } = 1.0m;      // typically 1.0" - 1.5"
        public decimal MarginBottom { get; set; } = 1.0m;
        public decimal MarginLeft { get; set; } = 1.5m;     // typically 1.5" for binding
        public decimal MarginRight { get; set; } = 1.0m;

        // ─── Typography ──────────────────────────────────────
        public string BodyFontFamily { get; set; } = "Times New Roman";
        public string HeadingFontFamily { get; set; } = "Times New Roman";
        public decimal BodyFontSize { get; set; } = 12m;      // pt
        public decimal BodyLineSpacing { get; set; } = 1.5m;  // 1.0, 1.15, 1.5, 2.0
        public string BodyTextAlignment { get; set; } = "Justified"; // Left, Center, Justified, Right

        // Heading sizes in pt
        public decimal ChapterTitleFontSize { get; set; } = 16m;
        public decimal SectionHeadingFontSize { get; set; } = 14m;
        public decimal SubsectionHeadingFontSize { get; set; } = 13m;
        public decimal SubSubsectionFontSize { get; set; } = 12m;

        // Heading styles
        public bool ChapterTitleBold { get; set; } = true;
        public bool ChapterTitleUppercase { get; set; } = true;
        public bool SectionHeadingBold { get; set; } = true;
        public bool SubsectionBold { get; set; } = true;
        public bool SubSubsectionBold { get; set; } = true;
        public bool SubsectionItalic { get; set; } = false;

        // ─── Paragraph Settings ──────────────────────────────
        public decimal FirstLineIndent { get; set; } = 0.5m;  // inches
        public decimal ParagraphSpacingAfter { get; set; } = 6m; // pt
        public decimal HeadingSpacingBefore { get; set; } = 24m; // pt
        public decimal HeadingSpacingAfter { get; set; } = 12m;  // pt

        // ─── Page Numbering ──────────────────────────────────
        public string PreliminaryPageNumberFormat { get; set; } = "RomanLower"; // RomanLower, RomanUpper, Arabic
        public string MainPageNumberFormat { get; set; } = "Arabic";
        public string PageNumberPosition { get; set; } = "BottomCenter"; // TopRight, BottomCenter, BottomRight
        public bool ShowPageNumberOnTitlePage { get; set; } = false;

        // ─── Header / Footer ─────────────────────────────────
        public string HeaderText { get; set; } = ""; // chapter title or custom
        public string HeaderPosition { get; set; } = "Right"; // Left, Center, Right
        public string FooterText { get; set; } = "";

        // ─── Auto-generated Sections ─────────────────────────
        public bool IncludeTitlePage { get; set; } = true;
        public bool IncludeTableOfContents { get; set; } = true;
        public bool IncludeListOfFigures { get; set; } = true;
        public bool IncludeListOfTables { get; set; } = true;
        public bool IncludeListOfAbbreviations { get; set; } = false;
        public bool IncludeAcknowledgement { get; set; } = true;
        public bool IncludeAbstract { get; set; } = true;
        public bool IncludeDeclaration { get; set; } = false;
        public bool IncludeCertificate { get; set; } = false;

        // ─── Content Sections ────────────────────────────────
        public string? AbstractText { get; set; }
        public string? AcknowledgementText { get; set; }
        public string? DeclarationText { get; set; }

        // ─── Caption Settings ────────────────────────────────
        public string FigureCaptionPrefix { get; set; } = "Figure";
        public string TableCaptionPrefix { get; set; } = "Table";
        public decimal CaptionFontSize { get; set; } = 10m;
        public bool CaptionBold { get; set; } = false;
        public string CaptionPosition { get; set; } = "Below"; // Above, Below

        // ─── Block Quote / Indentation ───────────────────────
        public decimal BlockQuoteLeftIndent { get; set; } = 0.5m;  // inches
        public decimal BlockQuoteRightIndent { get; set; } = 0.5m;
        public decimal BlockQuoteLineSpacing { get; set; } = 1.15m;

        // ─── Table of Contents Settings ──────────────────────
        public int TocHeadingLevels { get; set; } = 3; // how many heading levels in TOC
        public bool TocIncludePageNumbers { get; set; } = true;
        public string TocLeaderChar { get; set; } = "Dot"; // Dot, Dash, None

        // ─── Citation Style ──────────────────────────────────
        public string CitationStyle { get; set; } = "APA"; // APA, IEEE, MLA, Chicago, Harvard, Vancouver

        // ─── Preset Template ─────────────────────────────────
        public string? PresetTemplate { get; set; } // "APA", "IEEE", "MLA", "Chicago", "UniversityStandard"
    }

    // Helper class for preset templates
    public static class ThesisPresets
    {
        public static readonly Dictionary<string, ThesisFormatSettings> Templates = new()
        {
            ["UniversityStandard"] = new ThesisFormatSettings
            {
                PaperSize = "A4", Orientation = "Portrait",
                MarginTop = 1.0m, MarginBottom = 1.0m, MarginLeft = 1.5m, MarginRight = 1.0m,
                BodyFontFamily = "Times New Roman", HeadingFontFamily = "Times New Roman",
                BodyFontSize = 12m, BodyLineSpacing = 1.5m, BodyTextAlignment = "Justified",
                ChapterTitleFontSize = 16m, SectionHeadingFontSize = 14m,
                SubsectionHeadingFontSize = 13m, SubSubsectionFontSize = 12m,
                ChapterTitleBold = true, ChapterTitleUppercase = true,
                SectionHeadingBold = true, SubsectionBold = true, SubSubsectionBold = true,
                FirstLineIndent = 0.5m, ParagraphSpacingAfter = 6m,
                HeadingSpacingBefore = 24m, HeadingSpacingAfter = 12m,
                PreliminaryPageNumberFormat = "RomanLower",
                MainPageNumberFormat = "Arabic",
                PageNumberPosition = "BottomCenter",
                IncludeTitlePage = true, IncludeTableOfContents = true,
                IncludeListOfFigures = true, IncludeListOfTables = true,
                IncludeAcknowledgement = true, IncludeAbstract = true,
                FigureCaptionPrefix = "Figure", TableCaptionPrefix = "Table",
                CaptionFontSize = 10m, TocHeadingLevels = 3,
                TocIncludePageNumbers = true, TocLeaderChar = "Dot",
                CitationStyle = "APA", DegreeName = "Doctor of Philosophy",
                BlockQuoteLeftIndent = 0.5m, BlockQuoteRightIndent = 0.5m,
                BlockQuoteLineSpacing = 1.15m
            },
            ["APA"] = new ThesisFormatSettings
            {
                PaperSize = "Letter", Orientation = "Portrait",
                MarginTop = 1.0m, MarginBottom = 1.0m, MarginLeft = 1.0m, MarginRight = 1.0m,
                BodyFontFamily = "Times New Roman", HeadingFontFamily = "Times New Roman",
                BodyFontSize = 12m, BodyLineSpacing = 2.0m, BodyTextAlignment = "Left",
                ChapterTitleFontSize = 14m, SectionHeadingFontSize = 13m,
                SubsectionHeadingFontSize = 12m, SubSubsectionFontSize = 12m,
                ChapterTitleBold = true, ChapterTitleUppercase = false,
                SectionHeadingBold = true, SubsectionBold = true, SubsectionItalic = true,
                FirstLineIndent = 0.5m, ParagraphSpacingAfter = 0m,
                HeadingSpacingBefore = 12m, HeadingSpacingAfter = 0m,
                PreliminaryPageNumberFormat = "Arabic",
                MainPageNumberFormat = "Arabic",
                PageNumberPosition = "TopRight",
                IncludeTitlePage = true, IncludeTableOfContents = false,
                IncludeListOfFigures = false, IncludeListOfTables = false,
                IncludeAcknowledgement = false, IncludeAbstract = true,
                FigureCaptionPrefix = "Figure", TableCaptionPrefix = "Table",
                CaptionFontSize = 12m, TocHeadingLevels = 3,
                TocIncludePageNumbers = true, TocLeaderChar = "None",
                CitationStyle = "APA", DegreeName = "Doctor of Philosophy",
                BlockQuoteLeftIndent = 0.5m, BlockQuoteRightIndent = 0.5m,
                BlockQuoteLineSpacing = 2.0m
            },
            ["IEEE"] = new ThesisFormatSettings
            {
                PaperSize = "US Letter", Orientation = "Portrait",
                MarginTop = 1.0m, MarginBottom = 1.0m, MarginLeft = 0.75m, MarginRight = 0.75m,
                BodyFontFamily = "Times New Roman", HeadingFontFamily = "Times New Roman",
                BodyFontSize = 10m, BodyLineSpacing = 1.0m, BodyTextAlignment = "Justified",
                ChapterTitleFontSize = 24m, SectionHeadingFontSize = 12m,
                SubsectionHeadingFontSize = 10m, SubSubsectionFontSize = 10m,
                ChapterTitleBold = true, ChapterTitleUppercase = false,
                SectionHeadingBold = true, SubsectionBold = true, SubSubsectionBold = true,
                SubsectionItalic = true,
                FirstLineIndent = 0m, ParagraphSpacingAfter = 0m,
                HeadingSpacingBefore = 12m, HeadingSpacingAfter = 6m,
                PreliminaryPageNumberFormat = "RomanLower",
                MainPageNumberFormat = "Arabic",
                PageNumberPosition = "BottomCenter",
                IncludeTitlePage = true, IncludeTableOfContents = true,
                IncludeListOfFigures = true, IncludeListOfTables = true,
                IncludeAcknowledgement = true, IncludeAbstract = true,
                FigureCaptionPrefix = "Fig.", TableCaptionPrefix = "TABLE",
                CaptionFontSize = 8m, TocHeadingLevels = 3,
                TocIncludePageNumbers = true, TocLeaderChar = "Dot",
                CitationStyle = "IEEE", DegreeName = "Doctor of Philosophy",
                BlockQuoteLeftIndent = 0.25m, BlockQuoteRightIndent = 0.25m,
                BlockQuoteLineSpacing = 1.0m
            },
            ["MLA"] = new ThesisFormatSettings
            {
                PaperSize = "Letter", Orientation = "Portrait",
                MarginTop = 1.0m, MarginBottom = 1.0m, MarginLeft = 1.0m, MarginRight = 1.0m,
                BodyFontFamily = "Times New Roman", HeadingFontFamily = "Times New Roman",
                BodyFontSize = 12m, BodyLineSpacing = 2.0m, BodyTextAlignment = "Left",
                ChapterTitleFontSize = 12m, SectionHeadingFontSize = 12m,
                SubsectionHeadingFontSize = 12m, SubSubsectionFontSize = 12m,
                ChapterTitleBold = false, ChapterTitleUppercase = false,
                SectionHeadingBold = true, SubsectionBold = true, SubsectionItalic = true,
                FirstLineIndent = 0.5m, ParagraphSpacingAfter = 0m,
                HeadingSpacingBefore = 12m, HeadingSpacingAfter = 12m,
                PreliminaryPageNumberFormat = "RomanLower",
                MainPageNumberFormat = "Arabic",
                PageNumberPosition = "TopRight",
                IncludeTitlePage = false, IncludeTableOfContents = true,
                IncludeListOfFigures = false, IncludeListOfTables = false,
                IncludeAcknowledgement = false, IncludeAbstract = false,
                FigureCaptionPrefix = "Figure", TableCaptionPrefix = "Table",
                CaptionFontSize = 12m, TocHeadingLevels = 3,
                TocIncludePageNumbers = true, TocLeaderChar = "None",
                CitationStyle = "MLA", DegreeName = "Doctor of Philosophy",
                BlockQuoteLeftIndent = 1.0m, BlockQuoteRightIndent = 0m,
                BlockQuoteLineSpacing = 2.0m
            },
            ["Chicago"] = new ThesisFormatSettings
            {
                PaperSize = "US Letter", Orientation = "Portrait",
                MarginTop = 1.0m, MarginBottom = 1.0m, MarginLeft = 1.0m, MarginRight = 1.0m,
                BodyFontFamily = "Times New Roman", HeadingFontFamily = "Times New Roman",
                BodyFontSize = 12m, BodyLineSpacing = 2.0m, BodyTextAlignment = "Justified",
                ChapterTitleFontSize = 14m, SectionHeadingFontSize = 12m,
                SubsectionHeadingFontSize = 12m, SubSubsectionFontSize = 12m,
                ChapterTitleBold = true, ChapterTitleUppercase = true,
                SectionHeadingBold = true, SubsectionBold = true, SubsectionItalic = true,
                FirstLineIndent = 0.5m, ParagraphSpacingAfter = 0m,
                HeadingSpacingBefore = 24m, HeadingSpacingAfter = 12m,
                PreliminaryPageNumberFormat = "RomanLower",
                MainPageNumberFormat = "Arabic",
                PageNumberPosition = "BottomCenter",
                IncludeTitlePage = true, IncludeTableOfContents = true,
                IncludeListOfFigures = true, IncludeListOfTables = true,
                IncludeAcknowledgement = true, IncludeAbstract = true,
                FigureCaptionPrefix = "Figure", TableCaptionPrefix = "Table",
                CaptionFontSize = 10m, TocHeadingLevels = 3,
                TocIncludePageNumbers = true, TocLeaderChar = "Dot",
                CitationStyle = "Chicago", DegreeName = "Doctor of Philosophy",
                BlockQuoteLeftIndent = 0.5m, BlockQuoteRightIndent = 0.5m,
                BlockQuoteLineSpacing = 2.0m
            },
            ["Harvard"] = new ThesisFormatSettings
            {
                PaperSize = "A4", Orientation = "Portrait",
                MarginTop = 1.0m, MarginBottom = 1.0m, MarginLeft = 1.5m, MarginRight = 1.0m,
                BodyFontFamily = "Arial", HeadingFontFamily = "Arial",
                BodyFontSize = 12m, BodyLineSpacing = 2.0m, BodyTextAlignment = "Justified",
                ChapterTitleFontSize = 14m, SectionHeadingFontSize = 13m,
                SubsectionHeadingFontSize = 12m, SubSubsectionFontSize = 12m,
                ChapterTitleBold = true, ChapterTitleUppercase = false,
                SectionHeadingBold = true, SubsectionBold = true, SubsectionItalic = true,
                FirstLineIndent = 0.5m, ParagraphSpacingAfter = 8m,
                HeadingSpacingBefore = 18m, HeadingSpacingAfter = 6m,
                PreliminaryPageNumberFormat = "RomanLower",
                MainPageNumberFormat = "Arabic",
                PageNumberPosition = "BottomCenter",
                IncludeTitlePage = true, IncludeTableOfContents = true,
                IncludeListOfFigures = true, IncludeListOfTables = true,
                IncludeAcknowledgement = true, IncludeAbstract = true,
                FigureCaptionPrefix = "Figure", TableCaptionPrefix = "Table",
                CaptionFontSize = 10m, TocHeadingLevels = 3,
                TocIncludePageNumbers = true, TocLeaderChar = "Dot",
                CitationStyle = "Harvard", DegreeName = "Doctor of Philosophy",
                BlockQuoteLeftIndent = 1.0m, BlockQuoteRightIndent = 1.0m,
                BlockQuoteLineSpacing = 1.5m
            }
        };
    }
}
