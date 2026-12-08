using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace TestCapture;

public class ManageScreenshotsDialog : Form
{
	private readonly ListView _listView;
	private readonly PictureBox _preview;
	private readonly string _folder;
	private readonly ToolTip _toolTip;
	private readonly Button _moveUpBtn;
	private readonly Button _moveDownBtn;
	private readonly Button _deleteBtn;
	private readonly List<Button> _singleSelectionButtons = new();

	private List<string> _files = new();
	private bool _loading;

	public string RetakeFilePath { get; private set; } = "";

	public ManageScreenshotsDialog(string folder)
	{
		_folder = folder;

		Text = "Manage Screenshots";
		Width = 1100;
		Height = 750;
		StartPosition = FormStartPosition.CenterParent;
		FormBorderStyle = FormBorderStyle.Sizable;
		MinimumSize = new Size(900, 620);

		_listView = new ListView
		{
			Left = 10,
			Top = 10,
			Width = 560,
			Height = 520,
			View = View.Details,
			FullRowSelect = true,
			GridLines = true,
			MultiSelect = true,
			HideSelection = false,
			Anchor = AnchorStyles.Top |
					 AnchorStyles.Bottom |
					 AnchorStyles.Left |
					 AnchorStyles.Right
		};

		_listView.Columns.Add("Step", 70, HorizontalAlignment.Left);
		_listView.Columns.Add("Test Case", 140, HorizontalAlignment.Left);
		_listView.Columns.Add("Description", 350, HorizontalAlignment.Left);
		_listView.SelectedIndexChanged += OnSelectionChanged;
		_listView.ItemChecked += (s, e) =>
		{
			OnSelectionChanged(s, EventArgs.Empty);
		};
		_listView.KeyDown += OnListKeyDown;
		Controls.Add(_listView);

		_moveUpBtn = new Button
		{
			Left = 580,
			Top = 10,
			Width = 32,
			Height = 30,
			Text = "\u2191",
			Font = new Font("Segoe UI", 10.5f),
			FlatStyle = FlatStyle.Flat,
			Anchor = AnchorStyles.Top | AnchorStyles.Right
		};
		_moveUpBtn.Click += (s, e) => MoveSelected(-1);
		Controls.Add(_moveUpBtn);

		_moveDownBtn = new Button
		{
			Left = 580,
			Top = 46,
			Width = 32,
			Height = 30,
			Text = "\u2193",
			Font = new Font("Segoe UI", 10.5f),
			FlatStyle = FlatStyle.Flat,
			Anchor = AnchorStyles.Top | AnchorStyles.Right
		};
		_moveDownBtn.Click += (s, e) => MoveSelected(1);
		Controls.Add(_moveDownBtn);

		var renumberBtn = new Button
		{
			Left = 580,
			Top = 82,
			Width = 32,
			Height = 42,
			Text = "🔢",
			Font = new Font("Segoe UI", 10f),
			FlatStyle = FlatStyle.Flat,
			Anchor = AnchorStyles.Top | AnchorStyles.Right
		};
		renumberBtn.Click += OnRenumber;
		Controls.Add(renumberBtn);

		_toolTip = new ToolTip();
		_toolTip.SetToolTip(
			_moveUpBtn,
			"Move selected screenshots up");
		_toolTip.SetToolTip(
			_moveDownBtn,
			"Move selected screenshots down");
		_toolTip.SetToolTip(
			renumberBtn,
			"Renumber all screenshots sequentially");

		_preview = new PictureBox
		{
			Left = 620,
			Top = 10,
			Width = 440,
			Height = 360,
			SizeMode = PictureBoxSizeMode.Zoom,
			BorderStyle = BorderStyle.FixedSingle,
			Anchor = AnchorStyles.Top |
					 AnchorStyles.Right |
					 AnchorStyles.Bottom
		};
		Controls.Add(_preview);

		_deleteBtn = new Button
		{
			Left = 10,
			Top = 550,
			Width = 180,
			Height = 38,
			Text = "🗑️ Delete Selected",
			BackColor = Color.FromArgb(220, 50, 50),
			ForeColor = Color.White,
			FlatStyle = FlatStyle.Flat,
			Anchor = AnchorStyles.Left | AnchorStyles.Bottom
		};
		_deleteBtn.Click += OnDelete;
		Controls.Add(_deleteBtn);

		var deleteAllSheetBtn = new Button
		{
			Left = 200,
			Top = 550,
			Width = 190,
			Height = 38,
			Text = "🗑️ Delete All in Sheet",
			FlatStyle = FlatStyle.Flat,
			Anchor = AnchorStyles.Left | AnchorStyles.Bottom
		};
		deleteAllSheetBtn.Click += OnDeleteAllInSheet;
		Controls.Add(deleteAllSheetBtn);
		_singleSelectionButtons.Add(deleteAllSheetBtn);

		var renameSheetBtn = new Button
		{
			Left = 10,
			Top = 596,
			Width = 180,
			Height = 38,
			Text = "✏️ Rename Sheet",
			FlatStyle = FlatStyle.Flat,
			BackColor = Color.FromArgb(0, 120, 212),
			ForeColor = Color.White,
			Anchor = AnchorStyles.Left | AnchorStyles.Bottom
		};
		renameSheetBtn.Click += OnRenameSheet;
		Controls.Add(renameSheetBtn);
		_singleSelectionButtons.Add(renameSheetBtn);

		var editDescBtn = new Button
		{
			Left = 200,
			Top = 596,
			Width = 190,
			Height = 38,
			Text = "📝 Edit Description",
			FlatStyle = FlatStyle.Flat,
			BackColor = Color.FromArgb(80, 80, 80),
			ForeColor = Color.White,
			Anchor = AnchorStyles.Left | AnchorStyles.Bottom
		};
		editDescBtn.Click += OnEditDescription;
		Controls.Add(editDescBtn);
		_singleSelectionButtons.Add(editDescBtn);

		var retakeBtn = new Button
		{
			Left = 10,
			Top = 642,
			Width = 180,
			Height = 38,
			Text = "📷 Retake Screenshot",
			FlatStyle = FlatStyle.Flat,
			BackColor = Color.FromArgb(0, 100, 0),
			ForeColor = Color.White,
			Anchor = AnchorStyles.Left | AnchorStyles.Bottom
		};
		retakeBtn.Click += OnRetake;
		Controls.Add(retakeBtn);
		_singleSelectionButtons.Add(retakeBtn);

		var closeBtn = new Button
		{
			Left = 970,
			Top = 642,
			Width = 100,
			Height = 38,
			Text = "Close",
			DialogResult = DialogResult.OK,
			Anchor = AnchorStyles.Bottom | AnchorStyles.Right
		};
		Controls.Add(closeBtn);
		CancelButton = closeBtn;

		Controls.Add(new TextBox
		{
			Left = 620,
			Top = 380,
			Width = 440,
			Height = 200,
			Multiline = true,
			ReadOnly = true,
			// ScrollBars = ScrollBars.Vertical,
			BorderStyle = BorderStyle.None,
			BackColor = SystemColors.Control,
			ForeColor = Color.DimGray,
			Font = new Font("Segoe UI", 9f),
			Anchor = AnchorStyles.Right | AnchorStyles.Bottom,
			Text = string.Join(
		Environment.NewLine,
		"• ⬆⬇ Move step order",
		"• 🔢 Renumber all files",
		"• Delete Selected: remove selected screenshots",
		"• Delete All in Sheet: remove all screenshots in selected test case",
		"• Rename Sheet: rename the selected test case for all matching files",
		"• Edit Description: update the step description",
		"• Retake: closes dialog, then use F8/F9 to replace the selected screenshot")
		});

		var multiSelectTipsLabel = new Label
		{
			Left = 620,
			Top = 580,
			Width = 440,
			Height = 30,
			Text = "ⓘ Multiple selection for delete and move tips",
			ForeColor = Color.FromArgb(0, 120, 212),
			Font = new Font("Segoe UI", 9f),
			Anchor = AnchorStyles.Right | AnchorStyles.Bottom
		};
		Controls.Add(multiSelectTipsLabel);

		_toolTip.AutoPopDelay = 20000;
		_toolTip.InitialDelay = 400;
		_toolTip.ReshowDelay = 200;

		_toolTip.SetToolTip(
			multiSelectTipsLabel,
			string.Join(
				Environment.NewLine,
				"Multiple selection for delete and move:",
				"",
				"• Tick the checkboxes beside two or more steps.",
				"• Click Delete Selected, ⬆ or ⬇ to act on all checked steps.",
				"• If nothing is checked, highlighted rows are used.",
				"• Ctrl+A: check all | Ctrl+D: uncheck all.",
				"• Moving preserves relative order and updates filename counters.",
				"• Regenerate reports after moving or deleting files.",
				"• Sheet actions, Edit Description and Retake require one chosen step."));

		LoadFiles();
	}

	private List<int> SelectedIndices()
	{
		if (_listView.CheckedIndices.Count > 0)
		{
			return _listView.CheckedIndices
				.Cast<int>()
				.OrderBy(i => i)
				.ToList();
		}

		return _listView.SelectedIndices
			.Cast<int>()
			.OrderBy(i => i)
			.ToList();
	}

	private List<string> SelectedFiles()
	{
		return SelectedIndices()
			.Select(i => _files[i])
			.ToList();
	}

	private void LoadFiles(
		IEnumerable<string> selectedFiles = null,
		int fallbackIndex = 0)
	{
		var selection = new HashSet<string>(
			selectedFiles ?? SelectedFiles(),
			StringComparer.OrdinalIgnoreCase);

		ClearPreview();
		_loading = true;
		_listView.BeginUpdate();

		try
		{
			_listView.Items.Clear();

			_files = Directory.GetFiles(_folder, "*.png")
				.OrderBy(f => f)
				.ToList();

			foreach (string file in _files)
			{
				string name = Path.GetFileNameWithoutExtension(file);

				var item = new ListViewItem(
					ExtractCounter(name) ?? "");

				item.SubItems.Add(ExtractSheetName(name) ?? "");
				item.SubItems.Add(ExtractDescription(name));
				item.Tag = file;

				_listView.Items.Add(item);
			}

			for (int i = 0; i < _files.Count; i++)
			{
				if (selection.Contains(_files[i]))
				{
					_listView.Items[i].Checked = true;
					_listView.Items[i].Selected = true;
				}
			}

			if (_listView.SelectedIndices.Count == 0 &&
				_files.Count > 0)
			{
				int index = Math.Clamp(
					fallbackIndex,
					0,
					_files.Count - 1);

				_listView.Items[index].Selected = true;
			}

			if (_listView.SelectedItems.Count > 0)
			{
				_listView.SelectedItems[0].Focused = true;
				_listView.SelectedItems[0].EnsureVisible();
			}
		}
		finally
		{
			_listView.EndUpdate();
			_loading = false;
		}

		OnSelectionChanged(this, EventArgs.Empty);
	}

	private void ClearPreview()
	{
		Image oldImage = _preview.Image;
		_preview.Image = null;
		oldImage?.Dispose();
	}

	private void OnSelectionChanged(object sender, EventArgs e)
	{
		if (_loading)
			return;

		ClearPreview();

		var indices = SelectedIndices();
		var selected = new HashSet<int>(indices);

		_deleteBtn.Enabled = indices.Count > 0;

		_moveUpBtn.Enabled = indices.Any(
			i => i > 0 && !selected.Contains(i - 1));

		_moveDownBtn.Enabled = indices.Any(
			i => i < _files.Count - 1 &&
				 !selected.Contains(i + 1));

		foreach (Button button in _singleSelectionButtons)
			button.Enabled = indices.Count == 1;

		if (indices.Count == 0)
			return;

		string file = _files[indices[0]];

		try
		{
			// Clone the image so the preview does not retain a file lock.
			using var stream = new FileStream(
				file,
				FileMode.Open,
				FileAccess.Read);

			using var image = Image.FromStream(stream);
			_preview.Image = new Bitmap(image);
		}
		catch (Exception ex) when (
			ex is IOException ||
			ex is UnauthorizedAccessException ||
			ex is ArgumentException ||
			ex is OutOfMemoryException)
		{
			MessageBox.Show(
				this,
				$"Cannot preview:\n{Path.GetFileName(file)}\n\n{ex.Message}",
				"Preview Error",
				MessageBoxButtons.OK,
				MessageBoxIcon.Warning);
		}
	}

	private void OnListKeyDown(object sender, KeyEventArgs e)
	{
		if (e.Control &&
			(e.KeyCode == Keys.A || e.KeyCode == Keys.D))
		{
			bool checkAll = e.KeyCode == Keys.A;

			_loading = true;
			_listView.BeginUpdate();

			try
			{
				foreach (ListViewItem item in _listView.Items)
				{
					item.Checked = checkAll;
					item.Selected = checkAll;
				}
			}
			finally
			{
				_listView.EndUpdate();
				_loading = false;
			}

			OnSelectionChanged(this, EventArgs.Empty);
			e.SuppressKeyPress = true;
		}
		else if (e.KeyCode == Keys.Delete)
		{
			OnDelete(sender, EventArgs.Empty);
			e.SuppressKeyPress = true;
		}
	}

	private void MoveSelected(int direction)
	{
		var indices = SelectedIndices();

		if (indices.Count == 0)
			return;

		var orderedFiles = _files.ToList();
		var selected = new bool[orderedFiles.Count];

		foreach (int index in indices)
			selected[index] = true;

		bool moved = false;

		if (direction < 0)
		{
			for (int i = 1; i < orderedFiles.Count; i++)
			{
				if (!selected[i] || selected[i - 1])
					continue;

				(orderedFiles[i - 1], orderedFiles[i]) =
					(orderedFiles[i], orderedFiles[i - 1]);

				selected[i - 1] = true;
				selected[i] = false;
				moved = true;
			}
		}
		else
		{
			for (int i = orderedFiles.Count - 2; i >= 0; i--)
			{
				if (!selected[i] || selected[i + 1])
					continue;

				(orderedFiles[i], orderedFiles[i + 1]) =
					(orderedFiles[i + 1], orderedFiles[i]);

				selected[i] = false;
				selected[i + 1] = true;
				moved = true;
			}
		}

		if (moved)
			PersistOrder(orderedFiles, SelectedFiles());
	}

	private bool PersistOrder(
		List<string> orderedFiles,
		List<string> selectedFiles)
	{
		var counters = orderedFiles
			.Select(f => ExtractCounter(Path.GetFileName(f)))
			.ToList();

		if (counters.Any(c => c == null))
		{
			MessageBox.Show(
				this,
				"Cannot reorder or renumber because at least one PNG " +
				"does not have a numeric counter prefix.\n\n" +
				"Expected filename: 000_[TC1]_Description_12-30-45.png",
				"Invalid Filename",
				MessageBoxButtons.OK,
				MessageBoxIcon.Warning);

			return false;
		}

		// Equal-width counters keep filename sorting correct beyond 999.
		int width = Math.Max(
			3,
			Math.Max(
				(orderedFiles.Count - 1).ToString().Length,
				counters.Max(c => c.Length)));

		var renames = new List<(string Source, string Destination)>();

		for (int i = 0; i < orderedFiles.Count; i++)
		{
			string fileName = Path.GetFileName(orderedFiles[i]);

			string newName =
				i.ToString("D" + width) +
				fileName.Substring(counters[i].Length);

			renames.Add((
				orderedFiles[i],
				Path.Combine(_folder, newName)));
		}

		return ApplyRenames(renames, selectedFiles);
	}

	private sealed class RenameOperation
	{
		public string Source { get; }
		public string Destination { get; }
		public string Temporary { get; }
		public string Current { get; set; }

		public RenameOperation(string source, string destination)
		{
			Source = source;
			Destination = destination;

			Temporary = Path.Combine(
				Path.GetDirectoryName(source),
				"_REORDER_" + Guid.NewGuid().ToString("N") + ".tmp");

			Current = source;
		}
	}

	private bool ApplyRenames(
		List<(string Source, string Destination)> renames,
		List<string> selectedFiles)
	{
		var comparer = StringComparer.OrdinalIgnoreCase;

		var sourcePaths = new HashSet<string>(
			renames.Select(r => r.Source),
			comparer);

		var destinationPaths = new HashSet<string>(comparer);

		foreach (var rename in renames)
		{
			if (!destinationPaths.Add(rename.Destination) ||
				Directory.Exists(rename.Destination) ||
				(File.Exists(rename.Destination) &&
				 !sourcePaths.Contains(rename.Destination)))
			{
				MessageBox.Show(
					this,
					"A destination name is already in use:\n" +
					Path.GetFileName(rename.Destination),
					"Rename Conflict",
					MessageBoxButtons.OK,
					MessageBoxIcon.Warning);

				return false;
			}
		}

		var operations = renames
			.Where(r => !comparer.Equals(r.Source, r.Destination))
			.Select(r => new RenameOperation(r.Source, r.Destination))
			.ToList();

		var selectionMap = renames.ToDictionary(
			r => r.Source,
			r => r.Destination,
			comparer);

		var newSelection = selectedFiles
			.Select(f => selectionMap.TryGetValue(
				f,
				out string destination)
					? destination
					: f)
			.ToList();

		ClearPreview();

		try
		{
			// Stage every source before assigning final names to avoid collisions.
			foreach (var operation in operations)
			{
				File.Move(operation.Source, operation.Temporary);
				operation.Current = operation.Temporary;
			}

			foreach (var operation in operations)
			{
				File.Move(operation.Temporary, operation.Destination);
				operation.Current = operation.Destination;
			}
		}
		catch (Exception ex) when (
			ex is IOException ||
			ex is UnauthorizedAccessException)
		{
			var recoveryErrors = new List<string>();

			// Vacate final names before restoring original names.
			foreach (var operation in operations)
			{
				if (comparer.Equals(operation.Current, operation.Source) ||
					comparer.Equals(operation.Current, operation.Temporary))
				{
					continue;
				}

				try
				{
					File.Move(operation.Current, operation.Temporary);
					operation.Current = operation.Temporary;
				}
				catch (Exception recoveryEx) when (
					recoveryEx is IOException ||
					recoveryEx is UnauthorizedAccessException)
				{
					recoveryErrors.Add(recoveryEx.Message);
				}
			}

			foreach (var operation in operations)
			{
				if (comparer.Equals(operation.Current, operation.Source))
					continue;

				try
				{
					File.Move(operation.Current, operation.Source);
					operation.Current = operation.Source;
				}
				catch (Exception recoveryEx) when (
					recoveryEx is IOException ||
					recoveryEx is UnauthorizedAccessException)
				{
					recoveryErrors.Add(recoveryEx.Message);
				}
			}

			string message =
				$"Could not update filenames:\n{ex.Message}";

			if (recoveryErrors.Count == 0)
			{
				message += "\n\nOriginal filenames were restored.";
			}
			else
			{
				message +=
					"\n\nSome files could not be restored. " +
					"Do not delete the temporary files.\n\n" +
					string.Join(
						"\n",
						operations
							.Where(o => !comparer.Equals(
								o.Current,
								o.Source))
							.Select(o =>
								$"{Path.GetFileName(o.Current)} -> " +
								Path.GetFileName(o.Source))) +
					"\n\nRecovery errors:\n" +
					string.Join("\n", recoveryErrors);
			}

			MessageBox.Show(
				this,
				message,
				"File Update Error",
				MessageBoxButtons.OK,
				MessageBoxIcon.Error);

			LoadFiles(selectedFiles);
			return false;
		}

		LoadFiles(newSelection);
		return true;
	}

	private void OnRenumber(object sender, EventArgs e)
	{
		if (_files.Count == 0)
			return;

		var confirm = MessageBox.Show(
			this,
			$"Renumber all {_files.Count} screenshots sequentially " +
			"(000, 001, 002...)?\n\nThis uses the current list order.",
			"Renumber All",
			MessageBoxButtons.YesNo,
			MessageBoxIcon.Question);

		if (confirm != DialogResult.Yes)
			return;

		int count = _files.Count;

		if (PersistOrder(_files.ToList(), SelectedFiles()))
		{
			MessageBox.Show(
				this,
				$"Renumbered {count} screenshots.",
				"Done",
				MessageBoxButtons.OK,
				MessageBoxIcon.Information);
		}
	}

	private void OnDelete(object sender, EventArgs e)
	{
		var files = SelectedFiles();

		if (files.Count == 0)
			return;

		string names = string.Join(
			"\n",
			files.Take(10).Select(f => Path.GetFileName(f)));

		if (files.Count > 10)
			names += $"\n...and {files.Count - 10} more.";

		var confirm = MessageBox.Show(
			this,
			$"Permanently delete {files.Count} selected screenshot(s)?" +
			$"\n\n{names}\n\nThis cannot be undone.",
			"Confirm Delete",
			MessageBoxButtons.YesNo,
			MessageBoxIcon.Warning);

		if (confirm == DialogResult.Yes)
			DeleteFiles(files);
	}

	private void DeleteFiles(List<string> files)
	{
		var indices = SelectedIndices();
		int fallbackIndex = indices.Count > 0 ? indices[0] : 0;

		var failures = new List<string>();
		ClearPreview();

		foreach (string file in files)
		{
			try
			{
				File.Delete(file);
			}
			catch (Exception ex) when (
				ex is IOException ||
				ex is UnauthorizedAccessException)
			{
				failures.Add(
					$"{Path.GetFileName(file)}: {ex.Message}");
			}
		}

		LoadFiles(files, fallbackIndex);

		if (failures.Count > 0)
		{
			MessageBox.Show(
				this,
				"These screenshots could not be deleted:\n\n" +
				string.Join("\n", failures),
				"Delete Error",
				MessageBoxButtons.OK,
				MessageBoxIcon.Warning);
		}
	}

	private void OnDeleteAllInSheet(object sender, EventArgs e)
	{
		if (SelectedIndices().Count != 1)
			return;

		string sheetName = ExtractSheetName(
			Path.GetFileNameWithoutExtension(SelectedFiles()[0]));

		if (sheetName == null)
			return;

		var files = _files
			.Where(f => string.Equals(
				ExtractSheetName(Path.GetFileNameWithoutExtension(f)),
				sheetName,
				StringComparison.OrdinalIgnoreCase))
			.ToList();

		var confirm = MessageBox.Show(
			this,
			$"Delete all {files.Count} screenshots in [{sheetName}]?" +
			"\n\nThis cannot be undone.",
			"Confirm Delete All",
			MessageBoxButtons.YesNo,
			MessageBoxIcon.Warning);

		if (confirm == DialogResult.Yes)
			DeleteFiles(files);
	}

	private void OnRenameSheet(object sender, EventArgs e)
	{
		if (SelectedIndices().Count != 1)
			return;

		string selectedFile = SelectedFiles()[0];

		string currentSheet = ExtractSheetName(
			Path.GetFileNameWithoutExtension(selectedFile));

		if (currentSheet == null)
			return;

		using var dialog = new RenameSheetDialog(currentSheet);

		if (dialog.ShowDialog(this) != DialogResult.OK)
			return;

		string newSheet = CleanFileName(dialog.NewName);

		if (string.IsNullOrWhiteSpace(newSheet))
		{
			MessageBox.Show(
				this,
				"Enter a valid sheet name.",
				"Invalid Name",
				MessageBoxButtons.OK,
				MessageBoxIcon.Warning);

			return;
		}

		if (newSheet.Contains('[') || newSheet.Contains(']'))
		{
			MessageBox.Show(
				this,
				"Sheet names cannot contain [ or ].",
				"Invalid Name",
				MessageBoxButtons.OK,
				MessageBoxIcon.Warning);

			return;
		}

		if (string.Equals(
			newSheet,
			currentSheet,
			StringComparison.OrdinalIgnoreCase))
		{
			return;
		}

		var renames = new List<(string Source, string Destination)>();

		foreach (string file in _files)
		{
			string name = Path.GetFileName(file);

			if (!string.Equals(
				ExtractSheetName(name),
				currentSheet,
				StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}

			int start = name.IndexOf('[');
			int end = name.IndexOf(']');

			string newName =
				name.Substring(0, start + 1) +
				newSheet +
				name.Substring(end);

			renames.Add((file, Path.Combine(_folder, newName)));
		}

		if (ApplyRenames(renames, new List<string> { selectedFile }))
		{
			MessageBox.Show(
				this,
				$"Renamed [{currentSheet}] to [{newSheet}].\n\n" +
				$"{renames.Count} file(s) updated.",
				"Renamed",
				MessageBoxButtons.OK,
				MessageBoxIcon.Information);
		}
	}

	private void OnEditDescription(object sender, EventArgs e)
	{
		if (SelectedIndices().Count != 1)
			return;

		string file = SelectedFiles()[0];
		string fileName = Path.GetFileNameWithoutExtension(file);
		string currentDesc = ExtractDescription(fileName);
		string prefix = ExtractPrefix(fileName);

		if (prefix == null)
			return;

		using var dialog = new EditDescriptionDialog(currentDesc);

		if (dialog.ShowDialog(this) != DialogResult.OK)
			return;

		string newDesc = CleanFileName(dialog.NewDescription);

		if (string.IsNullOrWhiteSpace(newDesc))
		{
			MessageBox.Show(
				this,
				"Enter a valid description.",
				"Invalid Description",
				MessageBoxButtons.OK,
				MessageBoxIcon.Warning);

			return;
		}

		if (newDesc == currentDesc)
			return;

		string newName =
			$"{prefix}_{newDesc}_{ExtractTimestamp(fileName)}.png";

		var renames = new List<(string Source, string Destination)>
		{
			(file, Path.Combine(_folder, newName))
		};

		if (ApplyRenames(renames, new List<string> { file }))
		{
			MessageBox.Show(
				this,
				$"Description updated to:\n{newDesc}",
				"Updated",
				MessageBoxButtons.OK,
				MessageBoxIcon.Information);
		}
	}

	private void OnRetake(object sender, EventArgs e)
	{
		if (SelectedIndices().Count != 1)
			return;

		string file = SelectedFiles()[0];

		var confirm = MessageBox.Show(
			this,
			$"Retake screenshot for:\n{Path.GetFileName(file)}\n\n" +
			"This will close the manager.\n" +
			"Use F8 (Snip/Window) or F9 (Delayed) on the toolbar " +
			"to capture the replacement.",
			"Retake Screenshot",
			MessageBoxButtons.OKCancel,
			MessageBoxIcon.Information);

		if (confirm != DialogResult.OK)
			return;

		ClearPreview();
		RetakeFilePath = file;
		DialogResult = DialogResult.Retry;
		Close();
	}

	private static string CleanFileName(string name)
	{
		return string.Join(
			"-",
			name.Split(
				Path.GetInvalidFileNameChars(),
				StringSplitOptions.RemoveEmptyEntries)).Trim();
	}

	private static string ExtractCounter(string fileName)
	{
		int underscore = fileName.IndexOf('_');

		if (underscore <= 0)
			return null;

		string counter = fileName.Substring(0, underscore);

		return counter.All(c => c >= '0' && c <= '9')
			? counter
			: null;
	}

	private static string ExtractSheetName(string fileName)
	{
		int start = fileName.IndexOf('[');
		int end = fileName.IndexOf(']');

		return start >= 0 && end > start
			? fileName.Substring(start + 1, end - start - 1)
			: null;
	}

	private static string ExtractDescription(string fileName)
	{
		int closeBracket = fileName.IndexOf(']');

		if (closeBracket < 0)
			return fileName;

		string remainder = fileName.Substring(closeBracket + 1);

		if (remainder.StartsWith("_"))
			remainder = remainder.Substring(1);

		int lastUnderscore = remainder.LastIndexOf('_');

		return lastUnderscore > 0
			? remainder.Substring(0, lastUnderscore)
			: remainder;
	}

	private static string ExtractTimestamp(string fileName)
	{
		int underscore = fileName.LastIndexOf('_');

		return underscore >= 0
			? fileName.Substring(underscore + 1)
			: DateTime.Now.ToString("HH-mm-ss");
	}

	private static string ExtractPrefix(string fileName)
	{
		int end = fileName.IndexOf(']');

		return end >= 0
			? fileName.Substring(0, end + 1)
			: null;
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			ClearPreview();
			_toolTip.Dispose();
		}

		base.Dispose(disposing);
	}
}

public class RenameSheetDialog : Form
{
	private readonly TextBox _input;

	public string NewName { get; private set; } = "";

	public RenameSheetDialog(string currentName)
	{
		Text = "Rename Sheet";
		Width = 350;
		Height = 160;
		StartPosition = FormStartPosition.CenterParent;
		FormBorderStyle = FormBorderStyle.FixedDialog;
		MaximizeBox = false;
		MinimizeBox = false;

		Controls.Add(new Label
		{
			Left = 20,
			Top = 20,
			Width = 280,
			Text = $"Current name: [{currentName}]"
		});

		Controls.Add(new Label
		{
			Left = 20,
			Top = 50,
			Width = 80,
			Text = "New name:"
		});

		_input = new TextBox
		{
			Left = 100,
			Top = 48,
			Width = 200,
			Text = currentName
		};
		_input.SelectAll();
		Controls.Add(_input);

		var okBtn = new Button
		{
			Left = 140,
			Top = 85,
			Width = 80,
			Text = "Rename",
			DialogResult = DialogResult.OK
		};
		okBtn.Click += (s, e) => NewName = _input.Text.Trim();
		Controls.Add(okBtn);

		var cancelBtn = new Button
		{
			Left = 225,
			Top = 85,
			Width = 70,
			Text = "Cancel",
			DialogResult = DialogResult.Cancel
		};
		Controls.Add(cancelBtn);

		AcceptButton = okBtn;
		CancelButton = cancelBtn;
	}
}

public class EditDescriptionDialog : Form
{
	private readonly TextBox _input;

	public string NewDescription { get; private set; } = "";

	public EditDescriptionDialog(string currentDesc)
	{
		Text = "Edit Step Description";
		Width = 400;
		Height = 160;
		StartPosition = FormStartPosition.CenterParent;
		FormBorderStyle = FormBorderStyle.FixedDialog;
		MaximizeBox = false;
		MinimizeBox = false;

		Controls.Add(new Label
		{
			Left = 20,
			Top = 20,
			Width = 340,
			Text = $"Current: {currentDesc}"
		});

		Controls.Add(new Label
		{
			Left = 20,
			Top = 50,
			Width = 80,
			Text = "New:"
		});

		_input = new TextBox
		{
			Left = 100,
			Top = 48,
			Width = 260,
			Text = currentDesc
		};
		_input.SelectAll();
		Controls.Add(_input);

		var okBtn = new Button
		{
			Left = 200,
			Top = 85,
			Width = 80,
			Text = "Save",
			DialogResult = DialogResult.OK
		};
		okBtn.Click += (s, e) =>
			NewDescription = _input.Text.Trim();
		Controls.Add(okBtn);

		var cancelBtn = new Button
		{
			Left = 285,
			Top = 85,
			Width = 70,
			Text = "Cancel",
			DialogResult = DialogResult.Cancel
		};
		Controls.Add(cancelBtn);

		AcceptButton = okBtn;
		CancelButton = cancelBtn;
	}
}