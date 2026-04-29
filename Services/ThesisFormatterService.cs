using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using FrontOfficeERP.Models;

namespace FrontOfficeERP.Services
{
    public class ThesisFormatterService
    {
        // ─── MAIN ENTRY POINT ────────────────────────────────

        public (byte[] FileBytes, string FileName, string ErrorMessage) GenerateThesis(ThesisFormatSettings s)
        {
            try
            {
                using var ms = new MemoryStream();
                using var doc = WordprocessingDocument.Create(ms, WordprocessingDocumentType.Document);

                var mainPart = doc.AddMainDocumentPart();
                mainPart.Document = new Document(new Body());
                var body = mainPart.Document.Body;

                // Add styles
                AddStylesToDocument(mainPart, s);

                // Build sections
                if (s.IncludeTitlePage) AddTitlePage(body, s);
                if (s.IncludeCertificate) { AddPageBreak(body); AddCertificate(body, s); }
                if (s.IncludeDeclaration) { AddPageBreak(body); AddDeclaration(body, s); }
                if (s.IncludeAcknowledgement) { AddPageBreak(body); AddAcknowledgement(body, s); }
                if (s.IncludeAbstract) { AddPageBreak(body); AddAbstract(body, s); }
                if (s.IncludeTableOfContents) { AddPageBreak(body); AddTableOfContents(body, s); }
                if (s.IncludeListOfFigures) { AddPageBreak(body); AddListOfFigures(body, s); }
                if (s.IncludeListOfTables) { AddPageBreak(body); AddListOfTables(body, s); }
                if (s.IncludeListOfAbbreviations) { AddPageBreak(body); AddListOfAbbreviations(body, s); }

                AddPageBreak(body);
                AddChapter(body, "CHAPTER 1", "INTRODUCTION", s, Ch1Sections);
                AddPageBreak(body);
                AddChapter(body, "CHAPTER 2", "LITERATURE REVIEW", s, Ch2Sections);
                AddPageBreak(body);
                AddChapter(body, "CHAPTER 3", "METHODOLOGY", s, Ch3Sections);
                AddPageBreak(body);
                AddChapter4Results(body, s);
                AddPageBreak(body);
                AddChapter(body, "CHAPTER 5", "DISCUSSION", s, Ch5Sections);
                AddPageBreak(body);
                AddChapter6Conclusion(body, s);
                AddPageBreak(body);
                AddReferences(body, s);
                AddPageBreak(body);
                AddAppendices(body, s);

                // Page size + margins on final section
                AddSectionProps(body, s);

                doc.Dispose();
                var fileName = SanitizeFileName(s.ThesisTitle + "_Thesis.docx");
                return (ms.ToArray(), fileName, "");
            }
            catch (Exception ex)
            {
                return (Array.Empty<byte>(), "", "Error: " + ex.Message);
            }
        }

        // ─── CHAPTER DATA ────────────────────────────────────

        private static readonly (string Title, string Body)[] Ch1Sections = {
            ("1.1 Background", "[Provide comprehensive background information about your research area. Introduce the general topic, explain why this area of study is important, and gradually narrow down to the specific research problem. Include relevant historical context, current state of knowledge, and the evolution of thought in this field. Cite key publications and landmark studies that have shaped the current understanding of the research domain.]"),
            ("1.2 Problem Statement", "[Clearly and concisely articulate the specific problem or gap in knowledge that your research addresses. Explain what is currently unknown or poorly understood in the existing literature. Describe the practical or theoretical challenges that motivate this research.]"),
            ("1.3 Research Objectives", "[List the specific objectives of your research. These should be clear, measurable, and achievable. Use action verbs: to investigate, to analyze, to develop, to evaluate, to compare, or to determine.]\n\n- To investigate the primary research question related to your field of study\n- To analyze existing approaches and methodologies for addressing the identified problem\n- To develop a novel framework or solution that addresses the research gap\n- To evaluate the proposed solution through rigorous experimentation and analysis\n- To compare the results with existing methods and demonstrate improvements"),
            ("1.4 Scope and Limitations", "[Define the boundaries and scope of your research. Specify what is included and what is excluded. Discuss limitations of methodology, data availability, time constraints, or any other factors that may affect generalizability.]"),
            ("1.5 Organization of Thesis", "[Provide a brief overview of how the thesis is organized. Describe the content of each chapter and explain the logical flow of the research narrative.]"),
        };

        private static readonly (string Title, string Body)[] Ch2Sections = {
            ("2.1 Overview", "[Provide an overview of the literature review chapter. Explain the strategy for searching and selecting relevant literature. Describe databases searched, keywords used, and inclusion/exclusion criteria.]"),
            ("2.2 Theoretical Framework", "[Present the theoretical foundations upon which your research is built. Discuss relevant theories, models, and conceptual frameworks. Explain how they relate to your research problem.]"),
            ("2.3 Related Work", "[Review and critically analyze existing research directly related to your study. Organize thematically, chronologically, or methodologically. Describe research objectives, methodology, findings, and limitations for each work.]"),
            ("2.4 Research Gap", "[Synthesize findings to identify specific gaps in existing research. Clearly articulate how your research fills these gaps. Explain why addressing these gaps is important.]"),
        };

        private static readonly (string Title, string Body)[] Ch3Sections = {
            ("3.1 Research Design", "[Describe the overall research design. Explain whether quantitative, qualitative, or mixed-method. Justify the chosen design and discuss the research paradigm.]"),
            ("3.2 Data Collection", "[Provide detailed information about data collection procedures. Describe population, sample, sampling technique, instruments, and procedures.]"),
            ("3.3 Analysis Methods", "[Describe analytical methods and techniques. Discuss statistical tests, significance levels, and software for quantitative studies. Describe coding and thematic analysis for qualitative studies.]"),
            ("3.4 Tools and Technologies", "[List software, tools, hardware, and technologies used. Provide version numbers and configurations. Explain why specific tools were chosen.]"),
        };

        private static readonly (string Title, string Body)[] Ch5Sections = {
            ("5.1 Interpretation of Results", "[Provide comprehensive interpretation of findings in context of theoretical framework and existing literature. Discuss implications for theory and practice.]"),
            ("5.2 Comparison with Prior Studies", "[Compare and contrast findings with reported literature. Discuss areas of agreement and disagreement. Explain possible reasons for discrepancies.]"),
            ("5.3 Implications", "[Discuss theoretical and practical implications. Explain how results advance understanding in the field. Identify potential real-world applications.]"),
        };

        // ─── STYLES ──────────────────────────────────────────

        private void AddStylesToDocument(MainDocumentPart mainPart, ThesisFormatSettings s)
        {
            if (mainPart.StyleDefinitionsPart == null)
                mainPart.AddNewPart<StyleDefinitionsPart>();

            var styles = new Styles();

            // Default paragraph style
            var defStyle = new Style { StyleId = "DefaultParagraphFont", Type = StyleValues.Paragraph, Default = true };
            var defRp = new StyleRunProperties();
            defRp.Append(new RunFonts { Ascii = s.BodyFontFamily, HighAnsi = s.BodyFontFamily, EastAsia = s.BodyFontFamily, ComplexScript = s.BodyFontFamily });
            defRp.Append(new FontSize { Val = PtToHalfPtStr(s.BodyFontSize) });
            defStyle.Append(defRp);
            styles.Append(defStyle);

            // Heading1
            styles.Append(MakeHeadingStyle("Heading1", "heading 1", s, s.ChapterTitleFontSize, s.ChapterTitleBold, s.ChapterTitleUppercase, false, s.HeadingSpacingBefore, s.HeadingSpacingAfter));
            // Heading2
            styles.Append(MakeHeadingStyle("Heading2", "heading 2", s, s.SectionHeadingFontSize, s.SectionHeadingBold, false, false, s.HeadingSpacingBefore * 0.8m, s.HeadingSpacingAfter));
            // Heading3
            styles.Append(MakeHeadingStyle("Heading3", "heading 3", s, s.SubsectionHeadingFontSize, s.SubsectionBold, false, s.SubsectionItalic, s.HeadingSpacingBefore * 0.6m, s.HeadingSpacingAfter * 0.5m));
            // Heading4
            styles.Append(MakeHeadingStyle("Heading4", "heading 4", s, s.SubSubsectionFontSize, s.SubSubsectionBold, false, true, s.HeadingSpacingBefore * 0.4m, s.HeadingSpacingAfter * 0.3m));

            // TOC Heading
            var tocH = new Style { StyleId = "TOCHeading", Type = StyleValues.Paragraph };
            tocH.Append(new StyleName { Val = "TOC Heading" });
            tocH.Append(new BasedOn { Val = "Heading1" });
            tocH.Append(MakePP(s, JustificationValues.Center, 0, 200));
            tocH.Append(MakeStyleRunProps(s.HeadingFontFamily, s.ChapterTitleFontSize, true, false, null));
            styles.Append(tocH);

            mainPart.StyleDefinitionsPart.Styles = styles;
        }

        private Style MakeHeadingStyle(string id, string name, ThesisFormatSettings s, decimal fontSize, bool bold, bool caps, bool italic, decimal spaceBefore, decimal spaceAfter)
        {
            var style = new Style { StyleId = id, Type = StyleValues.Paragraph };
            style.Append(new StyleName { Val = name });
            style.Append(new BasedOn { Val = "DefaultParagraphFont" });
            style.Append(new NextParagraphStyle { Val = "DefaultParagraphFont" });

            var pp = MakePP(s, JustificationValues.Left, spaceBefore, spaceAfter);
            pp.Append(new KeepNext());
            pp.Append(new KeepLines());
            style.Append(pp);

            var srp = MakeStyleRunProps(s.HeadingFontFamily, fontSize, bold, italic, caps ? new Caps() : null);
            style.Append(srp);
            return style;
        }

        // ─── PARAGRAPH BUILDERS ──────────────────────────────

        private ParagraphProperties MakePP(ThesisFormatSettings s, JustificationValues align, decimal spaceBefore, decimal spaceAfter)
        {
            var pp = new ParagraphProperties();
            pp.Append(new Justification { Val = align });
            pp.Append(MakeSpacing(spaceBefore, spaceAfter, s.BodyLineSpacing));
            return pp;
        }

        /// <summary>
        /// Creates a SpacingBetweenLines element with Before/After/Line values.
        /// Uses SpacingBetweenLines (not Spacing) — required by OpenXml SDK v3.1.0.
        /// Omitting LineRule — Word defaults to Auto.
        /// </summary>
        private SpacingBetweenLines MakeSpacing(decimal spaceBeforePt, decimal spaceAfterPt, decimal lineSpacing)
        {
            var spacing = new SpacingBetweenLines();
            spacing.Before = PtToTwips(spaceBeforePt).ToString();
            spacing.After = PtToTwips(spaceAfterPt).ToString();
            spacing.Line = LineSpacingVal(lineSpacing);
            return spacing;
        }

        /// <summary>
        /// Creates SpacingBetweenLines with raw twips values (for table cells etc.).
        /// </summary>
        private SpacingBetweenLines MakeSpacingRaw(string beforeTwips, string afterTwips, string lineTwips)
        {
            var spacing = new SpacingBetweenLines();
            if (!string.IsNullOrEmpty(beforeTwips)) spacing.Before = beforeTwips;
            if (!string.IsNullOrEmpty(afterTwips)) spacing.After = afterTwips;
            if (!string.IsNullOrEmpty(lineTwips)) spacing.Line = lineTwips;
            return spacing;
        }

        /// <summary>
        /// Creates StyleRunProperties for use inside Style elements.
        /// </summary>
        private StyleRunProperties MakeStyleRunProps(string font, decimal fontSizePt, bool bold, bool italic, Caps? caps)
        {
            var srp = new StyleRunProperties();
            srp.Append(new RunFonts { Ascii = font, HighAnsi = font, EastAsia = font, ComplexScript = font });
            srp.Append(new FontSize { Val = PtToHalfPtStr(fontSizePt) });
            if (bold) srp.Append(new Bold());
            if (italic) srp.Append(new Italic());
            if (caps != null) srp.Append(caps);
            return srp;
        }

        /// <summary>
        /// Creates RunProperties for use inside Run/Paragraph elements (NOT inside Style).
        /// </summary>
        private RunProperties MakeRunPropsSimple(string font, decimal fontSizePt, bool bold, bool italic, string? color)
        {
            var rp = new RunProperties();
            rp.Append(new RunFonts { Ascii = font, HighAnsi = font });
            rp.Append(new FontSize { Val = PtToHalfPtStr(fontSizePt) });
            if (bold) rp.Append(new Bold());
            if (italic) rp.Append(new Italic());
            if (!string.IsNullOrEmpty(color)) rp.Append(new Color { Val = color });
            return rp;
        }

        private void AddPara(Body body, string text, JustificationValues align, string font, decimal fontSizePt, bool bold, bool italic, int indent, decimal spaceBefore, decimal spaceAfter, ThesisFormatSettings s)
        {
            var p = new Paragraph();
            var pp = new ParagraphProperties();
            pp.Append(new Justification { Val = align });
            pp.Append(MakeSpacing(spaceBefore, spaceAfter, s.BodyLineSpacing));
            if (indent > 0) pp.Append(new Indentation { Left = indent.ToString() });
            p.Append(pp);

            var rp = MakeRunPropsSimple(font, fontSizePt, bold, italic, null);
            var run = new Run(rp, new Text(text) { Space = SpaceProcessingModeValues.Preserve });
            p.Append(run);
            body.Append(p);
        }

        private void AddCentered(Body body, string text, string font, decimal fontSizePt, bool bold, int spacingBefore, ThesisFormatSettings s)
        {
            AddPara(body, text, JustificationValues.Center, font, fontSizePt, bold, false, 0, spacingBefore, 100, s);
        }

        private void AddRightAlign(Body body, string text, string font, decimal fontSizePt, bool bold, ThesisFormatSettings s)
        {
            AddPara(body, text, JustificationValues.Right, font, fontSizePt, bold, false, 0, 0, 60, s);
        }

        private void AddJustified(Body body, string text, ThesisFormatSettings s, decimal fontSizePt)
        {
            var p = new Paragraph();
            var pp = new ParagraphProperties();
            pp.Append(new Justification { Val = JustificationValues.Both });
            pp.Append(MakeSpacing(0, s.ParagraphSpacingAfter, s.BodyLineSpacing));
            pp.Append(new Indentation { FirstLine = InchesToTwips(s.FirstLineIndent).ToString() });
            p.Append(pp);

            var rp = MakeRunPropsSimple(s.BodyFontFamily, fontSizePt, false, false, null);
            p.Append(new Run(rp, new Text(text) { Space = SpaceProcessingModeValues.Preserve }));
            body.Append(p);
        }

        private void AddEmpty(Body body, int spacingBefore)
        {
            var p = new Paragraph();
            var pp = new ParagraphProperties();
            var spacing = new SpacingBetweenLines();
            spacing.Before = spacingBefore.ToString();
            pp.Append(spacing);
            p.Append(pp);
            p.Append(new Run());
            body.Append(p);
        }

        private void AddPageBreak(Body body)
        {
            body.Append(new Paragraph(new Run(new Break { Type = BreakValues.Page })));
        }

        private void AddHeading(Body body, string text, string styleId, ThesisFormatSettings s)
        {
            var p = new Paragraph();
            var pp = new ParagraphProperties();
            pp.Append(new ParagraphStyleId { Val = styleId });
            p.Append(pp);
            p.Append(new Run(new Text(text) { Space = SpaceProcessingModeValues.Preserve }));
            body.Append(p);
        }

        private void AddChapterHeading(Body body, string chapterNum, string title, ThesisFormatSettings s)
        {
            if (!string.IsNullOrEmpty(chapterNum))
                AddCentered(body, chapterNum, s.HeadingFontFamily, s.ChapterTitleFontSize, true, 0, s);
            AddHeading(body, title, "Heading1", s);
            AddEmpty(body, 200);
        }

        private void AddChapter(Body body, string chapterNum, string title, ThesisFormatSettings s, (string Title, string Body)[] sections)
        {
            AddChapterHeading(body, chapterNum, title, s);
            foreach (var sec in sections)
            {
                AddHeading(body, sec.Title, "Heading2", s);
                AddEmpty(body, 100);
                // Handle multi-line body text
                var lines = sec.Body.Split('\n');
                foreach (var line in lines)
                {
                    if (line.TrimStart().StartsWith("- "))
                        AddBullet(body, line.TrimStart().Substring(2), s);
                    else if (!string.IsNullOrWhiteSpace(line))
                        AddJustified(body, line, s, s.BodyFontSize);
                }
                AddEmpty(body, 100);
            }
        }

        private void AddBullet(Body body, string text, ThesisFormatSettings s)
        {
            var p = new Paragraph();
            var pp = new ParagraphProperties();
            pp.Append(new Indentation { Left = InchesToTwips(0.5m).ToString() });
            var spacing = new SpacingBetweenLines();
            spacing.After = PtToTwips(s.ParagraphSpacingAfter).ToString();
            pp.Append(spacing);
            p.Append(pp);
            var rp = MakeRunPropsSimple(s.BodyFontFamily, s.BodyFontSize, false, false, null);
            p.Append(new Run(rp, new Text("\u2022  " + text) { Space = SpaceProcessingModeValues.Preserve }));
            body.Append(p);
        }

        // ─── TITLE PAGE ──────────────────────────────────────

        private void AddTitlePage(Body body, ThesisFormatSettings s)
        {
            AddCentered(body, s.UniversityName, s.HeadingFontFamily, 18, true, 2400, s);
            AddCentered(body, s.FacultyName ?? s.DepartmentName, s.HeadingFontFamily, 14, false, 200, s);
            AddEmpty(body, 600);
            AddCentered(body, "A THESIS SUBMITTED IN PARTIAL FULFILLMENT OF THE REQUIREMENTS FOR THE DEGREE OF", s.BodyFontFamily, 12, false, 200, s);
            AddCentered(body, s.DegreeName ?? "Doctor of Philosophy", s.HeadingFontFamily, 16, true, 100, s);
            AddCentered(body, "IN", s.BodyFontFamily, 12, false, 100, s);
            AddCentered(body, s.DepartmentName, s.HeadingFontFamily, 14, true, 100, s);
            AddEmpty(body, 400);
            AddCentered(body, s.ThesisTitle, s.HeadingFontFamily, 18, true, 0, s);
            AddEmpty(body, 400);
            AddCentered(body, "BY", s.BodyFontFamily, 12, false, 0, s);
            AddCentered(body, s.AuthorName, s.HeadingFontFamily, 14, true, 100, s);
            if (!string.IsNullOrWhiteSpace(s.EnrollmentNo))
                AddCentered(body, "Enrollment No: " + s.EnrollmentNo, s.BodyFontFamily, 11, false, 50, s);
            AddEmpty(body, 300);
            AddCentered(body, "UNDER THE GUIDANCE OF", s.BodyFontFamily, 12, false, 0, s);
            AddCentered(body, s.SupervisorName, s.HeadingFontFamily, 13, true, 100, s);
            if (!string.IsNullOrWhiteSpace(s.CoSupervisorName))
            {
                AddCentered(body, "CO-SUPERVISOR", s.BodyFontFamily, 11, false, 100, s);
                AddCentered(body, s.CoSupervisorName, s.HeadingFontFamily, 13, true, 50, s);
            }
            AddEmpty(body, 600);
            AddCentered(body, s.DepartmentName, s.BodyFontFamily, 12, false, 0, s);
            AddCentered(body, s.UniversityName, s.BodyFontFamily, 12, false, 50, s);
            AddCentered(body, s.SubmissionMonth + " " + s.SubmissionYear, s.HeadingFontFamily, 14, true, 200, s);
            AddPageBreak(body);
        }

        // ─── PRELIMINARY SECTIONS ────────────────────────────

        private void AddCertificate(Body body, ThesisFormatSettings s)
        {
            AddHeading(body, "CERTIFICATE", "Heading1", s); AddEmpty(body, 200);
            AddJustified(body, "This is to certify that the thesis entitled \"" + s.ThesisTitle + "\" submitted by " + s.AuthorName + " to the " + s.UniversityName + ", in partial fulfillment of the requirements for the award of the degree of " + s.DegreeName + " in " + s.DepartmentName + ", is a bona fide record of the work carried out by " + s.AuthorName + " under my supervision and guidance.", s, s.BodyFontSize);
            AddEmpty(body, 400);
            AddRightAlign(body, "Date: ____________________", s.BodyFontFamily, 12, false, s);
            AddEmpty(body, 200);
            AddRightAlign(body, "Supervisor", s.BodyFontFamily, 12, true, s);
            AddRightAlign(body, s.SupervisorName, s.BodyFontFamily, 12, false, s);
            AddRightAlign(body, s.DepartmentName + ", " + s.UniversityName, s.BodyFontFamily, 11, false, s);
        }

        private void AddDeclaration(Body body, ThesisFormatSettings s)
        {
            AddHeading(body, "DECLARATION", "Heading1", s); AddEmpty(body, 200);
            AddJustified(body, "I, " + s.AuthorName + ", hereby declare that the thesis entitled \"" + s.ThesisTitle + "\" submitted to the " + s.UniversityName + " in partial fulfillment of the requirements for the award of the degree of " + s.DegreeName + " in " + s.DepartmentName + " is a record of original work done by me under the supervision of " + s.SupervisorName + ".", s, s.BodyFontSize);
            AddEmpty(body, 100);
            AddJustified(body, s.DeclarationText ?? "I further declare that this thesis has not been submitted to any other university or institution for the award of any degree, diploma, or fellowship. The work presented in this thesis has not been published elsewhere, in part or in full, except where explicit reference is made to the published work of others.", s, s.BodyFontSize);
            AddEmpty(body, 400);
            var loc = s.UniversityName?.Split(',').FirstOrDefault()?.Trim() ?? "Place";
            AddRightAlign(body, "Place: " + loc, s.BodyFontFamily, 12, false, s);
            AddRightAlign(body, "Date: " + s.SubmissionMonth + " " + s.SubmissionYear, s.BodyFontFamily, 12, false, s);
            AddEmpty(body, 200);
            AddRightAlign(body, s.AuthorName, s.BodyFontFamily, 12, true, s);
        }

        private void AddAcknowledgement(Body body, ThesisFormatSettings s)
        {
            AddHeading(body, "ACKNOWLEDGEMENT", "Heading1", s); AddEmpty(body, 200);
            AddJustified(body, s.AcknowledgementText ?? "I would like to express my sincere gratitude to my supervisor, " + s.SupervisorName + ", for their invaluable guidance, constant encouragement, and supervision throughout the course of this research. Their expertise and insights have been instrumental in shaping this thesis.", s, s.BodyFontSize);
            AddEmpty(body, 100);
            AddJustified(body, "I am also deeply grateful to the faculty members and staff of the " + s.DepartmentName + " at " + s.UniversityName + " for providing an excellent academic environment and necessary resources for conducting this research.", s, s.BodyFontSize);
            AddEmpty(body, 100);
            AddJustified(body, "I extend my heartfelt thanks to my family for their unwavering support, patience, and encouragement throughout my academic journey. Their belief in me has been a constant source of motivation.", s, s.BodyFontSize);
            AddEmpty(body, 100);
            AddJustified(body, "Finally, I acknowledge the financial and infrastructural support provided by the " + s.UniversityName + " and any other funding agencies that contributed to this research work.", s, s.BodyFontSize);
        }

        private void AddAbstract(Body body, ThesisFormatSettings s)
        {
            AddHeading(body, "ABSTRACT", "Heading1", s); AddEmpty(body, 200);
            AddJustified(body, "Keywords: [Enter keywords here - typically 5-8 keywords separated by commas]", s, s.BodyFontSize);
            AddEmpty(body, 200);
            AddJustified(body, s.AbstractText ?? "[Write your abstract here. An abstract is a concise summary of the entire thesis, typically 250-500 words. It should cover: (1) the research problem and significance, (2) objectives, (3) methodology, (4) main findings, and (5) conclusions. The abstract should be self-contained and understandable without reading the full thesis.]", s, s.BodyFontSize);
        }

        // ─── TABLE OF CONTENTS ───────────────────────────────

        private void AddTableOfContents(Body body, ThesisFormatSettings s)
        {
            AddHeading(body, "TABLE OF CONTENTS", "TOCHeading", s); AddEmpty(body, 100);
            AddPara(body, "[Update this Table of Contents after completing all chapters. In Microsoft Word: References > Table of Contents > Update Table.]", JustificationValues.Left, s.BodyFontFamily, 10, false, true, 0, 0, 100, s);

            var tocEntries = new (string Text, int Level, string Page)[] {
                ("Certificate", 1, "i"), ("Declaration", 1, "ii"), ("Acknowledgement", 1, "iii"),
                ("Abstract", 1, "iv"), ("List of Figures", 1, "v"), ("List of Tables", 1, "vi"),
                ("1. Introduction", 1, "1"), ("1.1 Background", 2, "2"), ("1.2 Problem Statement", 2, "3"),
                ("1.3 Objectives", 2, "4"), ("1.4 Scope and Limitations", 2, "5"), ("1.5 Organization of Thesis", 2, "5"),
                ("2. Literature Review", 1, "7"), ("2.1 Overview", 2, "7"), ("2.2 Theoretical Framework", 2, "8"),
                ("2.3 Related Work", 2, "10"), ("2.4 Research Gap", 2, "13"),
                ("3. Methodology", 1, "15"), ("3.1 Research Design", 2, "15"),
                ("3.2 Data Collection", 2, "16"), ("3.3 Analysis Methods", 2, "17"), ("3.4 Tools and Technologies", 2, "18"),
                ("4. Results and Analysis", 1, "20"), ("4.1 Results Overview", 2, "20"),
                ("4.2 Detailed Analysis", 2, "22"), ("4.3 Discussion of Results", 2, "25"),
                ("5. Discussion", 1, "28"), ("5.1 Interpretation of Results", 2, "28"),
                ("5.2 Comparison with Prior Studies", 2, "30"), ("5.3 Implications", 2, "31"),
                ("6. Conclusion and Future Work", 1, "33"), ("6.1 Summary of Contributions", 2, "33"),
                ("6.2 Future Directions", 2, "34"),
                ("References", 1, "36"), ("Appendices", 1, "42"), ("Appendix A", 2, "42"), ("Appendix B", 2, "45"),
            };

            foreach (var e in tocEntries)
            {
                var indent = e.Level == 1 ? 0 : 360;
                var fs = e.Level == 1 ? 11 : 10;
                var displayText = s.TocIncludePageNumbers ? e.Text + "\t\t" + e.Page : e.Text;
                AddPara(body, displayText, JustificationValues.Left, s.BodyFontFamily, fs, e.Level == 1, false, indent, 0, 40, s);
            }
        }

        private void AddListOfFigures(Body body, ThesisFormatSettings s)
        {
            AddHeading(body, "LIST OF FIGURES", "TOCHeading", s); AddEmpty(body, 100);
            AddPara(body, "[Auto-generate: References > Insert Table of Figures. Caption label: " + s.FigureCaptionPrefix + "]", JustificationValues.Left, s.BodyFontFamily, 10, false, true, 0, 0, 100, s);
            var figs = new[] { "Figure 1.1\t\tResearch Framework\t\t10", "Figure 2.1\t\tConceptual Model\t\t14", "Figure 3.1\t\tSystem Architecture\t\t18", "Figure 4.1\t\tResults Graph\t\t22" };
            foreach (var f in figs) AddPara(body, f, JustificationValues.Left, s.BodyFontFamily, 11, false, false, 0, 0, 40, s);
        }

        private void AddListOfTables(Body body, ThesisFormatSettings s)
        {
            AddHeading(body, "LIST OF TABLES", "TOCHeading", s); AddEmpty(body, 100);
            AddPara(body, "[Auto-generate: References > Insert Table of Figures. Caption label: " + s.TableCaptionPrefix + "]", JustificationValues.Left, s.BodyFontFamily, 10, false, true, 0, 0, 100, s);
            var tbls = new[] { "Table 1.1\t\tVariable Definitions\t\t6", "Table 2.1\t\tLiterature Summary\t\t12", "Table 3.1\t\tData Collection Summary\t\t17", "Table 4.1\t\tResults Summary\t\t21" };
            foreach (var t in tbls) AddPara(body, t, JustificationValues.Left, s.BodyFontFamily, 11, false, false, 0, 0, 40, s);
        }

        private void AddListOfAbbreviations(Body body, ThesisFormatSettings s)
        {
            AddHeading(body, "LIST OF ABBREVIATIONS", "TOCHeading", s); AddEmpty(body, 100);
            var abbrevs = new[] { "ANOVA\t\tAnalysis of Variance", "API\t\tApplication Programming Interface", "CNN\t\tConvolutional Neural Network", "DNN\t\tDeep Neural Network", "IoT\t\tInternet of Things", "ML\t\tMachine Learning", "NLP\t\tNatural Language Processing", "PCA\t\tPrincipal Component Analysis", "RNN\t\tRecurrent Neural Network", "SQL\t\tStructured Query Language" };
            foreach (var a in abbrevs) AddPara(body, a, JustificationValues.Left, s.BodyFontFamily, 11, false, false, 0, 0, 40, s);
            AddEmpty(body, 200);
            AddPara(body, "[Add your specific abbreviations relevant to your research domain]", JustificationValues.Left, s.BodyFontFamily, 10, false, true, 0, 0, 40, s);
        }

        // ─── CHAPTER 4: RESULTS (with table) ────────────────

        private void AddChapter4Results(Body body, ThesisFormatSettings s)
        {
            AddChapterHeading(body, "CHAPTER 4", "RESULTS AND ANALYSIS", s);

            AddHeading(body, "4.1 Results Overview", "Heading2", s);
            AddJustified(body, "[Present the main findings from your research in a logical order aligned with your research objectives. Use tables, figures, and charts. Each figure and table should be referenced in text with a descriptive caption. Present data objectively without interpretation.]", s, s.BodyFontSize);

            AddHeading(body, "4.1.1 Summary Statistics", "Heading3", s);
            AddPara(body, "Table 4.1: Summary of Key Results", JustificationValues.Center, s.BodyFontFamily, 10, true, true, 0, 200, 100, s);

            // Create table
            var table = new Table();
            var tp = new TableProperties();
            tp.Append(new TableWidth { Width = "5000", Type = TableWidthUnitValues.Pct });
            tp.Append(new TableBorders(
                new TopBorder { Val = BorderValues.Single, Size = (uint)4 },
                new BottomBorder { Val = BorderValues.Single, Size = (uint)4 },
                new LeftBorder { Val = BorderValues.Single, Size = (uint)4 },
                new RightBorder { Val = BorderValues.Single, Size = (uint)4 },
                new InsideHorizontalBorder { Val = BorderValues.Single, Size = (uint)4 },
                new InsideVerticalBorder { Val = BorderValues.Single, Size = (uint)4 }
            ));
            table.Append(tp);

            // Header
            table.Append(MakeTableRow("Parameter", "Value", "Std Deviation", "p-value", true, s));
            // Data
            var rows = new[] { ("Sample Size", "150", "N/A", "N/A"), ("Mean", "3.45", "0.72", "< 0.001"), ("Median", "3.50", "0.68", "< 0.001"), ("Effect Size", "0.85", "0.12", "< 0.001"), ("Accuracy", "94.2%", "2.1%", "< 0.001") };
            foreach (var r in rows) table.Append(MakeTableRow(r.Item1, r.Item2, r.Item3, r.Item4, false, s));

            body.Append(table);
            AddEmpty(body, 200);

            AddHeading(body, "4.2 Detailed Analysis", "Heading2", s);
            AddJustified(body, "[Present detailed analysis of findings. Discuss each result in context of objectives. Use appropriate statistical tests. Address unexpected results and explore explanations.]", s, s.BodyFontSize);

            AddHeading(body, "4.3 Discussion of Results", "Heading2", s);
            AddJustified(body, "[Provide preliminary interpretation of results. Discuss whether findings support hypotheses. Identify patterns and relationships. Compare with literature.]", s, s.BodyFontSize);
        }

        private TableRow MakeTableRow(string c1, string c2, string c3, string c4, bool isHeader, ThesisFormatSettings s)
        {
            var row = new TableRow();
            row.Append(MakeTableCell(c1, isHeader, s));
            row.Append(MakeTableCell(c2, isHeader, s));
            row.Append(MakeTableCell(c3, isHeader, s));
            row.Append(MakeTableCell(c4, isHeader, s));
            return row;
        }

        private TableCell MakeTableCell(string text, bool isHeader, ThesisFormatSettings s)
        {
            var cell = new TableCell();
            var pp = new ParagraphProperties();
            pp.Append(new Justification { Val = isHeader ? JustificationValues.Center : JustificationValues.Left });
            pp.Append(MakeSpacingRaw("40", "40", "240"));
            cell.Append(new Paragraph(pp, new Run(MakeRunPropsSimple("Times New Roman", 10, isHeader, false, null), new Text(text) { Space = SpaceProcessingModeValues.Preserve })));
            return cell;
        }

        // ─── CHAPTER 6: CONCLUSION ───────────────────────────

        private void AddChapter6Conclusion(Body body, ThesisFormatSettings s)
        {
            AddChapterHeading(body, "CHAPTER 6", "CONCLUSION AND FUTURE WORK", s);
            AddHeading(body, "6.1 Summary of Contributions", "Heading2", s);
            AddJustified(body, "[Summarize key contributions. Recapitulate the research problem, objectives, methodology, and main findings. Highlight the most significant outcomes and their implications.]", s, s.BodyFontSize);

            var contributions = new[] {
                "Developed a novel approach for addressing the identified research gap",
                "Demonstrated significant improvements over existing methods through rigorous evaluation",
                "Provided new insights into the theoretical understanding of the research domain",
                "Created practical tools and frameworks applicable to real-world scenarios",
                "Established a foundation for future research in this area"
            };
            foreach (var c in contributions) AddBullet(body, c, s);

            AddHeading(body, "6.2 Future Directions", "Heading2", s);
            AddJustified(body, "[Identify areas for future research. Suggest extensions, modifications, or new directions. Discuss limitations and how future research could address them.]", s, s.BodyFontSize);

            var future = new[] {
                "Extend the research to larger and more diverse datasets to improve generalizability",
                "Incorporate advanced techniques such as deep learning or ensemble methods",
                "Conduct longitudinal studies to assess the sustainability of observed effects",
                "Develop user-friendly tools and interfaces for practical deployment",
                "Collaborate with industry partners for real-world validation and implementation"
            };
            foreach (var f in future) AddBullet(body, f, s);
        }

        // ─── REFERENCES ─────────────────────────────────────

        private void AddReferences(Body body, ThesisFormatSettings s)
        {
            AddChapterHeading(body, "", "REFERENCES", s);
            AddPara(body, "[Add your references below using " + s.CitationStyle + " citation style. Ensure all in-text citations have corresponding entries.]", JustificationValues.Left, s.BodyFontFamily, 10, false, true, 0, 0, 100, s);
            AddEmpty(body, 100);

            var refs = new[] {
                "[1] Author, A. B., & Author, C. D. (2024). Title of the paper. Journal Name, Volume(Issue), Pages.",
                "[2] Author, E. F. (2023). Title of the book. Publisher Name.",
                "[3] Author, G. H., Author, I. J., & Author, K. L. (2023). Title of the conference paper. In Proceedings of Conference Name (pp. XX-YY). IEEE.",
                "[4] Author, M. N. (2022). Title of the thesis. University Name.",
                "[5] Author, O. P., & Author, Q. R. (2024). Title of the article. Magazine Name, Issue, Pages.",
            };
            foreach (var r in refs)
            {
                var p = new Paragraph();
                var pp = new ParagraphProperties();
                pp.Append(new Indentation { Left = "480", Hanging = "480" });
                var spacing = new SpacingBetweenLines();
                spacing.After = "80";
                pp.Append(spacing);
                p.Append(pp);
                p.Append(new Run(MakeRunPropsSimple(s.BodyFontFamily, 11, false, false, null), new Text(r) { Space = SpaceProcessingModeValues.Preserve }));
                body.Append(p);
            }
        }

        // ─── APPENDICES ─────────────────────────────────────

        private void AddAppendices(Body body, ThesisFormatSettings s)
        {
            AddChapterHeading(body, "", "APPENDICES", s);
            AddHeading(body, "Appendix A: Questionnaire / Survey", "Heading2", s);
            AddJustified(body, "[Include supplementary materials: questionnaires, survey instruments, interview guides, raw data tables, code listings, mathematical derivations, or additional figures. Each appendix should be labeled sequentially and referenced in the main text.]", s, s.BodyFontSize);

            AddHeading(body, "Appendix B: Code Listings", "Heading2", s);
            AddJustified(body, "[Include relevant source code, algorithms, or computational procedures. Use monospaced fonts for code. Include comments explaining key parts.]", s, s.BodyFontSize);

            AddHeading(body, "Appendix C: Additional Data", "Heading2", s);
            AddJustified(body, "[Include supplementary data tables, statistical output, or other quantitative information that supports findings but is too extensive for the main text.]", s, s.BodyFontSize);
        }

        // ─── SECTION PROPERTIES (Page Setup) ────────────────

        private void AddSectionProps(Body body, ThesisFormatSettings s)
        {
            var sp = new SectionProperties();

            var pageSize = new PageSize();
            pageSize.Width = s.PaperSize.Equals("Letter", StringComparison.OrdinalIgnoreCase) ? 12240u : 11906u;
            pageSize.Height = s.PaperSize.Equals("Letter", StringComparison.OrdinalIgnoreCase) ? 15840u : 16838u;
            pageSize.Orient = s.Orientation == "Landscape" ? PageOrientationValues.Landscape : PageOrientationValues.Portrait;
            sp.PrependChild(pageSize);

            var pageMargin = new PageMargin();
            pageMargin.Top = new Int32Value(InchesToTwips(s.MarginTop));
            pageMargin.Bottom = new Int32Value(InchesToTwips(s.MarginBottom));
            pageMargin.Left = new UInt32Value((uint)InchesToTwips(s.MarginLeft));
            pageMargin.Right = new UInt32Value((uint)InchesToTwips(s.MarginRight));
            pageMargin.Header = new UInt32Value(720u);
            pageMargin.Footer = new UInt32Value(720u);
            sp.PrependChild(pageMargin);

            // Page numbers in footer
            var footerRef = new FooterReference { Type = HeaderFooterValues.Default };
            var footerPara = new Paragraph();
            var fpp = new ParagraphProperties();
            var justify = s.PageNumberPosition switch
            {
                "TopRight" or "BottomRight" => JustificationValues.Right,
                "TopLeft" or "BottomLeft" => JustificationValues.Left,
                _ => JustificationValues.Center
            };
            fpp.Append(new Justification { Val = justify });
            footerPara.Append(fpp);
            var fRun = new Run(new Text(" "));
            fRun.Append(new RunProperties());
            fRun.RunProperties!.Append(new FontSize { Val = PtToHalfPtStr(10) });
            fRun.RunProperties!.Append(new RunFonts { Ascii = s.BodyFontFamily, HighAnsi = s.BodyFontFamily });
            footerPara.Append(fRun);
            footerRef.Append(footerPara);
            sp.Append(footerRef);

            body.Append(sp);
        }

        // ─── UPLOAD & FORMAT EXISTING DOCUMENT ─────────────

        /// <summary>
        /// Opens an uploaded .docx file and applies comprehensive university-standard thesis formatting.
        /// </summary>
        public (byte[] FileBytes, string FileName, string ErrorMessage) FormatExistingDocument(byte[] fileBytes, string originalFileName, ThesisFormatSettings s)
        {
            try
            {
                using var ms = new MemoryStream();
                ms.Write(fileBytes, 0, fileBytes.Length);
                ms.Position = 0;

                using var doc = WordprocessingDocument.Open(ms, true);
                var mainPart = doc.MainDocumentPart;
                if (mainPart == null)
                    return (Array.Empty<byte>(), "", "Error: Invalid Word document — no main document part found.");

                // 1. Apply/update styles
                AddStylesToDocument(mainPart, s);

                var body = mainPart.Document.Body;
                if (body == null)
                    return (Array.Empty<byte>(), "", "Error: Document has no body content.");

                // 2. Smart heading detection — identify and tag headings
                DetectAndApplyHeadings(body, s);

                // 3. Find where main content starts (after prelim pages like abstract, acknowledgement, TOC)
                int mainContentStartIndex = FindMainContentStartIndex(body);

                // 4. Format all body paragraphs (spacing, font, indent, justification)
                ApplyBodyFormatting(body, s);

                // 5. Format tables (borders, fonts, caption row)
                FormatAllTables(body, s);

                // 6. Detect and format figure/table captions
                FormatCaptions(body, s);

                // 7. Format block quotes (indented paragraphs)
                FormatBlockQuotes(body, s);

                // 8. Format references section (hanging indent)
                FormatReferencesSection(body, s);

                // 9. Apply page setup + page numbering + headers/footers with section breaks
                ApplyPageSetupWithSections(body, mainPart, s, mainContentStartIndex);

                // 10. Insert or update Table of Contents if requested
                if (s.IncludeTableOfContents)
                    InsertOrUpdateToc(body, s);

                doc.Dispose();
                var outName = System.IO.Path.GetFileNameWithoutExtension(originalFileName) + "_Formatted.docx";
                return (ms.ToArray(), SanitizeFileName(outName), "");
            }
            catch (Exception ex)
            {
                return (Array.Empty<byte>(), "", "Error: " + ex.Message);
            }
        }

        // ─── SMART HEADING DETECTION ────────────────────────

        /// <summary>
        /// Detects headings in the document by analyzing paragraph formatting.
        /// Patterns: ALL-CAPS bold, numbered patterns (1., 1.1, Chapter X), short bold lines, etc.
        /// </summary>
        private void DetectAndApplyHeadings(Body body, ThesisFormatSettings s)
        {
            var headingStyleIds = new HashSet<string> { "Heading1", "Heading2", "Heading3", "Heading4", "Heading5", "Heading6",
                "TOCHeading", "TOC1", "TOC2", "TOC3", "TOC4", "Title", "Subtitle", "ListParagraph" };

            var paragraphs = body.Elements<Paragraph>().ToList();
            foreach (var para in paragraphs)
            {
                var pp = para.ParagraphProperties;
                var styleId = pp?.ParagraphStyleId?.Val?.Value;
                if (!string.IsNullOrEmpty(styleId) && headingStyleIds.Contains(styleId))
                    continue; // Already a heading style

                var text = GetParagraphText(para).Trim();
                if (string.IsNullOrEmpty(text))
                    continue;

                // Check if first run is bold and larger font
                var firstRun = para.Elements<Run>().FirstOrDefault();
                var isBold = firstRun?.RunProperties?.Bold != null || firstRun?.RunProperties?.BoldComplexScript != null;
                var runFontSize = firstRun?.RunProperties?.FontSize?.Val?.Value;
                bool isAllCaps = text.Equals(text.ToUpperInvariant()) && text.Length > 2 && text.Any(char.IsLetter);
                bool hasNumberPrefix = System.Text.RegularExpressions.Regex.IsMatch(text, @"^(Chapter\s+\d|CHAPTER\s+\d|\d+(\.\d+)*\s)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                bool isShortLine = text.Length < 80;

                string detectedStyle = null;

                // Pattern: "CHAPTER X" or "Chapter X" — Heading1
                if (System.Text.RegularExpressions.Regex.IsMatch(text, @"^Chapter\s+\d", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                {
                    detectedStyle = "Heading1";
                }
                // Pattern: numbered section like "1.1 Background" — Heading2
                else if (System.Text.RegularExpressions.Regex.IsMatch(text, @"^\d+\.\d+\s", System.Text.RegularExpressions.RegexOptions.IgnoreCase) && (isBold || isAllCaps || isShortLine))
                {
                    detectedStyle = "Heading2";
                }
                // Pattern: "1." at start (chapter-level numbered heading) — Heading1
                else if (System.Text.RegularExpressions.Regex.IsMatch(text, @"^\d+\.\s") && isShortLine && (isBold || isAllCaps))
                {
                    detectedStyle = "Heading1";
                }
                // Pattern: sub-subsection "1.1.1 xxx" — Heading3
                else if (System.Text.RegularExpressions.Regex.IsMatch(text, @"^\d+\.\d+\.\d+\s", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                {
                    detectedStyle = "Heading3";
                }
                // Pattern: ALL CAPS bold short line — likely a major heading
                else if (isAllCaps && isBold && isShortLine)
                {
                    detectedStyle = "Heading1";
                }
                // Pattern: Bold short line (potential section heading)
                else if (isBold && isShortLine && !text.StartsWith("[") && !text.StartsWith("-") && !text.StartsWith("\u2022"))
                {
                    // Check font size to determine level
                    int runFontHalfPt = 0;
                    if (!string.IsNullOrEmpty(runFontSize) && int.TryParse(runFontSize, out runFontHalfPt))
                    {
                        decimal runFontPt = runFontHalfPt / 2m;
                        if (runFontPt >= s.ChapterTitleFontSize) detectedStyle = "Heading1";
                        else if (runFontPt >= s.SectionHeadingFontSize) detectedStyle = "Heading2";
                        else if (runFontPt >= s.SubsectionHeadingFontSize) detectedStyle = "Heading3";
                        else detectedStyle = "Heading4";
                    }
                    else
                    {
                        detectedStyle = "Heading2";
                    }
                }
                // Pattern: ALL CAPS short line (not bold but all caps) — heading
                else if (isAllCaps && isShortLine && !text.StartsWith("["))
                {
                    detectedStyle = "Heading2";
                }

                // Apply detected heading style
                if (detectedStyle != null)
                {
                    if (pp == null)
                    {
                        pp = new ParagraphProperties();
                        para.InsertAt(pp, 0);
                    }
                    // Remove existing style id
                    var existingStyleId = pp.ParagraphStyleId;
                    if (existingStyleId != null) existingStyleId.Remove();
                    pp.PrependChild(new ParagraphStyleId { Val = detectedStyle });
                }
            }
        }

        private string GetParagraphText(Paragraph para)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var run in para.Elements<Run>())
            {
                foreach (var t in run.Elements<Text>())
                    sb.Append(t.Text);
            }
            return sb.ToString();
        }

        // ─── FIND MAIN CONTENT START ─────────────────────────

        /// <summary>
        /// Finds the index where main content chapters begin (after prelim pages).
        /// Looks for patterns like "CHAPTER 1", "1. Introduction", "Chapter 1".
        /// </summary>
        private int FindMainContentStartIndex(Body body)
        {
            var paragraphs = body.Elements<Paragraph>().ToList();
            var prelimKeywords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "ACKNOWLEDGEMENT", "ACKNOWLEDGMENT", "ABSTRACT", "DECLARATION", "CERTIFICATE",
                "TABLE OF CONTENTS", "LIST OF FIGURES", "LIST OF TABLES", "LIST OF ABBREVIATIONS",
                "LIST OF SYMBOLS", "TABLE OF CONTENT"
            };

            int prelimEndIndex = 0;
            for (int i = 0; i < paragraphs.Count; i++)
            {
                var text = GetParagraphText(paragraphs[i]).Trim().ToUpperInvariant();
                // Check if this is a main chapter start
                if (System.Text.RegularExpressions.Regex.IsMatch(text, @"^(CHAPTER\s+\d|\d+\.\s+INTRODUCTION|INTRODUCTION)$"))
                {
                    prelimEndIndex = i;
                    break;
                }
            }

            // If no chapter found, try to find the last prelim heading
            if (prelimEndIndex == 0)
            {
                for (int i = 0; i < paragraphs.Count; i++)
                {
                    var text = GetParagraphText(paragraphs[i]).Trim().ToUpperInvariant();
                    if (prelimKeywords.Contains(text))
                        prelimEndIndex = i;
                }
            }

            return prelimEndIndex;
        }

        // ─── APPLY BODY FORMATTING ───────────────────────────

        /// <summary>
        /// Applies body text formatting: line spacing, paragraph spacing, first-line indent,
        /// text alignment, font family and size to all non-heading paragraphs.
        /// </summary>
        private void ApplyBodyFormatting(Body body, ThesisFormatSettings s)
        {
            var headingStyles = new HashSet<string> { "Heading1", "Heading2", "Heading3", "Heading4", "Heading5", "Heading6",
                "TOCHeading", "TOC1", "TOC2", "TOC3", "TOC4", "Title", "Subtitle" };

            foreach (var para in body.Elements<Paragraph>())
            {
                var pp = para.ParagraphProperties;

                // Get current style
                var styleId = pp?.ParagraphStyleId?.Val?.Value;
                bool isHeading = !string.IsNullOrEmpty(styleId) && headingStyles.Contains(styleId);

                // Skip TOC field paragraphs
                bool hasFieldChar = para.Descendants<FieldChar>().Any();
                if (hasFieldChar && styleId != null && (styleId.StartsWith("TOC") || styleId.StartsWith("toc")))
                    continue;

                if (isHeading) continue;

                // Ensure ParagraphProperties exists
                if (pp == null)
                {
                    pp = new ParagraphProperties();
                    para.InsertAt(pp, 0);
                }

                // Skip list paragraphs and captions
                bool isListPara = para.Elements<NumberingProperties>().Any();
                bool isCaption = IsCaptionParagraph(para, s);

                // Update spacing (Before, After, Line)
                var existingSpacing = pp.Elements<SpacingBetweenLines>().FirstOrDefault();
                if (existingSpacing != null)
                {
                    existingSpacing.Line = LineSpacingVal(s.BodyLineSpacing);
                    // Set after spacing for body paragraphs
                    if (!isListPara && !isCaption && string.IsNullOrEmpty(existingSpacing.After))
                        existingSpacing.After = PtToTwips(s.ParagraphSpacingAfter).ToString();
                }
                else
                {
                    var spacing = new SpacingBetweenLines();
                    spacing.Line = LineSpacingVal(s.BodyLineSpacing);
                    if (!isListPara && !isCaption)
                        spacing.After = PtToTwips(s.ParagraphSpacingAfter).ToString();
                    pp.AppendChild(spacing);
                }

                // Apply text alignment
                if (!isListPara && !isCaption)
                {
                    var existingJustify = pp.Justification;
                    if (existingJustify == null)
                    {
                        pp.AppendChild(new Justification { Val = JustificationValues.Both });
                    }
                }

                // Apply first-line indent (not for list items, captions, or after headings)
                if (!isListPara && !isCaption && s.FirstLineIndent > 0)
                {
                    var existingIndent = pp.Indentation;
                    if (existingIndent == null)
                    {
                        pp.AppendChild(new Indentation { FirstLine = InchesToTwips(s.FirstLineIndent).ToString() });
                    }
                    else if (string.IsNullOrEmpty(existingIndent.FirstLine?.Value) && string.IsNullOrEmpty(existingIndent.Left?.Value))
                    {
                        pp.AppendChild(new Indentation { FirstLine = InchesToTwips(s.FirstLineIndent).ToString() });
                    }
                }

                // Apply font/size to runs
                foreach (var run in para.Elements<Run>())
                {
                    if (run.RunProperties == null)
                    {
                        run.PrependChild(new RunProperties(
                            new RunFonts { Ascii = s.BodyFontFamily, HighAnsi = s.BodyFontFamily, EastAsia = s.BodyFontFamily, ComplexScript = s.BodyFontFamily },
                            new FontSize { Val = PtToHalfPtStr(s.BodyFontSize) }
                        ));
                    }
                    else
                    {
                        var existingRunFonts = run.RunProperties.RunFonts;
                        if (existingRunFonts == null)
                        {
                            run.RunProperties.PrependChild(new RunFonts { Ascii = s.BodyFontFamily, HighAnsi = s.BodyFontFamily, EastAsia = s.BodyFontFamily, ComplexScript = s.BodyFontFamily });
                        }
                        var existingFontSize = run.RunProperties.FontSize;
                        if (existingFontSize == null)
                        {
                            run.RunProperties.Append(new FontSize { Val = PtToHalfPtStr(s.BodyFontSize) });
                        }
                    }
                }
            }
        }

        // ─── TABLE FORMATTING ────────────────────────────────

        /// <summary>
        /// Formats all tables: borders, font size, header row bold, cell padding.
        /// </summary>
        private void FormatAllTables(Body body, ThesisFormatSettings s)
        {
            foreach (var table in body.Elements<Table>())
            {
                var tp = table.Elements<TableProperties>().FirstOrDefault();
                if (tp == null)
                {
                    tp = new TableProperties();
                    table.InsertAt(tp, 0);
                }

                // Apply table borders
                var existingBorders = tp.Elements<TableBorders>().FirstOrDefault();
                if (existingBorders != null) existingBorders.Remove();
                tp.AppendChild(new TableBorders(
                    new TopBorder { Val = BorderValues.Single, Size = 4 },
                    new BottomBorder { Val = BorderValues.Single, Size = 4 },
                    new LeftBorder { Val = BorderValues.Single, Size = 4 },
                    new RightBorder { Val = BorderValues.Single, Size = 4 },
                    new InsideHorizontalBorder { Val = BorderValues.Single, Size = 4 },
                    new InsideVerticalBorder { Val = BorderValues.Single, Size = 4 }
                ));

                // Set table width to 100%
                var existingWidth = tp.Elements<TableWidth>().FirstOrDefault();
                if (existingWidth != null) existingWidth.Remove();
                tp.AppendChild(new TableWidth { Width = "5000", Type = TableWidthUnitValues.Pct });

                // Format each row
                int rowIndex = 0;
                foreach (var row in table.Elements<TableRow>())
                {
                    foreach (var cell in row.Elements<TableCell>())
                    {
                        // Format paragraphs inside the cell
                        foreach (var cellPara in cell.Elements<Paragraph>())
                        {
                            var cellPP = cellPara.ParagraphProperties;
                            if (cellPP == null)
                            {
                                cellPP = new ParagraphProperties();
                                cellPara.InsertAt(cellPP, 0);
                            }

                            // Cell spacing
                            var cellSpacing = cellPP.Elements<SpacingBetweenLines>().FirstOrDefault();
                            if (cellSpacing != null) cellSpacing.Remove();
                            cellPP.AppendChild(MakeSpacingRaw("40", "40", "240"));

                            // Cell font size (10pt for table content)
                            foreach (var cellRun in cellPara.Elements<Run>())
                            {
                                if (cellRun.RunProperties == null)
                                {
                                    cellRun.PrependChild(new RunProperties(
                                        new RunFonts { Ascii = s.BodyFontFamily, HighAnsi = s.BodyFontFamily },
                                        new FontSize { Val = PtToHalfPtStr(10) }
                                    ));
                                }
                                else
                                {
                                    if (cellRun.RunProperties.FontSize == null)
                                        cellRun.RunProperties.Append(new FontSize { Val = PtToHalfPtStr(10) });
                                }
                            }
                        }
                    }
                    rowIndex++;
                }

                // Bold the first row (header)
                var firstRow = table.Elements<TableRow>().FirstOrDefault();
                if (firstRow != null)
                {
                    foreach (var cell in firstRow.Elements<TableCell>())
                    {
                        foreach (var cellPara in cell.Elements<Paragraph>())
                        {
                            // Center header
                            var cellPP = cellPara.ParagraphProperties;
                            if (cellPP == null)
                            {
                                cellPP = new ParagraphProperties();
                                cellPara.InsertAt(cellPP, 0);
                            }
                            var existJust = cellPP.Justification;
                            if (existJust != null) existJust.Remove();
                            cellPP.PrependChild(new Justification { Val = JustificationValues.Center });

                            foreach (var cellRun in cellPara.Elements<Run>())
                            {
                                if (cellRun.RunProperties == null)
                                {
                                    cellRun.PrependChild(new RunProperties(new Bold()));
                                }
                                else if (cellRun.RunProperties.Bold == null)
                                {
                                    cellRun.RunProperties.PrependChild(new Bold());
                                }
                            }
                        }
                    }
                }
            }
        }

        // ─── CAPTION FORMATTING ──────────────────────────────

        private bool IsCaptionParagraph(Paragraph para, ThesisFormatSettings s)
        {
            var text = GetParagraphText(para).Trim();
            if (string.IsNullOrEmpty(text)) return false;
            var upper = text.ToUpperInvariant();
            bool isGenericCaption = upper.StartsWith("FIGURE") || upper.StartsWith("TABLE") ||
                                     upper.StartsWith("FIG.") || upper.StartsWith("TAB.");
            if (isGenericCaption) return true;
            if (!string.IsNullOrEmpty(s.FigureCaptionPrefix) && upper.StartsWith(s.FigureCaptionPrefix.ToUpperInvariant())) return true;
            if (!string.IsNullOrEmpty(s.TableCaptionPrefix) && upper.StartsWith(s.TableCaptionPrefix.ToUpperInvariant())) return true;
            return false;
        }

        /// <summary>
        /// Formats figure and table captions: smaller font, bold prefix, centered or left-aligned.
        /// </summary>
        private void FormatCaptions(Body body, ThesisFormatSettings s)
        {
            foreach (var para in body.Elements<Paragraph>())
            {
                if (!IsCaptionParagraph(para, s)) continue;

                var text = GetParagraphText(para).Trim();
                var pp = para.ParagraphProperties;
                if (pp == null)
                {
                    pp = new ParagraphProperties();
                    para.InsertAt(pp, 0);
                }

                // Caption alignment
                var existJust = pp.Justification;
                if (existJust != null) existJust.Remove();
                pp.PrependChild(new Justification { Val = JustificationValues.Center });

                // Caption spacing
                var existSpacing = pp.Elements<SpacingBetweenLines>().FirstOrDefault();
                if (existSpacing != null) existSpacing.Remove();
                pp.AppendChild(MakeSpacingRaw(PtToTwips(6).ToString(), PtToTwips(6).ToString(), LineSpacingVal(s.BodyLineSpacing)));

                // Caption font
                var captionHalfPt = PtToHalfPtStr(s.CaptionFontSize > 0 ? s.CaptionFontSize : 10);
                foreach (var run in para.Elements<Run>())
                {
                    if (run.RunProperties == null)
                    {
                        run.PrependChild(new RunProperties(
                            new RunFonts { Ascii = s.BodyFontFamily, HighAnsi = s.BodyFontFamily },
                            new FontSize { Val = captionHalfPt }
                        ));
                        if (s.CaptionBold) run.RunProperties!.Append(new Bold());
                    }
                    else
                    {
                        if (run.RunProperties.FontSize == null)
                            run.RunProperties.Append(new FontSize { Val = captionHalfPt });
                        if (s.CaptionBold && run.RunProperties.Bold == null)
                            run.RunProperties.Append(new Bold());
                    }
                }
            }
        }

        // ─── BLOCK QUOTE FORMATTING ──────────────────────────

        /// <summary>
        /// Detects block quotes (paragraphs with significant left indent) and formats them.
        /// </summary>
        private void FormatBlockQuotes(Body body, ThesisFormatSettings s)
        {
            int blockIndentLeft = InchesToTwips(s.BlockQuoteLeftIndent > 0 ? s.BlockQuoteLeftIndent : 0.5m);
            int blockIndentRight = InchesToTwips(s.BlockQuoteRightIndent > 0 ? s.BlockQuoteRightIndent : 0.5m);
            string blockLineSpacing = LineSpacingVal(s.BlockQuoteLineSpacing > 0 ? s.BlockQuoteLineSpacing : 1.15m);

            foreach (var para in body.Elements<Paragraph>())
            {
                var pp = para.ParagraphProperties;
                if (pp == null) continue;

                // Detect block quote: has left indent set by user or is a long indented paragraph
                var existingIndent = pp.Indentation;
                if (existingIndent != null && !string.IsNullOrEmpty(existingIndent.Left?.Value))
                {
                    int leftVal = 0;
                    if (int.TryParse(existingIndent.Left.Value, out leftVal) && leftVal >= 360) // >= 0.25 inch
                    {
                        // This is likely a block quote — ensure proper formatting
                        existingIndent.Left = blockIndentLeft.ToString();
                        if (string.IsNullOrEmpty(existingIndent.Right?.Value))
                            existingIndent.Right = blockIndentRight.ToString();

                        // Block quote line spacing
                        var spacing = pp.Elements<SpacingBetweenLines>().FirstOrDefault();
                        if (spacing != null)
                        {
                            spacing.Line = blockLineSpacing;
                        }

                        // Reduce font size for block quotes
                        foreach (var run in para.Elements<Run>())
                        {
                            if (run.RunProperties?.FontSize == null)
                            {
                                if (run.RunProperties == null)
                                {
                                    run.PrependChild(new RunProperties(
                                        new FontSize { Val = PtToHalfPtStr(s.BodyFontSize - 1) }
                                    ));
                                }
                                else
                                {
                                    run.RunProperties.Append(new FontSize { Val = PtToHalfPtStr(s.BodyFontSize - 1) });
                                }
                            }
                        }
                    }
                }
            }
        }

        // ─── REFERENCES FORMATTING ───────────────────────────

        /// <summary>
        /// Detects the references section and applies hanging indent formatting.
        /// </summary>
        private void FormatReferencesSection(Body body, ThesisFormatSettings s)
        {
            bool inReferencesSection = false;
            var paragraphs = body.Elements<Paragraph>().ToList();

            for (int i = 0; i < paragraphs.Count; i++)
            {
                var text = GetParagraphText(paragraphs[i]).Trim().ToUpperInvariant();

                // Detect start of references section
                if (text.Contains("REFERENCES") || text.Contains("BIBLIOGRAPHY") || text.Contains("WORKS CITED"))
                {
                    inReferencesSection = true;
                    continue;
                }

                // Detect end (next heading or appendices)
                if (inReferencesSection && (text.Contains("APPENDIX") || System.Text.RegularExpressions.Regex.IsMatch(text, @"^(CHAPTER|CHAPTER\s+\d)")))
                {
                    break;
                }

                if (!inReferencesSection) continue;

                var para = paragraphs[i];
                var pp = para.ParagraphProperties;
                if (pp == null)
                {
                    pp = new ParagraphProperties();
                    para.InsertAt(pp, 0);
                }

                // Apply hanging indent (0.5 inch)
                var existingIndent = pp.Indentation;
                if (existingIndent != null)
                {
                    if (string.IsNullOrEmpty(existingIndent.Left?.Value))
                        existingIndent.Left = "480";
                    if (string.IsNullOrEmpty(existingIndent.Hanging?.Value))
                        existingIndent.Hanging = "480";
                }
                else
                {
                    pp.AppendChild(new Indentation { Left = "480", Hanging = "480" });
                }

                // References spacing
                var existSpacing = pp.Elements<SpacingBetweenLines>().FirstOrDefault();
                if (existSpacing != null) existSpacing.Remove();
                pp.AppendChild(MakeSpacingRaw("0", "80", LineSpacingVal(s.BodyLineSpacing)));

                // Reference font size (11pt or body size - 1)
                foreach (var run in para.Elements<Run>())
                {
                    if (run.RunProperties?.FontSize == null)
                    {
                        if (run.RunProperties == null)
                        {
                            run.PrependChild(new RunProperties(
                                new RunFonts { Ascii = s.BodyFontFamily, HighAnsi = s.BodyFontFamily },
                                new FontSize { Val = PtToHalfPtStr(11) }
                            ));
                        }
                        else
                        {
                            run.RunProperties.Append(new FontSize { Val = PtToHalfPtStr(11) });
                        }
                    }
                }
            }
        }

        // ─── PAGE SETUP WITH SECTIONS & NUMBERING ────────────

        /// <summary>
        /// Applies page setup, creates section breaks between prelim and main content,
        /// sets up Roman numeral page numbers for prelims and Arabic for main content,
        /// and adds header/footer text.
        /// </summary>
        private void ApplyPageSetupWithSections(Body body, MainDocumentPart mainPart, ThesisFormatSettings s, int mainContentStartIndex)
        {
            // 1. Update all existing SectionProperties with page setup
            var existingSections = body.Elements<SectionProperties>().ToList();
            foreach (var sp in existingSections)
            {
                UpdateSectionProperties(sp, s);
            }

            // 2. If there's only 1 or 0 sections and main content was detected, insert a section break
            if (existingSections.Count <= 1 && mainContentStartIndex > 0)
            {
                // Insert a section break (new paragraph with section properties) before main content
                var sectionBreakPara = new Paragraph(
                    new ParagraphProperties(
                        new SectionProperties(
                            MakePageSizeElement(s),
                            MakePageMarginElement(s),
                            MakePrelimFooter(s)
                        )
                    )
                );
                // Insert before the paragraph at mainContentStartIndex
                var elementAtStart = body.Elements<Paragraph>().ElementAt(mainContentStartIndex);
                body.InsertBefore(sectionBreakPara, elementAtStart);
            }
            else if (existingSections.Count <= 1)
            {
                // No prelim/main split — single section with Arabic page numbers
                if (!existingSections.Any())
                    body.AppendChild(MakeFinalSectionProps(s));
            }

            // 3. Update the last section properties for main body formatting
            var lastSection = body.Elements<SectionProperties>().LastOrDefault();
            if (lastSection != null)
            {
                UpdateSectionProperties(lastSection, s);
                // Ensure Arabic page numbering for main content
                var pgNumType = lastSection.Elements<PageNumberType>().FirstOrDefault();
                if (pgNumType != null) pgNumType.Remove();
                lastSection.AppendChild(new PageNumberType { Format = NumberFormatValues.Decimal });
            }

            // 4. Ensure prelim sections have Roman numeral page numbers
            var allSections = body.Elements<SectionProperties>().ToList();
            if (allSections.Count >= 2)
            {
                // All sections except the last are prelim
                for (int i = 0; i < allSections.Count - 1; i++)
                {
                    var sp = allSections[i];
                    UpdateSectionProperties(sp, s);
                    var pgNumType = sp.Elements<PageNumberType>().FirstOrDefault();
                    if (pgNumType != null) pgNumType.Remove();
                    sp.AppendChild(new PageNumberType { Format = NumberFormatValues.LowerRoman });
                }
            }

            // 5. Add header/footer text
            if (!string.IsNullOrWhiteSpace(s.HeaderText) || !string.IsNullOrWhiteSpace(s.FooterText))
            {
                AddHeaderFooterToAllSections(body, mainPart, s);
            }
        }

        private void UpdateSectionProperties(SectionProperties sp, ThesisFormatSettings s)
        {
            // PageSize
            var pageSize = sp.Elements<PageSize>().FirstOrDefault();
            if (pageSize == null) { pageSize = new PageSize(); sp.PrependChild(pageSize); }
            else
            {
                var existing = sp.Elements<PageSize>().First();
                existing.Remove();
                sp.PrependChild(MakePageSizeElement(s));
                return;
            }
            pageSize.Width = s.PaperSize.Equals("Letter", StringComparison.OrdinalIgnoreCase) ? 12240u : 11906u;
            pageSize.Height = s.PaperSize.Equals("Letter", StringComparison.OrdinalIgnoreCase) ? 15840u : 16838u;
            pageSize.Orient = s.Orientation == "Landscape" ? PageOrientationValues.Landscape : PageOrientationValues.Portrait;

            // PageMargin
            var pageMargin = sp.Elements<PageMargin>().FirstOrDefault();
            if (pageMargin == null) { pageMargin = new PageMargin(); sp.PrependChild(pageMargin); }
            pageMargin.Top = new Int32Value(InchesToTwips(s.MarginTop));
            pageMargin.Bottom = new Int32Value(InchesToTwips(s.MarginBottom));
            pageMargin.Left = new UInt32Value((uint)InchesToTwips(s.MarginLeft));
            pageMargin.Right = new UInt32Value((uint)InchesToTwips(s.MarginRight));
            pageMargin.Header = new UInt32Value(720u);
            pageMargin.Footer = new UInt32Value(720u);
        }

        private PageSize MakePageSizeElement(ThesisFormatSettings s)
        {
            var ps = new PageSize();
            ps.Width = s.PaperSize.Equals("Letter", StringComparison.OrdinalIgnoreCase) ? 12240u : 11906u;
            ps.Height = s.PaperSize.Equals("Letter", StringComparison.OrdinalIgnoreCase) ? 15840u : 16838u;
            ps.Orient = s.Orientation == "Landscape" ? PageOrientationValues.Landscape : PageOrientationValues.Portrait;
            return ps;
        }

        private PageMargin MakePageMarginElement(ThesisFormatSettings s)
        {
            var pm = new PageMargin();
            pm.Top = new Int32Value(InchesToTwips(s.MarginTop));
            pm.Bottom = new Int32Value(InchesToTwips(s.MarginBottom));
            pm.Left = new UInt32Value((uint)InchesToTwips(s.MarginLeft));
            pm.Right = new UInt32Value((uint)InchesToTwips(s.MarginRight));
            pm.Header = new UInt32Value(720u);
            pm.Footer = new UInt32Value(720u);
            return pm;
        }

        private FooterReference MakePrelimFooter(ThesisFormatSettings s)
        {
            var fr = new FooterReference { Type = HeaderFooterValues.Default };
            var fp = new Paragraph();
            var fpp = new ParagraphProperties();
            fpp.Append(new Justification { Val = JustificationValues.Center });
            fp.Append(fpp);
            var frun = new Run(new Text(" "));
            frun.Append(new RunProperties(
                new FontSize { Val = PtToHalfPtStr(10) },
                new RunFonts { Ascii = s.BodyFontFamily, HighAnsi = s.BodyFontFamily }
            ));
            fp.Append(frun);
            fr.Append(fp);
            return fr;
        }

        private SectionProperties MakeFinalSectionProps(ThesisFormatSettings s)
        {
            var sp = new SectionProperties();
            sp.PrependChild(MakePageSizeElement(s));
            sp.PrependChild(MakePageMarginElement(s));
            sp.AppendChild(new PageNumberType { Format = NumberFormatValues.Decimal });

            // Footer with page number
            var fr = new FooterReference { Type = HeaderFooterValues.Default };
            var fp = new Paragraph();
            var fpp = new ParagraphProperties();
            var justify = s.PageNumberPosition switch
            {
                "TopRight" or "BottomRight" => JustificationValues.Right,
                "TopLeft" or "BottomLeft" => JustificationValues.Left,
                _ => JustificationValues.Center
            };
            fpp.Append(new Justification { Val = justify });
            fp.Append(fpp);
            var frun = new Run(new Text(" "));
            frun.Append(new RunProperties(
                new FontSize { Val = PtToHalfPtStr(10) },
                new RunFonts { Ascii = s.BodyFontFamily, HighAnsi = s.BodyFontFamily }
            ));
            fp.Append(frun);
            fr.Append(fp);
            sp.Append(fr);
            return sp;
        }

        // ─── HEADER / FOOTER TEXT ────────────────────────────

        /// <summary>
        /// Adds header text and footer text to all section properties.
        /// </summary>
        private void AddHeaderFooterToAllSections(Body body, MainDocumentPart mainPart, ThesisFormatSettings s)
        {
            // Ensure header and footer parts exist
            if (mainPart.HeaderParts == null || !mainPart.HeaderParts.Any())
            {
                var headerPart = mainPart.AddNewPart<HeaderPart>("rIdHeader");
                var header = new Header(
                    new Paragraph(
                        new ParagraphProperties(new Justification { Val = JustificationValues.Center }),
                        new Run(
                            new RunProperties(
                                new FontSize { Val = PtToHalfPtStr(9) },
                                new RunFonts { Ascii = s.BodyFontFamily, HighAnsi = s.BodyFontFamily },
                                new Color { Val = "666666" }
                            ),
                            new Text(s.HeaderText ?? "") { Space = SpaceProcessingModeValues.Preserve }
                        )
                    )
                );
                header.Save(headerPart);
            }

            if (mainPart.FooterParts == null || !mainPart.FooterParts.Any())
            {
                var footerPart = mainPart.AddNewPart<FooterPart>("rIdFooter");
                var justify = s.PageNumberPosition switch
                {
                    "TopRight" or "BottomRight" => JustificationValues.Right,
                    "TopLeft" or "BottomLeft" => JustificationValues.Left,
                    _ => JustificationValues.Center
                };
                var footerPara = new Paragraph();
                var fpp = new ParagraphProperties();
                fpp.Append(new Justification { Val = justify });
                footerPara.Append(fpp);
                if (!string.IsNullOrWhiteSpace(s.FooterText))
                {
                    footerPara.Append(new Run(
                        new RunProperties(
                            new FontSize { Val = PtToHalfPtStr(8) },
                            new RunFonts { Ascii = s.BodyFontFamily, HighAnsi = s.BodyFontFamily },
                            new Color { Val = "999999" }
                        ),
                        new Text(s.FooterText + "  ") { Space = SpaceProcessingModeValues.Preserve }
                    ));
                }
                var frun = new Run(new Text(" "));
                frun.Append(new RunProperties(
                    new FontSize { Val = PtToHalfPtStr(10) },
                    new RunFonts { Ascii = s.BodyFontFamily, HighAnsi = s.BodyFontFamily }
                ));
                footerPara.Append(frun);

                var footer = new Footer(footerPara);
                footer.Save(footerPart);
            }

            // Add header/footer references to all section properties
            foreach (var sp in body.Elements<SectionProperties>())
            {
                if (!string.IsNullOrWhiteSpace(s.HeaderText))
                {
                    if (!sp.Elements<HeaderReference>().Any())
                    {
                        sp.AppendChild(new HeaderReference { Type = HeaderFooterValues.Default, Id = "rIdHeader" });
                    }
                }
                if (!string.IsNullOrWhiteSpace(s.FooterText))
                {
                    var existingFooter = sp.Elements<FooterReference>().FirstOrDefault(f => f.Type == HeaderFooterValues.Default);
                    // Keep existing footer if it already has one (it may have page numbers)
                }
            }
        }

        // ─── TABLE OF CONTENTS ───────────────────────────────

        /// <summary>
        /// Inserts or updates a Table of Contents field in the document.
        /// </summary>
        private void InsertOrUpdateToc(Body body, ThesisFormatSettings s)
        {
            var tocExists = false;
            foreach (var para in body.Elements<Paragraph>())
            {
                var text = GetParagraphText(para).Trim().ToUpperInvariant();
                if (text.Contains("TABLE OF CONTENTS"))
                {
                    tocExists = true;
                    break;
                }
            }

            if (tocExists) return; // Don't add duplicate TOC

            // Insert TOC at the beginning (after any existing title page content)
            var tocPara = new Paragraph();
            var tocPP = new ParagraphProperties();
            tocPP.Append(new ParagraphStyleId { Val = "TOCHeading" });
            tocPara.Append(tocPP);
            tocPara.Append(new Run(new RunProperties(
                new RunFonts { Ascii = s.HeadingFontFamily, HighAnsi = s.HeadingFontFamily },
                new FontSize { Val = PtToHalfPtStr(s.ChapterTitleFontSize) },
                new Bold()
            ), new Text("TABLE OF CONTENTS") { Space = SpaceProcessingModeValues.Preserve }));
            body.InsertAt(tocPara, 0);

            // TOC field
            var tocFieldPara = new Paragraph();
            var tocFieldRun = new Run();
            tocFieldRun.Append(new RunProperties(
                new RunFonts { Ascii = s.BodyFontFamily, HighAnsi = s.BodyFontFamily }
            ));
            // fldChar begin
            tocFieldRun.Append(new FieldChar { FieldCharType = FieldCharValues.Begin });
            tocFieldPara.Append(tocFieldRun);

            // instrText
            var instrRun = new Run();
            instrRun.Append(new RunProperties());
            var levels = s.TocHeadingLevels > 0 ? s.TocHeadingLevels : 3;
            var leader = s.TocLeaderChar?.ToLowerInvariant() switch { "dot" => "dot", "hyphen" => "hyphen", "underline" => "underscore", _ => "dot" };
            instrRun.Append(new Text($" TOC \\o \"1-{levels}\" \\h \\z \\u \\{leader}") { Space = SpaceProcessingModeValues.Preserve });
            tocFieldPara.Append(instrRun);

            // fldChar separate
            var sepRun = new Run();
            sepRun.Append(new RunProperties());
            sepRun.Append(new FieldChar { FieldCharType = FieldCharValues.Separate });
            tocFieldPara.Append(sepRun);

            // Placeholder text
            var placeholderRun = new Run();
            placeholderRun.Append(new RunProperties(
                new RunFonts { Ascii = s.BodyFontFamily, HighAnsi = s.BodyFontFamily },
                new FontSize { Val = PtToHalfPtStr(10) },
                new Color { Val = "808080" }
            ));
            placeholderRun.Append(new Text("[Update Table of Contents in Word: References > Update Table > Update Entire Table]") { Space = SpaceProcessingModeValues.Preserve });
            tocFieldPara.Append(placeholderRun);

            // fldChar end
            var endRun = new Run();
            endRun.Append(new RunProperties());
            endRun.Append(new FieldChar { FieldCharType = FieldCharValues.End });
            tocFieldPara.Append(endRun);

            body.InsertAt(tocFieldPara, 1);

            // Add page break after TOC
            body.InsertAt(new Paragraph(new Run(new Break { Type = BreakValues.Page })), 2);
        }

        // ─── UNIT HELPERS ────────────────────────────────────

        /// <summary>
        /// Converts point size to half-point string for FontSize.Val (e.g., 12pt -> "24").
        /// </summary>
        private static string PtToHalfPtStr(decimal pt) => ((int)(pt * 2)).ToString();

        /// <summary>
        /// Converts point size to twips (twentieths of a point).
        /// </summary>
        private static int PtToTwips(decimal pt) => (int)(pt * 20);

        /// <summary>
        /// Converts inches to twips (1 inch = 1440 twips).
        /// </summary>
        private static int InchesToTwips(decimal inches) => (int)(inches * 1440);

        /// <summary>
        /// Converts line spacing multiplier to string value for SpacingBetweenLines.Line.
        /// Line spacing in Word uses 240ths of a line (e.g., 1.5 spacing = 360).
        /// </summary>
        private static string LineSpacingVal(decimal spacing) => ((int)(spacing * 240)).ToString();

        private static string SanitizeFileName(string name)
        {
            var invalid = new char[] { '\\', '/', ':', '*', '?', '"', '<', '>', '|' };
            foreach (var c in invalid) name = name.Replace(c, '_');
            return name.Trim();
        }
    }
}
