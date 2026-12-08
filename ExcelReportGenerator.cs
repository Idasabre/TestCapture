using ClosedXML.Excel;

namespace TestCapture;

public static class ExcelReportGenerator
{
    public static string Generate(string folder, Dictionary<string, string> statuses, string testScenarioName, string testerName = "QA Engineer")
    {
        var images = Directory.GetFiles(folder, "*.png").OrderBy(f => f).ToList();

        using var workbook = new XLWorkbook();

        // Summary sheet
        var summary = workbook.Worksheets.Add("Summary");
        summary.Cell("A1").Value = "Test Evidence Report";
        summary.Cell("A1").Style.Font.Bold = true;
        summary.Cell("A1").Style.Font.FontSize = 16;
        summary.Cell("A3").Value = "Test Scenario:";
        summary.Cell("B3").Value = testScenarioName;
        summary.Cell("A4").Value = "Tester:";
        summary.Cell("B4").Value = testerName;
        summary.Cell("A5").Value = "Date:";
        summary.Cell("B5").Value = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        summary.Column("A").Width = 20;
        summary.Column("B").Width = 40;
        summary.Column("C").Width = 15;

        // Group images by sheet name
        var grouped = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var img in images)
        {
            string name = Path.GetFileNameWithoutExtension(img);
            string sheetName = ExtractSheetName(name);

            if (!grouped.ContainsKey(sheetName))
                grouped[sheetName] = new List<string>();
            grouped[sheetName].Add(img);
        }

        // Summary table with links and status
        int headerRow = 7;
        summary.Cell(headerRow, 1).Value = "#";
        summary.Cell(headerRow, 2).Value = "Test Case";
        summary.Cell(headerRow, 3).Value = "Status";
        var headerRange = summary.Range(headerRow, 1, headerRow, 3);
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Border.BottomBorder = XLBorderStyleValues.Thin;

        int summaryRow = headerRow + 1;
        int seq = 1;
        foreach (var kvp in grouped)
        {
            string safeSheet = SanitizeSheetName(kvp.Key);

            summary.Cell(summaryRow, 1).Value = seq;

            var cell = summary.Cell(summaryRow, 2);
            cell.Value = kvp.Key;
            cell.SetHyperlink(new XLHyperlink($"'{safeSheet}'!A1"));
            cell.Style.Font.FontColor = XLColor.Blue;
            cell.Style.Font.Underline = XLFontUnderlineValues.Single;

            string status = statuses.ContainsKey(kvp.Key) ? statuses[kvp.Key] : "";
            summary.Cell(summaryRow, 3).Value = status;
            summary.Cell(summaryRow, 3).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            if (status == "OK")
                summary.Cell(summaryRow, 3).Style.Font.FontColor = XLColor.Green;
            else if (status == "NOK")
                summary.Cell(summaryRow, 3).Style.Font.FontColor = XLColor.Red;

            summaryRow++;
            seq++;
        }

        // Create a separate sheet for each group
        foreach (var kvp in grouped)
        {
            string sheetName = kvp.Key;
            var sheetImages = kvp.Value;

            string safeSheetName = SanitizeSheetName(sheetName);
            var evidence = workbook.Worksheets.Add(safeSheetName);

            evidence.Cell("A1").Value = "Step #";
            evidence.Cell("B1").Value = "Description";
            evidence.Cell("C1").Value = "Screenshot";

            var sheetHeaderRange = evidence.Range("A1:C1");
            sheetHeaderRange.Style.Font.Bold = true;
            sheetHeaderRange.Style.Fill.BackgroundColor = XLColor.FromArgb(0, 120, 212);
            sheetHeaderRange.Style.Font.FontColor = XLColor.White;
            sheetHeaderRange.Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;

            evidence.Column("A").Width = 10;
            evidence.Column("B").Width = 40;
            evidence.Column("C").Width = 120;

            int row = 2;
            int stepNum = 1;
            foreach (var img in sheetImages)
            {
                string name = Path.GetFileNameWithoutExtension(img);
                string desc = ExtractDescription(name);

                evidence.Cell(row, 1).Value = stepNum;
                evidence.Cell(row, 1).Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
                evidence.Cell(row, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;

                evidence.Cell(row, 2).Value = desc;
                evidence.Cell(row, 2).Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
                evidence.Cell(row, 2).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
                evidence.Cell(row, 2).Style.Alignment.WrapText = true;

                // Read dimensions without keeping image in memory
                int originalWidth, originalHeight;
                using (var stream = new FileStream(img, FileMode.Open, FileAccess.Read))
                using (var tempImg = System.Drawing.Image.FromStream(stream, false, false))
                {
                    originalWidth = tempImg.Width;
                    originalHeight = tempImg.Height;
                }

                int maxWidth = 800;
                int displayWidth = Math.Min(originalWidth, maxWidth);
                int displayHeight = (int)((double)originalHeight / originalWidth * displayWidth);

                evidence.Row(row).Height = displayHeight * 0.75;

                evidence.AddPicture(img)
                    .MoveTo(evidence.Cell(row, 3))
                    .WithSize(displayWidth, displayHeight);

                row++;
                stepNum++;
            }
        }

        // Fixed filename — always overwrites previous report
        string outputPath = Path.Combine(folder, $"{testScenarioName}_Evidence.xlsx");

        try
        {
            if (File.Exists(outputPath))
                File.Delete(outputPath);
            workbook.SaveAs(outputPath);
        }
        catch (IOException)
        {
            MessageBox.Show(
                "Excel report is currently open.\nPlease close it and try again.",
                "File In Use",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return null;
        }

        return outputPath;
    }

    private static string ExtractSheetName(string fileName)
    {
        int start = fileName.IndexOf('[');
        int end = fileName.IndexOf(']');
        if (start >= 0 && end > start)
            return fileName.Substring(start + 1, end - start - 1);
        return "Evidence";
    }

    private static string ExtractDescription(string fileName)
    {
        int closeBracket = fileName.IndexOf(']');
        if (closeBracket < 0) return fileName;

        string afterBracket = fileName.Substring(closeBracket + 2);
        int lastUnderscore = afterBracket.LastIndexOf('_');
        if (lastUnderscore > 0)
            return afterBracket.Substring(0, lastUnderscore);
        return afterBracket;
    }

    private static string SanitizeSheetName(string name)
    {
        char[] invalid = { '[', ']', '*', '?', '/', '\\', ':' };
        foreach (var c in invalid)
            name = name.Replace(c, '-');
        if (name.Length > 31)
            name = name.Substring(0, 31);
        return string.IsNullOrWhiteSpace(name) ? "Evidence" : name;
    }
}