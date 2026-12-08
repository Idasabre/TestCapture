namespace TestCapture;

public static class ReportGenerator
{
    public static void GenerateHtmlReport(string folder, string testScenarioName)
    {
        var images = Directory.GetFiles(folder, "*.png").OrderBy(f => f).ToList();

        // Group by sheet name
        var grouped = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var img in images)
        {
            string name = Path.GetFileNameWithoutExtension(img);
            string sheetName = ExtractSheetName(name);
            if (!grouped.ContainsKey(sheetName))
                grouped[sheetName] = new List<string>();
            grouped[sheetName].Add(img);
        }

        string html = $@"<!DOCTYPE html>
<html>
<head>
    <title>Evidence: {System.Net.WebUtility.HtmlEncode(testScenarioName)}</title>
    <style>
        body {{ font-family: 'Segoe UI', Arial, sans-serif; margin: 20px; background: #f5f5f5; }}
        h1 {{ color: #0078d4; }}
        h2 {{ color: #333; margin-top: 40px; border-bottom: 2px solid #0078d4; padding-bottom: 8px; }}
        .step {{ background: white; margin-bottom: 25px; padding: 15px;
                 border-radius: 8px; box-shadow: 0 2px 4px rgba(0,0,0,0.1); }}
        .step h3 {{ color: #333; margin-top: 0; }}
        img {{ max-width: 100%; border: 1px solid #ddd; border-radius: 4px; display: block; }}
        .meta {{ color: #666; font-size: 0.9em; }}
        .toc {{ background: white; padding: 20px; border-radius: 8px; margin-bottom: 30px;
                box-shadow: 0 2px 4px rgba(0,0,0,0.1); }}
        .toc a {{ display: block; padding: 6px 0; color: #0078d4; text-decoration: none; font-size: 1.05em; }}
        .toc a:hover {{ text-decoration: underline; }}
        .back-to-top {{ display: inline-block; margin-top: 15px; padding: 8px 16px;
                        background: #0078d4; color: white; text-decoration: none;
                        border-radius: 4px; font-size: 0.9em; }}
        .back-to-top:hover {{ background: #005a9e; }}
    </style>
</head>
<body>
<div id='top'></div>
<h1>📋 Test Evidence: {System.Net.WebUtility.HtmlEncode(testScenarioName)}</h1>
<p class='meta'>Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}</p>
<p class='meta'>Total Sections: {grouped.Count}</p>
<hr/>

<div class='toc'>
<h3>📑 Sections</h3>
";

        // Table of contents
        foreach (var kvp in grouped)
        {
            string id = SanitizeAnchor(kvp.Key);
            html += $"<a href='#{id}'>▶ {System.Net.WebUtility.HtmlEncode(kvp.Key)} ({kvp.Value.Count} steps)</a>\n";
        }
        html += "</div>\n";

        // Each section
        foreach (var kvp in grouped)
        {
            string sheetName = kvp.Key;
            string id = SanitizeAnchor(sheetName);
            var sheetImages = kvp.Value;

            html += $"<h2 id='{id}'>📂 {System.Net.WebUtility.HtmlEncode(sheetName)}</h2>\n";

            int step = 1;
            foreach (var img in sheetImages)
            {
                string name = Path.GetFileNameWithoutExtension(img);
                string desc = ExtractDescription(name);

                // Embed image as Base64 data URI — no file path issues, fully self-contained
                string base64 = ImageToBase64(img);

                html += $@"<div class='step'>
    <h3>Step {step}: {System.Net.WebUtility.HtmlEncode(desc)}</h3>
    <img src='data:image/png;base64,{base64}' alt='{System.Net.WebUtility.HtmlEncode(desc)}' />
</div>
";
                step++;
            }

            html += "<a class='back-to-top' href='#top'>⬆ Back to Top</a>\n";
        }

        // Clipboard text files
        var textFiles = Directory.GetFiles(folder, "CLIP_*.txt").OrderBy(f => f);
        if (textFiles.Any())
        {
            html += "<h2 id='clipboard'>📋 Clipboard Captures</h2>\n";
            foreach (var txt in textFiles)
            {
                string content = File.ReadAllText(txt);
                html += $@"<div class='step'>
    <h3>📋 {System.Net.WebUtility.HtmlEncode(Path.GetFileNameWithoutExtension(txt))}</h3>
    <pre style='background:#1e1e1e;color:#d4d4d4;padding:15px;border-radius:4px;overflow-x:auto;'>{System.Net.WebUtility.HtmlEncode(content)}</pre>
</div>
";
            }
            html += "<a class='back-to-top' href='#top'>⬆ Back to Top</a>\n";
        }

        html += "</body></html>";
        File.WriteAllText(Path.Combine(folder, $"{testScenarioName}_Evidence.html"), html);
    }

    /// <summary>
    /// Reads a PNG file and returns its Base64 string for use in a data URI.
    /// </summary>
    private static string ImageToBase64(string filePath)
    {
        byte[] bytes = File.ReadAllBytes(filePath);
        return Convert.ToBase64String(bytes);
    }

    /// <summary>
    /// Converts a sheet name into a safe HTML anchor ID (lowercase, spaces to dashes,
    /// strips characters that are invalid in HTML id attributes).
    /// </summary>
    private static string SanitizeAnchor(string name)
    {
        return System.Text.RegularExpressions.Regex
            .Replace(name.ToLower(), @"[^a-z0-9\-_]", "-");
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
}