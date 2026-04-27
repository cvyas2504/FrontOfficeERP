using ClosedXML.Excel;
using FrontOfficeERP.Services;
using Microsoft.AspNetCore.Mvc;
using System.Data;

namespace FrontOfficeERP.Controllers
{
    public class ExcelCompareController : Controller
    {
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<ExcelCompareController> _logger;
        private readonly AuthService _authService;

        public ExcelCompareController(IWebHostEnvironment env, ILogger<ExcelCompareController> logger, AuthService authService)
        {
            _env = env;
            _logger = logger;
            _authService = authService;
        }

        public IActionResult Index()
        {
            if (!_authService.HasModuleAccess("ExcelCompare"))
                return RedirectToAction("AccessDenied", "Account");
            return View();
        }

        /// <summary>
        /// Step 1: Upload both files. Saves them to disk in a token-named folder.
        /// Returns token + column headers. NO server memory used.
        /// </summary>
        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> UploadFiles(IFormFile file1, IFormFile file2)
        {
            try
            {
                if (!_authService.HasModuleAccess("ExcelCompare"))
                    return Json(new { success = false, message = "Access denied." });

                if (file1 == null || file2 == null)
                    return Json(new { success = false, message = "Please upload both files." });

                // Validate file extensions
                var allowedExtensions = new[] { ".xlsx", ".xls" };
                var ext1 = Path.GetExtension(file1.FileName)?.ToLowerInvariant();
                var ext2 = Path.GetExtension(file2.FileName)?.ToLowerInvariant();
                if (!allowedExtensions.Contains(ext1) || !allowedExtensions.Contains(ext2))
                    return Json(new { success = false, message = "Only Excel files (.xlsx, .xls) are allowed." });

                // Token = folder name. Files live on disk, no dictionary needed.
                var token = Guid.NewGuid().ToString("N");
                var sessionDir = Path.Combine(_env.WebRootPath, "uploads", "excelcompare", token);
                Directory.CreateDirectory(sessionDir);

                // Save File 1 (use only extension, not full filename to prevent path traversal)
                var file1Path = Path.Combine(sessionDir, "file1.xlsx");
                using (var fs = new FileStream(file1Path, FileMode.Create))
                    await file1.CopyToAsync(fs);

                // Save File 2
                var file2Path = Path.Combine(sessionDir, "file2.xlsx");
                using (var fs = new FileStream(file2Path, FileMode.Create))
                    await file2.CopyToAsync(fs);

                // Save metadata file so we never lose file names
                var metaPath = Path.Combine(sessionDir, "meta.json");
                System.IO.File.WriteAllText(metaPath, System.Text.Json.JsonSerializer.Serialize(new
                {
                    file1Name = Path.GetFileName(file1.FileName),
                    file2Name = Path.GetFileName(file2.FileName),
                    createdAt = DateTime.Now
                }));

                // Read headers from File 1
                List<string> headers1;
                int rowCount1;
                using (var wb = new XLWorkbook(file1Path))
                {
                    var ws = wb.Worksheet(1);
                    headers1 = ws.FirstRowUsed().CellsUsed()
                        .Select(c => c.GetString().Trim())
                        .Where(h => !string.IsNullOrEmpty(h))
                        .ToList();
                    rowCount1 = ws.RowsUsed().Count() - 1;
                }

                // Read headers from File 2
                List<string> headers2;
                int rowCount2;
                using (var wb = new XLWorkbook(file2Path))
                {
                    var ws = wb.Worksheet(1);
                    headers2 = ws.FirstRowUsed().CellsUsed()
                        .Select(c => c.GetString().Trim())
                        .Where(h => !string.IsNullOrEmpty(h))
                        .ToList();
                    rowCount2 = ws.RowsUsed().Count() - 1;
                }

                // Clean up old folders (older than 2 hours)
                CleanOldFolders();

                return Json(new
                {
                    success = true,
                    token = token,
                    file1Name = Path.GetFileName(file1.FileName),
                    file2Name = Path.GetFileName(file2.FileName),
                    headers1 = headers1,
                    headers2 = headers2,
                    rowCount1 = rowCount1,
                    rowCount2 = rowCount2
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error uploading Excel files");
                return Json(new { success = false, message = "Error reading files: " + ex.Message });
            }
        }

        /// <summary>
        /// Preview: check matching reference values between two files
        /// </summary>
        [HttpPost]
        [IgnoreAntiforgeryToken]
        public IActionResult GetPreview(string token, string refColumn1, string refColumn2)
        {
            try
            {
                if (!_authService.HasModuleAccess("ExcelCompare"))
                    return Json(new { success = false, message = "Access denied." });

                var sessionDir = GetSessionDir(token);
                if (sessionDir == null)
                    return Json(new { success = false, message = "Session expired. Please upload files again." });

                var file1Path = Path.Combine(sessionDir, "file1.xlsx");
                var file2Path = Path.Combine(sessionDir, "file2.xlsx");
                if (!System.IO.File.Exists(file1Path) || !System.IO.File.Exists(file2Path))
                    return Json(new { success = false, message = "Files not found. Please upload again." });

                var refValues1 = ReadColumnValues(file1Path, refColumn1, 10);
                var refValues2 = ReadColumnValues(file2Path, refColumn2, 10);

                if (refValues1 == null)
                    return Json(new { success = false, message = $"Column '{refColumn1}' not found in File 1." });
                if (refValues2 == null)
                    return Json(new { success = false, message = $"Column '{refColumn2}' not found in File 2." });

                var set1 = new HashSet<string>(refValues1, StringComparer.OrdinalIgnoreCase);
                var set2 = new HashSet<string>(refValues2, StringComparer.OrdinalIgnoreCase);
                var common = set1.Intersect(set2, StringComparer.OrdinalIgnoreCase).ToList();

                return Json(new
                {
                    success = true,
                    sampleValues1 = refValues1,
                    sampleValues2 = refValues2,
                    commonSamples = common,
                    sampleMatchCount = common.Count
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in GetPreview");
                return Json(new { success = false, message = ex.Message });
            }
        }

        /// <summary>
        /// Step 2: Match and merge by reference column
        /// </summary>
        [HttpPost]
        [IgnoreAntiforgeryToken]
        public IActionResult MatchAndMerge(string token, string refColumn1, string refColumn2)
        {
            try
            {
                if (!_authService.HasModuleAccess("ExcelCompare"))
                    return Json(new { success = false, message = "Access denied." });

                var sessionDir = GetSessionDir(token);
                if (sessionDir == null)
                    return Json(new { success = false, message = "Session expired. Please upload files again." });

                var file1Path = Path.Combine(sessionDir, "file1.xlsx");
                var file2Path = Path.Combine(sessionDir, "file2.xlsx");
                if (!System.IO.File.Exists(file1Path) || !System.IO.File.Exists(file2Path))
                    return Json(new { success = false, message = "Files not found. Please upload again." });

                if (string.IsNullOrEmpty(refColumn1) || string.IsNullOrEmpty(refColumn2))
                    return Json(new { success = false, message = "Please select reference columns." });

                // Read file names from metadata
                string file1Name = "File1", file2Name = "File2";
                var metaPath = Path.Combine(sessionDir, "meta.json");
                if (System.IO.File.Exists(metaPath))
                {
                    var meta = System.Text.Json.JsonSerializer.Deserialize<MetaInfo>(System.IO.File.ReadAllText(metaPath));
                    if (meta != null)
                    {
                        file1Name = meta.file1Name ?? "File1";
                        file2Name = meta.file2Name ?? "File2";
                    }
                }

                // Read File 1 into DataTable
                DataTable dt1 = ReadExcelToDataTable(file1Path);
                // Read File 2 into DataTable
                DataTable dt2 = ReadExcelToDataTable(file2Path);

                if (!dt1.Columns.Contains(refColumn1))
                    return Json(new { success = false, message = $"Column '{refColumn1}' not found in {file1Name}." });
                if (!dt2.Columns.Contains(refColumn2))
                    return Json(new { success = false, message = $"Column '{refColumn2}' not found in {file2Name}." });

                // Build merged table
                var merged = new DataTable("MergedResult");
                merged.Columns.Add(refColumn1, typeof(string));

                foreach (DataColumn col in dt1.Columns)
                    if (col.ColumnName != refColumn1)
                        merged.Columns.Add(col.ColumnName, typeof(string));

                foreach (DataColumn col in dt2.Columns)
                    if (col.ColumnName != refColumn2)
                        merged.Columns.Add(col.ColumnName, typeof(string));

                // File 2 lookup by reference value
                var file2Lookup = new Dictionary<string, DataRow>(StringComparer.OrdinalIgnoreCase);
                foreach (DataRow row in dt2.Rows)
                {
                    var val = row[refColumn2]?.ToString()?.Trim();
                    if (!string.IsNullOrEmpty(val))
                        file2Lookup[val] = row;
                }

                var matchedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                int matchedCount = 0, onlyFile1 = 0, onlyFile2 = 0;
                int file1ColCount = dt1.Columns.Count - 1; // excluding ref column

                // Process File 1 rows
                foreach (DataRow row1 in dt1.Rows)
                {
                    var refVal = row1[refColumn1]?.ToString()?.Trim() ?? "";
                    var newRow = merged.NewRow();
                    newRow[refColumn1] = refVal;

                    int colIdx = 1;
                    foreach (DataColumn col in dt1.Columns)
                        if (col.ColumnName != refColumn1)
                            newRow[colIdx++] = row1[col]?.ToString() ?? "";

                    if (!string.IsNullOrEmpty(refVal) && file2Lookup.TryGetValue(refVal, out var row2))
                    {
                        matchedKeys.Add(refVal);
                        matchedCount++;
                        foreach (DataColumn col in dt2.Columns)
                            if (col.ColumnName != refColumn2)
                                newRow[colIdx++] = row2[col]?.ToString() ?? "";
                    }
                    else
                    {
                        onlyFile1++;
                        foreach (DataColumn col in dt2.Columns)
                            if (col.ColumnName != refColumn2)
                                newRow[colIdx++] = "";
                    }

                    merged.Rows.Add(newRow);
                }

                // Unmatched File 2 rows
                foreach (DataRow row2 in dt2.Rows)
                {
                    var refVal = row2[refColumn2]?.ToString()?.Trim();
                    if (!string.IsNullOrEmpty(refVal) && !matchedKeys.Contains(refVal))
                    {
                        onlyFile2++;
                        var newRow = merged.NewRow();
                        newRow[refColumn1] = refVal;

                        int colIdx = 1;
                        foreach (DataColumn col in dt1.Columns)
                            if (col.ColumnName != refColumn1)
                                newRow[colIdx++] = "";
                        foreach (DataColumn col in dt2.Columns)
                            if (col.ColumnName != refColumn2)
                                newRow[colIdx++] = row2[col]?.ToString() ?? "";

                        merged.Rows.Add(newRow);
                    }
                }

                // Generate merged Excel
                using (var wb = new XLWorkbook())
                {
                    var ws = wb.Worksheets.Add("Merged Result");

                    ws.Cell("A1").Value = "Match Summary: " + matchedCount + " matched, " + onlyFile1 + " only in " + file1Name + ", " + onlyFile2 + " only in " + file2Name;
                    ws.Cell("A1").Style.Font.Bold = true;
                    ws.Cell("A1").Style.Fill.BackgroundColor = XLColor.LightBlue;

                    ws.Cell("A2").Value = "Reference: " + file1Name + "[" + refColumn1 + "] = " + file2Name + "[" + refColumn2 + "]";
                    ws.Cell("A2").Style.Font.Italic = true;

                    // Header row at row 4
                    int headerRow = 4;
                    for (int i = 0; i < merged.Columns.Count; i++)
                    {
                        var cell = ws.Cell(headerRow, i + 1);
                        cell.Value = merged.Columns[i].ColumnName;
                        cell.Style.Font.Bold = true;
                        cell.Style.Fill.BackgroundColor = XLColor.DodgerBlue;
                        cell.Style.Font.FontColor = XLColor.White;
                        cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                    }

                    // Data rows with color coding
                    for (int r = 0; r < merged.Rows.Count; r++)
                    {
                        var dataRow = merged.Rows[r];
                        bool has1 = false, has2 = false;

                        for (int c = 1; c <= file1ColCount; c++)
                            if (!string.IsNullOrEmpty(dataRow[c]?.ToString())) { has1 = true; break; }
                        for (int c = file1ColCount + 1; c < merged.Columns.Count; c++)
                            if (!string.IsNullOrEmpty(dataRow[c]?.ToString())) { has2 = true; break; }

                        for (int c = 0; c < merged.Columns.Count; c++)
                        {
                            var cell = ws.Cell(headerRow + 1 + r, c + 1);
                            cell.Value = dataRow[c]?.ToString() ?? "";
                            cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                        }

                        var excelRow = ws.Row(headerRow + 1 + r);
                        if (has1 && has2)
                            excelRow.Style.Fill.BackgroundColor = XLColor.LightGreen;
                        else if (has1)
                            excelRow.Style.Fill.BackgroundColor = XLColor.LightYellow;
                        else
                            excelRow.Style.Fill.BackgroundColor = XLColor.LightPink;
                    }

                    ws.Columns().AdjustToContents();

                    // Legend
                    int lr = headerRow + merged.Rows.Count + 2;
                    ws.Cell(lr, 1).Value = "Legend:";
                    ws.Cell(lr, 1).Style.Font.Bold = true;
                    ws.Cell(lr + 1, 1).Value = "Green = Matched in both files";
                    ws.Cell(lr + 1, 1).Style.Fill.BackgroundColor = XLColor.LightGreen;
                    ws.Cell(lr + 2, 1).Value = "Yellow = Only in " + file1Name;
                    ws.Cell(lr + 2, 1).Style.Fill.BackgroundColor = XLColor.LightYellow;
                    ws.Cell(lr + 3, 1).Value = "Pink = Only in " + file2Name;
                    ws.Cell(lr + 3, 1).Style.Fill.BackgroundColor = XLColor.LightPink;

                    // Save result file inside session folder
                    var resultFileName = "Merged_" + Path.GetFileNameWithoutExtension(file1Name) + "_" + Path.GetFileNameWithoutExtension(file2Name) + ".xlsx";
                    var resultPath = Path.Combine(sessionDir, resultFileName);
                    wb.SaveAs(resultPath);

                    return Json(new
                    {
                        success = true,
                        token = token,
                        resultFile = resultFileName,
                        message = "Merge complete! " + matchedCount + " matched, " + onlyFile1 + " only in " + file1Name + ", " + onlyFile2 + " only in " + file2Name,
                        matchedCount = matchedCount,
                        onlyInFile1 = onlyFile1,
                        onlyInFile2 = onlyFile2,
                        totalRows = merged.Rows.Count
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in MatchAndMerge");
                return Json(new { success = false, message = "Error merging files: " + ex.Message });
            }
        }

        /// <summary>
        /// Download the merged result file
        /// </summary>
        [HttpGet]
        public IActionResult DownloadResult(string token, string file)
        {
            if (string.IsNullOrEmpty(token) || string.IsNullOrEmpty(file))
                return NotFound("Missing parameters.");

            // Sanitize filename to prevent path traversal
            if (file.Contains("..") || file.Contains("/") || file.Contains("\\"))
                return BadRequest("Invalid file name.");

            var filePath = Path.Combine(_env.WebRootPath, "uploads", "excelcompare", token, file);
            if (!System.IO.File.Exists(filePath))
                return NotFound("Result file not found. Please run the comparison again.");

            var bytes = System.IO.File.ReadAllBytes(filePath);
            return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", file);
        }

        // --- Helpers ---

        private string? GetSessionDir(string token)
        {
            if (string.IsNullOrEmpty(token)) return null;
            // Sanitize token
            if (token.Contains("..") || token.Contains("/") || token.Contains("\\"))
                return null;

            var dir = Path.Combine(_env.WebRootPath, "uploads", "excelcompare", token);
            return Directory.Exists(dir) ? dir : null;
        }

        private List<string>? ReadColumnValues(string filePath, string columnName, int maxValues)
        {
            using (var wb = new XLWorkbook(filePath))
            {
                var ws = wb.Worksheet(1);
                var firstRow = ws.FirstRowUsed();
                int? colIdx = null;

                for (int i = 1; i <= firstRow.LastCellUsed().Address.ColumnNumber; i++)
                {
                    if (firstRow.Cell(i).GetString().Trim().Equals(columnName, StringComparison.OrdinalIgnoreCase))
                    {
                        colIdx = i;
                        break;
                    }
                }
                if (colIdx == null) return null;

                return ws.RowsUsed().Skip(1)
                    .Select(r => r.Cell(colIdx.Value).GetString().Trim())
                    .Where(v => !string.IsNullOrEmpty(v))
                    .Distinct()
                    .Take(maxValues)
                    .ToList();
            }
        }

        private DataTable ReadExcelToDataTable(string filePath)
        {
            var dt = new DataTable();
            using (var wb = new XLWorkbook(filePath))
            {
                var ws = wb.Worksheet(1);
                var firstRow = ws.FirstRowUsed();
                foreach (var cell in firstRow.CellsUsed())
                    dt.Columns.Add(cell.GetString().Trim());

                foreach (var row in ws.RowsUsed().Skip(1))
                {
                    var dr = dt.NewRow();
                    for (int i = 0; i < dt.Columns.Count; i++)
                    {
                        var cell = row.Cell(i + 1);
                        dr[i] = cell.Value.IsBlank ? DBNull.Value : (object)cell.GetString().Trim();
                    }
                    dt.Rows.Add(dr);
                }
            }
            return dt;
        }

        private void CleanOldFolders()
        {
            try
            {
                var baseDir = Path.Combine(_env.WebRootPath, "uploads", "excelcompare");
                if (!Directory.Exists(baseDir)) return;

                var cutoff = DateTime.Now.AddHours(-2);
                foreach (var dir in Directory.GetDirectories(baseDir))
                {
                    if (Directory.GetCreationTime(dir) < cutoff)
                    {
                        try { Directory.Delete(dir, true); } catch { }
                    }
                }
            }
            catch { /* ignore cleanup errors */ }
        }
    }

    public class MetaInfo
    {
        public string? file1Name { get; set; }
        public string? file2Name { get; set; }
        public DateTime createdAt { get; set; }
    }
}
