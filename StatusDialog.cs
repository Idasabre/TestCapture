using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace TestCapture;

public class StatusDialog : Form
{
    public Dictionary<string, string> Results { get; private set; } = new();
    private List<(string tc, ComboBox combo)> _combos = new();

    public StatusDialog(List<string> testCases)
    {
        Text = "Set Test Case Status";
        Width = 400;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        int y = 20;

        // Header
        Controls.Add(new Label { Left = 20, Top = y, Width = 80, Text = "Test Case", Font = new System.Drawing.Font("Segoe UI", 9f, System.Drawing.FontStyle.Bold) });
        Controls.Add(new Label { Left = 150, Top = y, Width = 80, Text = "Status", Font = new System.Drawing.Font("Segoe UI", 9f, System.Drawing.FontStyle.Bold) });
        y += 30;

        foreach (var tc in testCases)
        {
            Controls.Add(new Label { Left = 20, Top = y + 3, Width = 120, Text = tc });
            var combo = new ComboBox
            {
                Left = 150,
                Top = y,
                Width = 120,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            combo.Items.AddRange(new object[] { "OK", "NOK" });
            combo.SelectedIndex = 0;
            Controls.Add(combo);
            _combos.Add((tc, combo));
            y += 35;
        }

        y += 35;
        var btnOk = new Button { Left = 150, Top = y, Width = 80, Text = "Generate", DialogResult = DialogResult.OK };
        btnOk.Click += (s, e) =>
        {
            foreach (var (tc, combo) in _combos)
                Results[tc] = combo.SelectedItem.ToString();
        };
        Controls.Add(btnOk);

        var btnCancel = new Button { Left = 235, Top = y, Width = 65, Text = "Cancel", DialogResult = DialogResult.Cancel };
        Controls.Add(btnCancel);

		Height = y + 100;
		//ClientSize = new Size(320, y + 50);
		AcceptButton = btnOk;
        CancelButton = btnCancel;
    }
}