using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;

namespace boxbox;

public partial class Form1 : Form
{
    private ArchiveEngine archiveEngine = new();
    private readonly SecureBoxService secureBoxService = new();
    private readonly ImageList toolbarImages = new() { ImageSize = new Size(32, 32), ColorDepth = ColorDepth.Depth32Bit };
    private readonly ListView archiveList = new();
    private readonly Label titleLabel = new();
    private readonly Label subtitleLabel = new();
    private readonly Label statusLabel = new();
    private readonly Label engineLabel = new();
    private readonly TextBox archivePathBox = new();
    private readonly Button browseButton = new();
    private readonly ToolStrip toolbar = new();
    private readonly string[]? startupArgs;
    private string? currentArchive;
    private string? archivePassword;

    public Form1(string[]? args = null)
    {
        startupArgs = args;
        LanguageSettingsService.ApplySavedLanguage();
        InitializeComponent();
        BuildGeneratedImages();
        BuildInterface();
        AllowDrop = true;
        DragEnter += OnDragEnter;
        DragDrop += OnDragDrop;
        Shown += (_, _) => HandleStartupArgs(startupArgs);
    }

    private void BuildGeneratedImages()
    {
        toolbarImages.Images.Add("new", GeneratedImages.BoxIcon(Color.FromArgb(255, 184, 77), "+"));
        toolbarImages.Images.Add("open", GeneratedImages.BoxIcon(Color.FromArgb(88, 166, 255), "O"));
        toolbarImages.Images.Add("extract", GeneratedImages.BoxIcon(Color.FromArgb(105, 211, 134), "↓"));
        toolbarImages.Images.Add("add", GeneratedImages.BoxIcon(Color.FromArgb(255, 137, 96), "+"));
        toolbarImages.Images.Add("delete", GeneratedImages.BoxIcon(Color.FromArgb(236, 95, 103), "×"));
        toolbarImages.Images.Add("test", GeneratedImages.BoxIcon(Color.FromArgb(152, 121, 255), "✓"));
        toolbarImages.Images.Add("settings", GeneratedImages.BoxIcon(Color.FromArgb(142, 153, 166), "⚙"));
        toolbarImages.Images.Add("key", GeneratedImages.BoxIcon(Color.FromArgb(252, 201, 88), "🔑"));
        toolbarImages.Images.Add("lock", GeneratedImages.BoxIcon(Color.FromArgb(82, 187, 160), "L"));
        toolbarImages.Images.Add("codec", GeneratedImages.BoxIcon(Color.FromArgb(92, 147, 255), "C"));
        toolbarImages.Images.Add("mode", GeneratedImages.BoxIcon(Color.FromArgb(178, 122, 255), "M"));
        toolbarImages.Images.Add("box", GeneratedImages.BoxIcon(Color.FromArgb(255, 184, 77), "B"));
        Icon = Icon.FromHandle(((Bitmap)toolbarImages.Images["box"]!).GetHicon());
    }

    private void BuildInterface()
    {
        BackColor = Color.FromArgb(246, 248, 251);
        Font = new Font("Segoe UI", 10F);
        MainMenuStrip = BuildMenu();
        Controls.Add(MainMenuStrip);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 6,
            Padding = new Padding(0, MainMenuStrip.Height, 0, 0),
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 88));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 66));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        Controls.Add(root);

        root.Controls.Add(BuildHeader(), 0, 0);
        root.Controls.Add(BuildToolbar(), 0, 1);
        root.Controls.Add(BuildPathPanel(), 0, 2);
        root.Controls.Add(BuildArchiveInfoBar(), 0, 3);
        root.Controls.Add(BuildContentPanel(), 0, 4);
        root.Controls.Add(BuildStatusPanel(), 0, 5);

        UpdateEngineStatus();
        SetStatus(T("StatusReady"));
    }

    private MenuStrip BuildMenu()
    {
        var menu = new MenuStrip
        {
            BackColor = Color.White,
            Font = new Font("Segoe UI", 9.5F),
            GripStyle = ToolStripGripStyle.Hidden
        };

        var fileMenu = new ToolStripMenuItem(T("MenuFile"));
        fileMenu.DropDownItems.Add(MakeMenuItem(T("NewArchive"), async () => await CreateArchiveAsync()));
        fileMenu.DropDownItems.Add(MakeMenuItem(T("FolderArchive"), async () => await CreateFolderArchiveAsync()));
        fileMenu.DropDownItems.Add(MakeMenuItem(T("OpenArchive"), OpenArchive));
        fileMenu.DropDownItems.Add(new ToolStripSeparator());
        fileMenu.DropDownItems.Add(MakeMenuItem(T("Exit"), Close));

        var workMenu = new ToolStripMenuItem(T("MenuWork"));
        workMenu.DropDownItems.Add(MakeMenuItem(T("Extract"), async () => await ExtractArchiveAsync()));
        workMenu.DropDownItems.Add(MakeMenuItem(T("AddFiles"), async () => await AddFilesAsync()));
        workMenu.DropDownItems.Add(MakeMenuItem(T("RefreshList"), RefreshArchiveList));
        workMenu.DropDownItems.Add(MakeMenuItem(T("DeleteFromList"), DeleteSelectedRows));

        var passwordMenu = new ToolStripMenuItem(T("MenuPassword"));
        passwordMenu.DropDownItems.Add(MakeMenuItem(T("PasswordInput"), SetArchivePassword));
        passwordMenu.DropDownItems.Add(MakeMenuItem(T("PasswordCheck"), async () => await VerifyArchivePasswordAsync()));
        passwordMenu.DropDownItems.Add(MakeMenuItem(T("PasswordClear"), ClearArchivePassword));
        passwordMenu.DropDownItems.Add(new ToolStripSeparator());
        passwordMenu.DropDownItems.Add(MakeMenuItem(T("MakeDoubleLock"), async () => await LockCurrentArchiveAsync()));
        passwordMenu.DropDownItems.Add(MakeMenuItem(T("UnlockDoubleLock"), async () => await UnlockSecureArchiveAsync()));
        passwordMenu.DropDownItems.Add(new ToolStripSeparator());
        passwordMenu.DropDownItems.Add(MakeMenuItem(T("PasswordHelp"), ShowPasswordHelp));

        var viewMenu = new ToolStripMenuItem(T("MenuView"));
        viewMenu.DropDownItems.Add(MakeMenuItem(T("SupportedFormats"), ShowSupportedFormats));
        viewMenu.DropDownItems.Add(MakeMenuItem(T("EngineStatus"), () => MessageBox.Show(this, archiveEngine.EngineStatus, T("EngineTitle"), MessageBoxButtons.OK, MessageBoxIcon.Information)));

        var codecMenu = new ToolStripMenuItem(T("MenuCodec"));
        codecMenu.DropDownItems.Add(MakeMenuItem(T("CompressionCodecManage"), ShowCodecManager));
        codecMenu.DropDownItems.Add(MakeMenuItem(T("RescanCodecs"), RefreshArchiveEngine));

        var runModeMenu = new ToolStripMenuItem(T("MenuRunMode"));
        runModeMenu.DropDownItems.Add(MakeMenuItem(T("RunModeSettings"), ShowRunModeManager));
        runModeMenu.DropDownItems.Add(MakeMenuItem(T("CurrentMode"), ShowRunModeStatus));

        var settingsMenu = new ToolStripMenuItem(T("MenuSettings"));
        settingsMenu.DropDownItems.Add(MakeMenuItem(T("LanguageSettings"), ShowLanguageSettings));

        menu.Items.Add(fileMenu);
        menu.Items.Add(workMenu);
        menu.Items.Add(passwordMenu);
        menu.Items.Add(codecMenu);
        menu.Items.Add(runModeMenu);
        menu.Items.Add(settingsMenu);
        menu.Items.Add(viewMenu);
        return menu;
    }

    private static string T(string key)
    {
        return LanguageSettingsService.Text(key);
    }

    private static ToolStripMenuItem MakeMenuItem(string text, Action action)
    {
        var item = new ToolStripMenuItem(text);
        item.Click += (_, _) => action();
        return item;
    }

    private static ToolStripMenuItem MakeMenuItem(string text, Func<Task> action)
    {
        var item = new ToolStripMenuItem(text);
        item.Click += async (_, _) => await action();
        return item;
    }

    private Control BuildHeader()
    {
        var header = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(35, 43, 55), Padding = new Padding(24, 12, 24, 10) };
        var icon = new PictureBox
        {
            Image = toolbarImages.Images["box"],
            SizeMode = PictureBoxSizeMode.CenterImage,
            Location = new Point(24, 18),
            Size = new Size(52, 52),
            BackColor = Color.Transparent
        };
        titleLabel.Text = "boxbox";
        titleLabel.ForeColor = Color.White;
        titleLabel.Font = new Font("Segoe UI Semibold", 21F, FontStyle.Bold);
        titleLabel.Location = new Point(86, 12);
        titleLabel.Size = new Size(340, 38);

        subtitleLabel.Text = T("Subtitle");
        subtitleLabel.ForeColor = Color.FromArgb(204, 213, 224);
        subtitleLabel.Location = new Point(88, 52);
        subtitleLabel.Size = new Size(540, 24);

        engineLabel.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        engineLabel.ForeColor = Color.FromArgb(255, 214, 128);
        engineLabel.TextAlign = ContentAlignment.MiddleRight;
        engineLabel.Location = new Point(750, 29);
        engineLabel.Size = new Size(390, 28);

        header.Controls.Add(icon);
        header.Controls.Add(titleLabel);
        header.Controls.Add(subtitleLabel);
        header.Controls.Add(engineLabel);
        header.Resize += (_, _) => engineLabel.Left = header.Width - engineLabel.Width - 24;
        return header;
    }

    private Control BuildToolbar()
    {
        toolbar.Items.Clear();
        toolbar.Dock = DockStyle.Fill;
        toolbar.BackColor = Color.White;
        toolbar.GripStyle = ToolStripGripStyle.Hidden;
        toolbar.ImageScalingSize = new Size(32, 32);
        toolbar.Padding = new Padding(16, 7, 16, 7);
        toolbar.Items.Add(MakeToolButton(T("NewArchive"), "new", async () => await CreateArchiveAsync()));
        toolbar.Items.Add(MakeToolButton(T("FolderArchive"), "new", async () => await CreateFolderArchiveAsync()));
        toolbar.Items.Add(MakeToolButton(T("Open"), "open", OpenArchive));
        toolbar.Items.Add(MakeToolButton(T("Extract"), "extract", async () => await ExtractArchiveAsync()));
        toolbar.Items.Add(MakeToolButton(T("AddFiles"), "add", async () => await AddFilesAsync()));
        toolbar.Items.Add(MakeToolButton(T("PasswordShort"), "key", SetArchivePassword));
        toolbar.Items.Add(MakeToolButton(T("PasswordCheck"), "test", async () => await VerifyArchivePasswordAsync()));
        toolbar.Items.Add(MakeToolButton(T("DoubleLockShort"), "lock", async () => await LockCurrentArchiveAsync()));
        toolbar.Items.Add(MakeToolButton(T("UnlockShort"), "lock", async () => await UnlockSecureArchiveAsync()));
        toolbar.Items.Add(new ToolStripSeparator());
        toolbar.Items.Add(MakeToolButton(T("Refresh"), "test", RefreshArchiveList));
        toolbar.Items.Add(MakeToolButton(T("Delete"), "delete", DeleteSelectedRows));
        toolbar.Items.Add(MakeToolButton(T("MenuCodec"), "codec", ShowCodecManager));
        toolbar.Items.Add(MakeToolButton(T("RunModeShort"), "mode", ShowRunModeManager));
        toolbar.Items.Add(MakeToolButton(T("SupportedFormats"), "settings", ShowSupportedFormats));
        return toolbar;
    }

    private ToolStripButton MakeToolButton(string text, string key, Action action)
    {
        var button = new ToolStripButton(text, toolbarImages.Images[key]);
        button.DisplayStyle = ToolStripItemDisplayStyle.ImageAndText;
        button.TextImageRelation = TextImageRelation.ImageAboveText;
        button.AutoSize = false;
        button.Size = new Size(92, 52);
        button.Click += (_, _) => RunGuarded(action);
        return button;
    }

    private ToolStripButton MakeToolButton(string text, string key, Func<Task> action)
    {
        var button = new ToolStripButton(text, toolbarImages.Images[key]);
        button.DisplayStyle = ToolStripItemDisplayStyle.ImageAndText;
        button.TextImageRelation = TextImageRelation.ImageAboveText;
        button.AutoSize = false;
        button.Size = new Size(92, 52);
        button.Click += async (_, _) => await RunGuardedAsync(action);
        return button;
    }

    private Control BuildPathPanel()
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(235, 240, 247), Padding = new Padding(20, 9, 20, 8) };
        var label = new Label
        {
            Text = T("ArchiveFile"),
            ForeColor = Color.FromArgb(70, 79, 92),
            Location = new Point(24, 16),
            Size = new Size(78, 24)
        };
        archivePathBox.Location = new Point(106, 12);
        archivePathBox.Size = new Size(850, 27);
        archivePathBox.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
        archivePathBox.PlaceholderText = T("ArchivePlaceholder");
        browseButton.Text = T("Browse");
        browseButton.Location = new Point(970, 10);
        browseButton.Size = new Size(84, 30);
        browseButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        browseButton.Click += (_, _) => RunGuarded(OpenArchive);
        panel.Controls.Add(label);
        panel.Controls.Add(archivePathBox);
        panel.Controls.Add(browseButton);
        panel.Resize += (_, _) =>
        {
            archivePathBox.Width = panel.Width - 226;
            browseButton.Left = panel.Width - 106;
        };
        return panel;
    }

    private static Control BuildArchiveInfoBar()
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(250, 252, 255) };
        var label = new Label
        {
            Dock = DockStyle.Fill,
            Text = T("FileList"),
            ForeColor = Color.FromArgb(33, 40, 50),
            Font = new Font("Segoe UI Semibold", 11F, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(24, 0, 24, 0)
        };
        panel.Controls.Add(label);
        return panel;
    }

    private Control BuildContentPanel()
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(12) };
        archiveList.Dock = DockStyle.Fill;
        archiveList.View = View.Details;
        archiveList.FullRowSelect = true;
        archiveList.GridLines = true;
        archiveList.SmallImageList = toolbarImages;
        archiveList.Columns.Clear();
        archiveList.Columns.Add(T("Name"), 290);
        archiveList.Columns.Add(T("Size"), 110, HorizontalAlignment.Right);
        archiveList.Columns.Add(T("CompressedSize"), 120, HorizontalAlignment.Right);
        archiveList.Columns.Add(T("ModifiedDate"), 170);
        archiveList.Columns.Add(T("Path"), 430);
        panel.Controls.Add(archiveList);
        return panel;
    }

    private Control BuildStatusPanel()
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(35, 43, 55) };
        statusLabel.Dock = DockStyle.Fill;
        statusLabel.ForeColor = Color.FromArgb(218, 225, 235);
        statusLabel.TextAlign = ContentAlignment.MiddleLeft;
        statusLabel.Padding = new Padding(18, 0, 18, 0);
        panel.Controls.Add(statusLabel);
        return panel;
    }

    private async Task CreateArchiveAsync()
    {
        await ShowCompressionSetupAsync([]);
    }

    private async Task CreateFolderArchiveAsync()
    {
        using var folderDialog = new FolderBrowserDialog
        {
            Description = T("SelectFolderDescription"),
            UseDescriptionForTitle = true
        };
        if (folderDialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        await ShowCompressionSetupAsync([folderDialog.SelectedPath]);
    }

    private async Task ShowCompressionSetupAsync(IReadOnlyList<string> initialPaths)
    {
        using var setupDialog = new CompressionSetupDialog(initialPaths, archivePassword);
        if (setupDialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        var result = setupDialog.Result;
        archivePassword = result.Password;
        await RunWithProgressAsync(T("Compressing"), progress => archiveEngine.Create(result.OutputPath, result.InputPaths, result.Password, progress));
        LoadArchive(result.OutputPath);
        SetStatus(string.Format(T("CompressionComplete"), Path.GetFileName(result.OutputPath)));
    }

    private void OpenArchive()
    {
        using var dialog = new OpenFileDialog
        {
            Title = T("OpenArchive"),
            Filter = ArchiveEngine.OpenFilter
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            LoadArchive(dialog.FileName);
        }
    }

    private void LoadArchive(string path)
    {
        currentArchive = path;
        archivePathBox.Text = path;
        RefreshArchiveList();
    }

    private void RefreshArchiveList()
    {
        if (string.IsNullOrWhiteSpace(currentArchive) && File.Exists(archivePathBox.Text))
        {
            currentArchive = archivePathBox.Text;
        }

        if (string.IsNullOrWhiteSpace(currentArchive) || !File.Exists(currentArchive))
        {
            SetStatus(T("NoArchiveOpen"));
            return;
        }

        archiveList.Items.Clear();
        foreach (var entry in archiveEngine.List(currentArchive, archivePassword))
        {
            var item = new ListViewItem(entry.Name) { ImageKey = "box" };
            item.SubItems.Add(FormatBytes(entry.Size));
            item.SubItems.Add(FormatBytes(entry.CompressedSize));
            item.SubItems.Add(entry.Modified?.ToString("yyyy-MM-dd HH:mm") ?? "");
            item.SubItems.Add(entry.Path);
            archiveList.Items.Add(item);
        }

        SetStatus(string.Format(T("ArchiveItemsCount"), Path.GetFileName(currentArchive), archiveList.Items.Count));
    }

    private async Task ExtractArchiveAsync()
    {
        var archive = GetExistingArchive();
        if (archive is null)
        {
            return;
        }

        using var dialog = new FolderBrowserDialog
        {
            Description = T("SelectExtractFolder"),
            UseDescriptionForTitle = true
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        await RunWithProgressAsync(T("Extract"), progress => archiveEngine.Extract(archive, dialog.SelectedPath, archivePassword, progress));
        SetStatus(string.Format(T("ExtractComplete"), dialog.SelectedPath));
    }

    private async Task AddFilesAsync()
    {
        var archive = GetExistingArchive();
        if (archive is null)
        {
            return;
        }

        using var dialog = new OpenFileDialog
        {
            Title = T("SelectFilesToAdd"),
            Multiselect = true,
            Filter = T("AllFilesFilter")
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        await RunWithProgressAsync(T("AddFiles"), progress => archiveEngine.Add(archive, dialog.FileNames, archivePassword, progress));
        RefreshArchiveList();
        SetStatus(string.Format(T("FilesAddedComplete"), dialog.FileNames.Length));
    }

    private void DeleteSelectedRows()
    {
        if (archiveList.SelectedItems.Count == 0)
        {
            SetStatus(T("SelectItemsToDelete"));
            return;
        }

        foreach (ListViewItem item in archiveList.SelectedItems)
        {
            archiveList.Items.Remove(item);
        }
        SetStatus(T("RemovedFromVisibleList"));
    }

    private void ShowSupportedFormats()
    {
        MessageBox.Show(this, T("SupportMessage"), T("SupportedFormatsTitle"), MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void SetArchivePassword()
    {
        using var dialog = new PasswordDialog(archivePassword);
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        archivePassword = dialog.Password;
        SetStatus(string.IsNullOrEmpty(archivePassword) ? T("PasswordEmpty") : T("PasswordSet"));
    }

    private async Task VerifyArchivePasswordAsync()
    {
        var archive = GetExistingArchive();
        if (archive is null)
        {
            return;
        }

        if (string.IsNullOrEmpty(archivePassword))
        {
            SetArchivePassword();
        }

        if (string.IsNullOrEmpty(archivePassword))
        {
            SetStatus(T("NoPasswordToCheck"));
            return;
        }

        var result = await Task.Run(() => archiveEngine.TestPassword(archive, archivePassword));
        MessageBox.Show(
            this,
            result ? T("PasswordCorrect") : T("PasswordIncorrect"),
            T("PasswordCheckTitle"),
            MessageBoxButtons.OK,
            result ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        SetStatus(result ? T("PasswordMatch") : T("PasswordMismatch"));
    }

    private void ClearArchivePassword()
    {
        archivePassword = null;
        SetStatus(T("PasswordCleared"));
    }

    private void ShowPasswordHelp()
    {
        MessageBox.Show(
            this,
            T("PasswordHelpText"),
            T("PasswordHelpTitle"),
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
    }

    private async Task LockCurrentArchiveAsync()
    {
        var archive = GetExistingArchive();
        if (archive is null)
        {
            return;
        }

        using var saveDialog = new SaveFileDialog
        {
            Title = T("SaveDoubleLockFile"),
            Filter = T("BoxboxLockFilter"),
            FileName = Path.GetFileNameWithoutExtension(archive) + ".bbox"
        };
        if (saveDialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        SecureBoxLockResult result = null!;
        await RunWithProgressAsync(T("MakeDoubleLock"), progress =>
        {
            result = secureBoxService.LockArchive(archive, saveDialog.FileName, progress);
        });

        using var keysDialog = new SecureKeysDialog(result);
        keysDialog.ShowDialog(this);
        SetStatus(string.Format(T("DoubleLockComplete"), result.Uuid));
    }

    private async Task UnlockSecureArchiveAsync()
    {
        using var openDialog = new OpenFileDialog
        {
            Title = T("OpenDoubleLockFile"),
            Filter = T("BoxboxLockFilter")
        };
        if (openDialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        using var keyDialog = new PasswordDialog(null) { Text = T("EnterDoubleLockKey") };
        if (keyDialog.ShowDialog(this) != DialogResult.OK || string.IsNullOrWhiteSpace(keyDialog.Password))
        {
            return;
        }

        using var saveDialog = new SaveFileDialog
        {
            Title = T("SaveUnlockedArchive"),
            Filter = T("ArchiveSaveFilter"),
            FileName = Path.GetFileNameWithoutExtension(openDialog.FileName) + ".zip"
        };
        if (saveDialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        await RunWithProgressAsync(T("UnlockDoubleLock"), progress =>
        {
            secureBoxService.UnlockArchive(openDialog.FileName, saveDialog.FileName, keyDialog.Password.Trim(), progress);
        });

        LoadArchive(saveDialog.FileName);
        SetStatus(string.Format(T("DoubleLockUnlockComplete"), Path.GetFileName(saveDialog.FileName)));
    }

    private string? GetExistingArchive()
    {
        var path = currentArchive ?? archivePathBox.Text;
        if (!File.Exists(path))
        {
            MessageBox.Show(this, T("OpenArchiveFirst"), "boxbox", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return null;
        }

        currentArchive = path;
        return path;
    }

    private void UpdateEngineStatus()
    {
        engineLabel.Text = archiveEngine.EngineStatus;
    }

    private void RefreshArchiveEngine()
    {
        archiveEngine = new ArchiveEngine();
        UpdateEngineStatus();
        SetStatus(T("CodecsRescanned"));
    }

    private void ShowCodecManager()
    {
        using var dialog = new CodecManagerDialog();
        dialog.ShowDialog(this);
        RefreshArchiveEngine();
    }

    private void ShowRunModeManager()
    {
        using var dialog = new RunModeManagerDialog();
        dialog.ShowDialog(this);
        SetStatus(T("RunModeChecked"));
    }

    private void ShowRunModeStatus()
    {
        var status = RunModeService.GetStatus();
        MessageBox.Show(this, status, T("RunModeWindowTitle"), MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void ShowLanguageSettings()
    {
        using var dialog = new LanguageSettingsDialog(LanguageSettingsService.GetLanguageCode());
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        LanguageSettingsService.SetLanguageCode(dialog.SelectedLanguage.Code);
        LanguageSettingsService.ApplyLanguage(dialog.SelectedLanguage.Code);
        RebuildInterface();
        SetStatus(string.Format(T("LanguageStatus"), dialog.SelectedLanguage.KoreanName, dialog.SelectedLanguage.NativeName));
        MessageBox.Show(this, T("LanguageSaved"), T("LanguageSettingsTitle"), MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void RebuildInterface()
    {
        var archiveToReload = currentArchive;
        Controls.Clear();
        MainMenuStrip = null;
        toolbar.Items.Clear();
        archiveList.Items.Clear();
        archiveList.Columns.Clear();
        BuildInterface();
        if (!string.IsNullOrWhiteSpace(archiveToReload) && File.Exists(archiveToReload))
        {
            LoadArchive(archiveToReload);
        }
    }

    private void HandleStartupArgs(string[]? args)
    {
        if (args is null || args.Length == 0)
        {
            return;
        }

        var command = args.FirstOrDefault(arg => arg.StartsWith("--", StringComparison.Ordinal)) ?? "--open";
        if (command.Equals("--portable-mode", StringComparison.OrdinalIgnoreCase))
        {
            BeginInvoke(ShowRunModeManager);
            return;
        }

        var paths = args
            .Where(arg => !arg.StartsWith("--", StringComparison.Ordinal))
            .Where(path => File.Exists(path) || Directory.Exists(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (paths.Length == 0)
        {
            return;
        }

        if (command.Equals("--compress", StringComparison.OrdinalIgnoreCase))
        {
            BeginInvoke(async () => await RunGuardedAsync(() => ShowCompressionSetupAsync(paths)));
            return;
        }

        if (command.Equals("--compress-zip", StringComparison.OrdinalIgnoreCase))
        {
            BeginInvoke(async () =>
            {
                await RunGuardedAsync(() => AutoCompressStartupAsync(paths, "zip"));
                Close();
            });
            return;
        }

        if (command.Equals("--compress-7z", StringComparison.OrdinalIgnoreCase))
        {
            BeginInvoke(async () =>
            {
                await RunGuardedAsync(() => AutoCompressStartupAsync(paths, "7z"));
                Close();
            });
            return;
        }

        if (command.Equals("--compress-each", StringComparison.OrdinalIgnoreCase))
        {
            BeginInvoke(async () =>
            {
                await RunGuardedAsync(() => AutoCompressEachStartupAsync(paths));
                Close();
            });
            return;
        }

        var archivePaths = paths.Where(path => File.Exists(path) && ArchiveEngine.LooksLikeArchive(path)).ToArray();
        if (command.Equals("--extract", StringComparison.OrdinalIgnoreCase) && archivePaths.Length > 0)
        {
            BeginInvoke(async () =>
            {
                await RunGuardedAsync(() => ExtractStartupArchivesAsync(archivePaths));
                Close();
            });
            return;
        }

        if (archivePaths.Length > 0)
        {
            RunGuarded(() => LoadArchive(archivePaths[0]));
        }
    }

    private async Task AutoCompressStartupAsync(IReadOnlyList<string> paths, string format)
    {
        var outputPath = BuildGroupArchivePath(paths, format);
        await RunWithProgressAsync(T("Compressing"), progress => archiveEngine.Create(outputPath, paths, archivePassword, progress));
        LoadArchive(outputPath);
        SetStatus(string.Format(T("CompressionComplete"), Path.GetFileName(outputPath)));
    }

    private async Task AutoCompressEachStartupAsync(IReadOnlyList<string> paths)
    {
        await RunWithProgressAsync(T("CompressEach"), progress =>
        {
            for (var index = 0; index < paths.Count; index++)
            {
                var path = paths[index];
                var outputPath = EnsureAvailablePath(Path.Combine(Path.GetDirectoryName(path) ?? Environment.CurrentDirectory, Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) + ".zip"));
                progress.Report(new ArchiveProgress(T("PreparingEachCompression"), Path.GetFileName(path), index, paths.Count, index, paths.Count, index + 1, paths.Count, true));
                archiveEngine.Create(outputPath, [path], archivePassword, progress);
            }
        });
        SetStatus(string.Format(T("EachCompressionComplete"), paths.Count));
    }

    private static string BuildGroupArchivePath(IReadOnlyList<string> paths, string format)
    {
        var first = paths[0];
        var parent = GetCommonParentDirectory(paths);
        var baseName = paths.Count == 1
            ? Path.GetFileName(first.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
            : Path.GetFileName(parent.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        if (string.IsNullOrWhiteSpace(baseName))
        {
            baseName = T("SelectedItems");
        }

        return EnsureAvailablePath(Path.Combine(parent, baseName + "." + format));
    }

    private static string GetCommonParentDirectory(IReadOnlyList<string> paths)
    {
        var parentPaths = paths
            .Select(path => File.Exists(path)
                ? Path.GetDirectoryName(path)
                : Directory.GetParent(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))?.FullName)
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(path => Path.GetFullPath(path!))
            .ToArray();

        if (parentPaths.Length == 0)
        {
            return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        }

        var common = parentPaths[0].TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        foreach (var parent in parentPaths.Skip(1))
        {
            var candidate = parent.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            while (!candidate.StartsWith(common + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
                   !candidate.Equals(common, StringComparison.OrdinalIgnoreCase))
            {
                var next = Path.GetDirectoryName(common);
                if (string.IsNullOrEmpty(next))
                {
                    return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                }
                common = next.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }
        }

        return common;
    }

    private static string EnsureAvailablePath(string path)
    {
        if (!File.Exists(path))
        {
            return path;
        }

        var directory = Path.GetDirectoryName(path) ?? Environment.CurrentDirectory;
        var name = Path.GetFileNameWithoutExtension(path);
        var extension = Path.GetExtension(path);
        for (var index = 2; ; index++)
        {
            var candidate = Path.Combine(directory, $"{name} ({index}){extension}");
            if (!File.Exists(candidate))
            {
                return candidate;
            }
        }
    }

    private async Task ExtractStartupArchivesAsync(IReadOnlyList<string> archives)
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = T("SelectExtractFolder"),
            UseDescriptionForTitle = true
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        await RunWithProgressAsync(T("Extract"), progress =>
        {
            for (var index = 0; index < archives.Count; index++)
            {
                var archive = archives[index];
                var destination = archives.Count == 1
                    ? dialog.SelectedPath
                    : Path.Combine(dialog.SelectedPath, Path.GetFileNameWithoutExtension(archive));
                progress.Report(new ArchiveProgress(T("ProcessingArchive"), Path.GetFileName(archive), index, archives.Count, index, archives.Count, index + 1, archives.Count, true));
                archiveEngine.Extract(archive, destination, archivePassword, progress);
            }
        });

        LoadArchive(archives[0]);
        SetStatus(string.Format(T("ArchivesExtractedComplete"), archives.Count));
    }

    private void SetStatus(string message)
    {
        statusLabel.Text = message;
    }

    private void RunGuarded(Action action)
    {
        try
        {
            UseWaitCursor = true;
            action();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "boxbox", MessageBoxButtons.OK, MessageBoxIcon.Error);
            SetStatus(string.Format(T("TaskFailed"), ex.Message));
        }
        finally
        {
            UseWaitCursor = false;
        }
    }

    private async Task RunGuardedAsync(Func<Task> action)
    {
        try
        {
            UseWaitCursor = true;
            await action();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "boxbox", MessageBoxButtons.OK, MessageBoxIcon.Error);
            SetStatus(string.Format(T("TaskFailed"), ex.Message));
        }
        finally
        {
            UseWaitCursor = false;
        }
    }

    private async Task RunWithProgressAsync(string title, Action<IProgress<ArchiveProgress>> operation)
    {
        using var dialog = new ProgressDialog(title);
        var progress = new Progress<ArchiveProgress>(dialog.UpdateProgress);
        Enabled = false;
        dialog.Show(this);
        try
        {
            await Task.Run(() => operation(progress));
            dialog.UpdateProgress(ArchiveProgress.Done(T("Done")));
            await Task.Delay(250);
        }
        finally
        {
            dialog.Close();
            Enabled = true;
            Activate();
        }
    }

    private void OnDragEnter(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true)
        {
            e.Effect = DragDropEffects.Copy;
        }
    }

    private void OnDragDrop(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetData(DataFormats.FileDrop) is not string[] files || files.Length == 0)
        {
            return;
        }

        var archive = files.FirstOrDefault(ArchiveEngine.LooksLikeArchive);
        if (archive is not null)
        {
            RunGuarded(() => LoadArchive(archive));
            return;
        }

        SetStatus(T("DragFilesHint"));
    }

    private static string FormatBytes(long value)
    {
        if (value < 0)
        {
            return "";
        }

        string[] units = ["B", "KB", "MB", "GB", "TB"];
        var size = (double)value;
        var unit = 0;
        while (size >= 1024 && unit < units.Length - 1)
        {
            size /= 1024;
            unit++;
        }

        return $"{size:0.##} {units[unit]}";
    }
}

internal sealed record ArchiveEntryInfo(string Name, string Path, long Size, long CompressedSize, DateTimeOffset? Modified);

internal sealed record ArchiveProgress(
    string Message,
    string CurrentFile,
    long CurrentBytes,
    long CurrentTotalBytes,
    long OverallBytes,
    long OverallTotalBytes,
    int CurrentIndex,
    int TotalFiles,
    bool IsIndeterminate)
{
    public static ArchiveProgress Done(string message) => new(message, "", 1, 1, 1, 1, 1, 1, false);
}

internal sealed class ProgressDialog : Form
{
    private readonly Label messageLabel = new();
    private readonly Label fileLabel = new();
    private readonly Label fileBytesLabel = new();
    private readonly Label totalBytesLabel = new();
    private readonly ProgressBar fileProgress = new();
    private readonly ProgressBar totalProgress = new();

    public ProgressDialog(string title)
    {
        Text = title;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(520, 210);
        MaximizeBox = false;
        MinimizeBox = false;
        ControlBox = false;
        BackColor = Color.FromArgb(246, 248, 251);
        Font = new Font("Segoe UI", 10F);

        var titleLabel = new Label
        {
            Text = title,
            Font = new Font("Segoe UI Semibold", 15F, FontStyle.Bold),
            ForeColor = Color.FromArgb(33, 40, 50),
            Location = new Point(22, 18),
            Size = new Size(460, 34)
        };

        messageLabel.Location = new Point(24, 58);
        messageLabel.Size = new Size(470, 24);
        messageLabel.ForeColor = Color.FromArgb(70, 79, 92);

        fileLabel.Location = new Point(24, 88);
        fileLabel.Size = new Size(470, 24);
        fileLabel.ForeColor = Color.FromArgb(33, 40, 50);

        fileProgress.Location = new Point(24, 116);
        fileProgress.Size = new Size(470, 18);

        fileBytesLabel.Location = new Point(24, 138);
        fileBytesLabel.Size = new Size(470, 22);
        fileBytesLabel.ForeColor = Color.FromArgb(83, 93, 108);

        totalProgress.Location = new Point(24, 164);
        totalProgress.Size = new Size(470, 18);

        totalBytesLabel.Location = new Point(24, 184);
        totalBytesLabel.Size = new Size(470, 22);
        totalBytesLabel.ForeColor = Color.FromArgb(83, 93, 108);

        Controls.Add(titleLabel);
        Controls.Add(messageLabel);
        Controls.Add(fileLabel);
        Controls.Add(fileProgress);
        Controls.Add(fileBytesLabel);
        Controls.Add(totalProgress);
        Controls.Add(totalBytesLabel);
    }

    public void UpdateProgress(ArchiveProgress progress)
    {
        if (IsDisposed)
        {
            return;
        }

        messageLabel.Text = progress.Message;
        fileLabel.Text = string.IsNullOrWhiteSpace(progress.CurrentFile) ? L("PreparingCurrentFile") : string.Format(L("CurrentFile"), progress.CurrentFile);

        if (progress.IsIndeterminate)
        {
            fileProgress.Style = ProgressBarStyle.Marquee;
            totalProgress.Style = ProgressBarStyle.Marquee;
            fileBytesLabel.Text = L("ExternalEngineProcessing");
            totalBytesLabel.Text = L("ZipProgressHint");
            return;
        }

        fileProgress.Style = ProgressBarStyle.Continuous;
        totalProgress.Style = ProgressBarStyle.Continuous;
        fileProgress.Value = Percent(progress.CurrentBytes, progress.CurrentTotalBytes);
        totalProgress.Value = Percent(progress.OverallBytes, progress.OverallTotalBytes);
        fileBytesLabel.Text = string.Format(L("FileProgress"), FormatBytes(progress.CurrentBytes), FormatBytes(progress.CurrentTotalBytes));
        totalBytesLabel.Text = string.Format(L("TotalProgress"), progress.CurrentIndex, progress.TotalFiles, FormatBytes(progress.OverallBytes), FormatBytes(progress.OverallTotalBytes));
    }

    private static string L(string key) => LanguageSettingsService.Text(key);

    private static int Percent(long value, long total)
    {
        if (total <= 0)
        {
            return 0;
        }

        return Math.Max(0, Math.Min(100, (int)(value * 100 / total)));
    }

    private static string FormatBytes(long value)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        var size = (double)Math.Max(0, value);
        var unit = 0;
        while (size >= 1024 && unit < units.Length - 1)
        {
            size /= 1024;
            unit++;
        }

        return $"{size:0.##} {units[unit]}";
    }
}

internal sealed record CompressionSetupResult(IReadOnlyList<string> InputPaths, string OutputPath, string Format, string? Password);

internal sealed class CompressionSetupDialog : Form
{
    private readonly ListBox inputList = new();
    private readonly TextBox outputBox = new();
    private readonly ComboBox formatBox = new();
    private readonly CheckBox passwordCheckBox = new();
    private readonly TextBox passwordBox = new();
    private readonly CheckBox showPasswordBox = new();

    public CompressionSetupDialog(IReadOnlyList<string> initialPaths, string? currentPassword)
    {
        Text = L("CompressionSetupTitle");
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(700, 520);
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Color.FromArgb(246, 248, 251);
        Font = new Font("Segoe UI", 10F);

        var titleLabel = new Label
        {
            Text = L("CompressionSetupHeader"),
            Font = new Font("Segoe UI Semibold", 16F, FontStyle.Bold),
            ForeColor = Color.FromArgb(33, 40, 50),
            Location = new Point(22, 18),
            Size = new Size(520, 36)
        };

        var inputLabel = MakeLabel(L("InputFilesFolders"), 24, 70, 180, 24);
        inputList.Location = new Point(24, 98);
        inputList.Size = new Size(520, 170);
        inputList.HorizontalScrollbar = true;

        var addFilesButton = MakeButton(L("AddFiles"), 560, 98, AddFiles);
        var addFolderButton = MakeButton(L("AddFolder"), 560, 134, AddFolder);
        var removeButton = MakeButton(L("RemoveSelected"), 560, 170, RemoveSelected);

        var outputLabel = MakeLabel(L("OutputLocation"), 24, 286, 120, 24);
        outputBox.Location = new Point(24, 314);
        outputBox.Size = new Size(520, 27);
        var browseButton = MakeButton(L("Browse"), 560, 312, BrowseOutput);

        var formatLabel = MakeLabel(L("CompressionFormat"), 24, 358, 120, 24);
        formatBox.Location = new Point(24, 386);
        formatBox.Size = new Size(180, 28);
        formatBox.DropDownStyle = ComboBoxStyle.DropDownList;
        formatBox.Items.AddRange(["zip", "7z", "tar"]);
        formatBox.SelectedItem = "zip";
        formatBox.SelectedIndexChanged += (_, _) => UpdateOutputExtension();

        passwordCheckBox.Text = L("UsePasswordCompression");
        passwordCheckBox.Location = new Point(240, 386);
        passwordCheckBox.Size = new Size(150, 28);
        passwordCheckBox.CheckedChanged += (_, _) => UpdatePasswordState();

        passwordBox.Location = new Point(390, 386);
        passwordBox.Size = new Size(154, 27);
        passwordBox.UseSystemPasswordChar = true;
        passwordBox.Text = currentPassword ?? "";

        showPasswordBox.Text = L("ShowPassword");
        showPasswordBox.Location = new Point(560, 386);
        showPasswordBox.Size = new Size(80, 28);
        showPasswordBox.CheckedChanged += (_, _) => passwordBox.UseSystemPasswordChar = !showPasswordBox.Checked;

        var hintLabel = new Label
        {
            Text = L("CompressionHint"),
            ForeColor = Color.FromArgb(83, 93, 108),
            Location = new Point(24, 428),
            Size = new Size(640, 34)
        };

        var okButton = MakeButton(L("StartCompression"), 498, 472, Accept);
        okButton.Size = new Size(92, 30);
        var cancelButton = MakeButton(L("Cancel"), 596, 472, () => DialogResult = DialogResult.Cancel);
        cancelButton.Size = new Size(76, 30);

        Controls.Add(titleLabel);
        Controls.Add(inputLabel);
        Controls.Add(inputList);
        Controls.Add(addFilesButton);
        Controls.Add(addFolderButton);
        Controls.Add(removeButton);
        Controls.Add(outputLabel);
        Controls.Add(outputBox);
        Controls.Add(browseButton);
        Controls.Add(formatLabel);
        Controls.Add(formatBox);
        Controls.Add(passwordCheckBox);
        Controls.Add(passwordBox);
        Controls.Add(showPasswordBox);
        Controls.Add(hintLabel);
        Controls.Add(okButton);
        Controls.Add(cancelButton);

        foreach (var path in initialPaths.Where(path => File.Exists(path) || Directory.Exists(path)))
        {
            inputList.Items.Add(path);
        }

        outputBox.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "boxbox.zip");
        passwordCheckBox.Checked = !string.IsNullOrEmpty(currentPassword);
        UpdatePasswordState();
    }

    public CompressionSetupResult Result { get; private set; } = null!;

    private static Label MakeLabel(string text, int x, int y, int width, int height)
    {
        return new Label
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(width, height),
            ForeColor = Color.FromArgb(33, 40, 50),
            Font = new Font("Segoe UI Semibold", 10F, FontStyle.Bold)
        };
    }

    private static Button MakeButton(string text, int x, int y, Action action)
    {
        var button = new Button
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(112, 30)
        };
        button.Click += (_, _) => action();
        return button;
    }

    private void AddFiles()
    {
        using var dialog = new OpenFileDialog
        {
            Title = L("SelectFilesToCompress"),
            Multiselect = true,
            Filter = L("AllFilesFilter")
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        foreach (var file in dialog.FileNames)
        {
            AddInputPath(file);
        }
    }

    private void AddFolder()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = L("SelectFolderDescription"),
            UseDescriptionForTitle = true
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            AddInputPath(dialog.SelectedPath);
        }
    }

    private void AddInputPath(string path)
    {
        if (!inputList.Items.Cast<string>().Any(item => item.Equals(path, StringComparison.OrdinalIgnoreCase)))
        {
            inputList.Items.Add(path);
        }
    }

    private void RemoveSelected()
    {
        while (inputList.SelectedItems.Count > 0)
        {
            var selected = inputList.SelectedItems[0];
            if (selected is not null)
            {
                inputList.Items.Remove(selected);
            }
        }
    }

    private void BrowseOutput()
    {
        var format = SelectedFormat();
        using var dialog = new SaveFileDialog
        {
            Title = L("SaveNewArchive"),
            Filter = L("ArchiveCreateFilter"),
            FileName = Path.GetFileName(EnsureExtension(outputBox.Text, format))
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            outputBox.Text = EnsureExtension(dialog.FileName, format);
        }
    }

    private void Accept()
    {
        var paths = inputList.Items.Cast<string>().ToArray();
        if (paths.Length == 0)
        {
            MessageBox.Show(this, L("AddFilesOrFoldersWarning"), "boxbox", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var outputPath = EnsureExtension(outputBox.Text.Trim(), SelectedFormat());
        if (string.IsNullOrWhiteSpace(outputPath))
        {
            MessageBox.Show(this, L("OutputLocationWarning"), "boxbox", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var password = passwordCheckBox.Checked ? passwordBox.Text : null;
        if (passwordCheckBox.Checked && string.IsNullOrEmpty(password))
        {
            MessageBox.Show(this, L("PasswordCompressionWarning"), "boxbox", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (passwordCheckBox.Checked && SelectedFormat().Equals("tar", StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show(this, L("TarPasswordWarning"), "boxbox", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        Result = new CompressionSetupResult(paths, outputPath, SelectedFormat(), password);
        DialogResult = DialogResult.OK;
    }

    private void UpdatePasswordState()
    {
        passwordBox.Enabled = passwordCheckBox.Checked;
        showPasswordBox.Enabled = passwordCheckBox.Checked;
    }

    private void UpdateOutputExtension()
    {
        if (!string.IsNullOrWhiteSpace(outputBox.Text))
        {
            outputBox.Text = EnsureExtension(outputBox.Text, SelectedFormat());
        }
    }

    private string SelectedFormat() => formatBox.SelectedItem?.ToString() ?? "zip";

    private static string L(string key) => LanguageSettingsService.Text(key);

    private static string EnsureExtension(string path, string format)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return path;
        }

        return Path.ChangeExtension(path, "." + format);
    }
}

internal sealed class PasswordDialog : Form
{
    private readonly TextBox passwordBox = new();
    private readonly CheckBox showPasswordBox = new();

    public PasswordDialog(string? currentPassword)
    {
        Text = L("PasswordInput");
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(420, 172);
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Color.FromArgb(246, 248, 251);
        Font = new Font("Segoe UI", 10F);

        var titleLabel = new Label
        {
            Text = L("ArchivePassword"),
            Font = new Font("Segoe UI Semibold", 14F, FontStyle.Bold),
            ForeColor = Color.FromArgb(33, 40, 50),
            Location = new Point(22, 18),
            Size = new Size(360, 32)
        };

        var hintLabel = new Label
        {
            Text = L("EnterKnownPassword"),
            ForeColor = Color.FromArgb(83, 93, 108),
            Location = new Point(24, 52),
            Size = new Size(360, 24)
        };

        passwordBox.Location = new Point(24, 82);
        passwordBox.Size = new Size(368, 27);
        passwordBox.UseSystemPasswordChar = true;
        passwordBox.Text = currentPassword ?? "";

        showPasswordBox.Text = L("ShowPassword");
        showPasswordBox.Location = new Point(24, 114);
        showPasswordBox.Size = new Size(120, 24);
        showPasswordBox.CheckedChanged += (_, _) => passwordBox.UseSystemPasswordChar = !showPasswordBox.Checked;

        var okButton = new Button
        {
            Text = L("OK"),
            DialogResult = DialogResult.OK,
            Location = new Point(222, 128),
            Size = new Size(82, 30)
        };

        var cancelButton = new Button
        {
            Text = L("Cancel"),
            DialogResult = DialogResult.Cancel,
            Location = new Point(310, 128),
            Size = new Size(82, 30)
        };

        AcceptButton = okButton;
        CancelButton = cancelButton;
        Controls.Add(titleLabel);
        Controls.Add(hintLabel);
        Controls.Add(passwordBox);
        Controls.Add(showPasswordBox);
        Controls.Add(okButton);
        Controls.Add(cancelButton);
    }

    public string Password => passwordBox.Text;

    private static string L(string key) => LanguageSettingsService.Text(key);
}

internal sealed class SecureKeysDialog : Form
{
    public SecureKeysDialog(SecureBoxLockResult result)
    {
        Text = L("DoubleLockKey");
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(560, 330);
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Color.FromArgb(246, 248, 251);
        Font = new Font("Segoe UI", 10F);

        var titleLabel = new Label
        {
            Text = L("GeneratedUnlockKeys"),
            Font = new Font("Segoe UI Semibold", 15F, FontStyle.Bold),
            ForeColor = Color.FromArgb(33, 40, 50),
            Location = new Point(22, 18),
            Size = new Size(480, 34)
        };

        var infoLabel = new Label
        {
            Text = L("DoubleLockKeysInfo"),
            ForeColor = Color.FromArgb(83, 93, 108),
            Location = new Point(24, 56),
            Size = new Size(500, 44)
        };

        var keysBox = new TextBox
        {
            Location = new Point(24, 106),
            Size = new Size(506, 140),
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Font = new Font("Consolas", 10F),
            Text = string.Join(Environment.NewLine, result.Keys.Select((key, index) => $"{index + 1}. {key}"))
        };

        var uuidLabel = new Label
        {
            Text = $"UUID: {result.Uuid}",
            ForeColor = Color.FromArgb(70, 79, 92),
            Location = new Point(24, 254),
            Size = new Size(506, 24)
        };

        var okButton = new Button
        {
            Text = L("OK"),
            DialogResult = DialogResult.OK,
            Location = new Point(448, 286),
            Size = new Size(82, 30)
        };

        AcceptButton = okButton;
        Controls.Add(titleLabel);
        Controls.Add(infoLabel);
        Controls.Add(keysBox);
        Controls.Add(uuidLabel);
        Controls.Add(okButton);
    }

    private static string L(string key) => LanguageSettingsService.Text(key);
}

internal sealed class CodecManagerDialog : Form
{
    private readonly ListView codecList = new();

    public CodecManagerDialog()
    {
        Text = L("CodecWindowTitle");
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(720, 430);
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Color.FromArgb(246, 248, 251);
        Font = new Font("Segoe UI", 10F);

        var titleLabel = new Label
        {
            Text = L("CompressionCodecManage"),
            Font = new Font("Segoe UI Semibold", 16F, FontStyle.Bold),
            ForeColor = Color.FromArgb(33, 40, 50),
            Location = new Point(22, 18),
            Size = new Size(420, 36)
        };

        var infoLabel = new Label
        {
            Text = L("CodecInfo"),
            ForeColor = Color.FromArgb(83, 93, 108),
            Location = new Point(24, 58),
            Size = new Size(660, 48)
        };

        codecList.Location = new Point(24, 112);
        codecList.Size = new Size(670, 218);
        codecList.View = View.Details;
        codecList.FullRowSelect = true;
        codecList.GridLines = true;
        codecList.Columns.Add(L("Codec"), 120);
        codecList.Columns.Add(L("Status"), 90);
        codecList.Columns.Add(L("Path"), 350);
        codecList.Columns.Add(L("Manage"), 90);

        var addButton = MakeButton(L("AddCodec"), 24, 346, AddCodec);
        var removeButton = MakeButton(L("RemoveRegistration"), 130, 346, RemoveSelectedCodec);
        var detectButton = MakeButton(L("Rescan"), 236, 346, LoadCodecs);
        var install7ZipButton = MakeButton(L("Get7Zip"), 342, 346, () => OpenUrl("https://www.7-zip.org/download.html"));
        var installUnarButton = MakeButton(L("GetUnar"), 448, 346, () => OpenUrl("https://theunarchiver.com/command-line"));
        var closeButton = MakeButton(L("Close"), 612, 382, Close);
        closeButton.DialogResult = DialogResult.OK;

        Controls.Add(titleLabel);
        Controls.Add(infoLabel);
        Controls.Add(codecList);
        Controls.Add(addButton);
        Controls.Add(removeButton);
        Controls.Add(detectButton);
        Controls.Add(install7ZipButton);
        Controls.Add(installUnarButton);
        Controls.Add(closeButton);
        LoadCodecs();
    }

    private static Button MakeButton(string text, int x, int y, Action action)
    {
        var button = new Button
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(94, 30)
        };
        button.Click += (_, _) => action();
        return button;
    }

    private void LoadCodecs()
    {
        codecList.Items.Clear();
        foreach (var codec in CodecRegistry.GetCodecStatus())
        {
            var item = new ListViewItem(codec.Name) { Tag = codec };
            item.SubItems.Add(codec.IsAvailable ? L("Available") : L("Missing"));
            item.SubItems.Add(codec.Path ?? "");
            item.SubItems.Add(codec.IsCustom ? L("Registered") : codec.IsAvailable ? L("AutoDetected") : L("BuiltInOrNotInstalled"));
            codecList.Items.Add(item);
        }
    }

    private void AddCodec()
    {
        using var dialog = new OpenFileDialog
        {
            Title = L("SelectCodecExecutable"),
            Filter = L("CodecExecutableFilter")
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        var name = Path.GetFileName(dialog.FileName).ToLowerInvariant();
        if (name != "7z.exe" && name != "7zz.exe" && name != "7za.exe" && name != "unar.exe")
        {
            var result = MessageBox.Show(this, L("UnknownCodecQuestion"), L("CodecWindowTitle"), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (result != DialogResult.Yes)
            {
                return;
            }
        }

        CodecRegistry.AddCustomPath(dialog.FileName);
        LoadCodecs();
    }

    private void RemoveSelectedCodec()
    {
        if (codecList.SelectedItems.Count == 0)
        {
            return;
        }

        foreach (ListViewItem item in codecList.SelectedItems)
        {
            if (item.Tag is CodecStatus { IsCustom: true, Path: not null } codec)
            {
                CodecRegistry.RemoveCustomPath(codec.Path);
            }
        }

        LoadCodecs();
    }

    private static void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(string.Format(LanguageSettingsService.Text("DownloadOpenFailed"), ex.Message), LanguageSettingsService.Text("CodecWindowTitle"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static string L(string key) => LanguageSettingsService.Text(key);
}

internal sealed record LanguageOption(string Code, string KoreanName, string NativeName)
{
    public override string ToString()
    {
        return $"{KoreanName} - {NativeName} [{Code}]";
    }
}

internal static class LanguageSettingsService
{
    private const string SettingsPath = @"Software\boxbox\Language";

    public static readonly LanguageOption[] Languages =
    [
        new("ko-KR", "한국어", "한국어"),
        new("en-US", "영어", "English"),
        new("ja-JP", "일본어", "日本語"),
        new("zh-CN", "중국어 간체", "简体中文"),
        new("zh-TW", "중국어 번체", "繁體中文"),
        new("es-ES", "스페인어", "Español"),
        new("fr-FR", "프랑스어", "Français"),
        new("de-DE", "독일어", "Deutsch"),
        new("it-IT", "이탈리아어", "Italiano"),
        new("pt-BR", "포르투갈어", "Português"),
        new("ru-RU", "러시아어", "Русский"),
        new("ar-SA", "아랍어", "العربية"),
        new("hi-IN", "힌디어", "हिन्दी"),
        new("bn-BD", "벵골어", "বাংলা"),
        new("id-ID", "인도네시아어", "Bahasa Indonesia"),
        new("vi-VN", "베트남어", "Tiếng Việt"),
        new("th-TH", "태국어", "ไทย"),
        new("tr-TR", "터키어", "Türkçe"),
        new("pl-PL", "폴란드어", "Polski"),
        new("nl-NL", "네덜란드어", "Nederlands"),
        new("sv-SE", "스웨덴어", "Svenska"),
        new("fi-FI", "핀란드어", "Suomi"),
        new("da-DK", "덴마크어", "Dansk"),
        new("nb-NO", "노르웨이어", "Norsk"),
        new("cs-CZ", "체코어", "Čeština"),
        new("el-GR", "그리스어", "Ελληνικά"),
        new("he-IL", "히브리어", "עברית"),
        new("uk-UA", "우크라이나어", "Українська"),
        new("ro-RO", "루마니아어", "Română"),
        new("ms-MY", "말레이어", "Bahasa Melayu")
    ];

    private static readonly Dictionary<string, Dictionary<string, string>> Packs = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ko-KR"] = Pack(
            "상자를 열고, 묶고, 풀어내는 압축 도구", "준비됨. 압축파일을 열거나 파일을 끌어다 놓으세요.",
            "파일", "새 압축", "폴더 압축", "압축파일 열기", "종료",
            "작업", "압축 풀기", "파일 추가", "목록 새로고침", "화면 목록에서 삭제",
            "암호", "암호 입력", "암호 확인", "암호 지우기", "2중 잠금 만들기", "2중 잠금 해제", "암호 지원 안내",
            "보기", "지원 형식", "엔진 상태", "boxbox 엔진",
            "코덱 관리", "압축 코덱 관리", "코덱 다시 검색",
            "실행 모드 관리", "실행 모드 설정", "현재 모드 보기", "설정", "언어 설정",
            "열기", "암호", "2중 잠금", "잠금 해제", "새로고침", "삭제", "실행 모드",
            "압축파일", ".zip, .7z, .rar, .alz, .egg 등", "찾기", "파일 목록",
            "이름", "크기", "압축 크기", "수정 날짜", "경로", "압축할 폴더 선택",
            "언어 설정: {0} ({1})", "언어 설정을 저장했습니다. 창을 다시 열면 주요 UI 문구가 선택 언어로 표시됩니다.", "boxbox 언어 설정",
            "boxbox에서 사용할 대표 언어를 선택하세요.", "확인", "취소"),
        ["en-US"] = Pack(
            "Open, pack, and extract archives with boxbox", "Ready. Open an archive or drag files here.",
            "File", "New archive", "Archive folder", "Open archive", "Exit",
            "Task", "Extract", "Add files", "Refresh list", "Remove from list",
            "Password", "Enter password", "Check password", "Clear password", "Create double lock", "Unlock double lock", "Password help",
            "View", "Supported formats", "Engine status", "boxbox engine",
            "Codec manager", "Manage compression codecs", "Rescan codecs",
            "Run mode manager", "Run mode settings", "Show current mode", "Settings", "Language settings",
            "Open", "Password", "Double lock", "Unlock", "Refresh", "Delete", "Run mode",
            "Archive", ".zip, .7z, .rar, .alz, .egg, etc.", "Browse", "File list",
            "Name", "Size", "Packed size", "Modified", "Path", "Select folder to archive",
            "Language: {0} ({1})", "Language settings were saved. Reopen the window to see the main UI in the selected language.", "boxbox language settings",
            "Choose the display language for boxbox.", "OK", "Cancel"),
        ["ja-JP"] = Pack(
            "アーカイブを開き、まとめ、展開するboxbox", "準備完了。アーカイブを開くかファイルをドラッグしてください。",
            "ファイル", "新規圧縮", "フォルダー圧縮", "圧縮ファイルを開く", "終了",
            "操作", "展開", "ファイル追加", "一覧を更新", "一覧から削除",
            "パスワード", "パスワード入力", "パスワード確認", "パスワード削除", "二重ロック作成", "二重ロック解除", "パスワード案内",
            "表示", "対応形式", "エンジン状態", "boxboxエンジン",
            "コーデック管理", "圧縮コーデック管理", "コーデック再検索",
            "実行モード管理", "実行モード設定", "現在のモード", "設定", "言語設定",
            "開く", "パスワード", "二重ロック", "ロック解除", "更新", "削除", "実行モード",
            "圧縮ファイル", ".zip, .7z, .rar, .alz, .egg など", "参照", "ファイル一覧",
            "名前", "サイズ", "圧縮サイズ", "更新日時", "パス", "圧縮するフォルダーを選択",
            "言語設定: {0} ({1})", "言語設定を保存しました。ウィンドウを開き直すと主要UIに適用されます。", "boxbox言語設定",
            "boxboxで使用する表示言語を選択してください。", "OK", "キャンセル"),
        ["zh-CN"] = Pack(
            "打开、打包和解压归档的 boxbox", "准备就绪。打开压缩文件或拖放文件到这里。",
            "文件", "新建压缩", "压缩文件夹", "打开压缩文件", "退出",
            "任务", "解压", "添加文件", "刷新列表", "从列表删除",
            "密码", "输入密码", "检查密码", "清除密码", "创建双重锁", "解除双重锁", "密码帮助",
            "查看", "支持格式", "引擎状态", "boxbox 引擎",
            "编解码器管理", "管理压缩编解码器", "重新扫描编解码器",
            "运行模式管理", "运行模式设置", "当前模式", "设置", "语言设置",
            "打开", "密码", "双重锁", "解锁", "刷新", "删除", "运行模式",
            "压缩文件", ".zip, .7z, .rar, .alz, .egg 等", "浏览", "文件列表",
            "名称", "大小", "压缩大小", "修改日期", "路径", "选择要压缩的文件夹",
            "语言设置: {0} ({1})", "语言设置已保存。重新打开窗口后主要界面会使用所选语言。", "boxbox 语言设置",
            "选择 boxbox 使用的显示语言。", "确定", "取消"),
        ["zh-TW"] = Pack(
            "用 boxbox 開啟、打包與解壓縮檔案", "準備完成。開啟壓縮檔或將檔案拖放到這裡。",
            "檔案", "新增壓縮", "壓縮資料夾", "開啟壓縮檔", "結束",
            "工作", "解壓縮", "新增檔案", "重新整理清單", "從清單移除",
            "密碼", "輸入密碼", "檢查密碼", "清除密碼", "建立雙重鎖", "解除雙重鎖", "密碼說明",
            "檢視", "支援格式", "引擎狀態", "boxbox 引擎",
            "編解碼器管理", "管理壓縮編解碼器", "重新掃描編解碼器",
            "執行模式管理", "執行模式設定", "目前模式", "設定", "語言設定",
            "開啟", "密碼", "雙重鎖", "解除鎖定", "重新整理", "刪除", "執行模式",
            "壓縮檔", ".zip, .7z, .rar, .alz, .egg 等", "瀏覽", "檔案清單",
            "名稱", "大小", "壓縮大小", "修改日期", "路徑", "選擇要壓縮的資料夾",
            "語言設定: {0} ({1})", "語言設定已儲存。重新開啟視窗後主要介面會套用所選語言。", "boxbox 語言設定",
            "選擇 boxbox 使用的顯示語言。", "確定", "取消"),
        ["es-ES"] = Pack(
            "Abre, empaqueta y extrae archivos con boxbox", "Listo. Abre un archivo o arrastra archivos aquí.",
            "Archivo", "Nuevo archivo", "Comprimir carpeta", "Abrir archivo", "Salir",
            "Tareas", "Extraer", "Añadir archivos", "Actualizar lista", "Quitar de la lista",
            "Contraseña", "Introducir contraseña", "Comprobar contraseña", "Borrar contraseña", "Crear doble bloqueo", "Desbloquear doble bloqueo", "Ayuda de contraseña",
            "Ver", "Formatos admitidos", "Estado del motor", "Motor boxbox",
            "Códecs", "Gestionar códecs de compresión", "Volver a buscar códecs",
            "Modo de ejecución", "Configurar modo", "Ver modo actual", "Ajustes", "Idioma",
            "Abrir", "Contraseña", "Doble bloqueo", "Desbloquear", "Actualizar", "Eliminar", "Modo",
            "Archivo", ".zip, .7z, .rar, .alz, .egg, etc.", "Buscar", "Lista de archivos",
            "Nombre", "Tamaño", "Tamaño comprimido", "Modificado", "Ruta", "Seleccionar carpeta para comprimir",
            "Idioma: {0} ({1})", "Se guardó el idioma. Vuelve a abrir la ventana para ver la interfaz principal en ese idioma.", "Idioma de boxbox",
            "Elige el idioma de visualización de boxbox.", "Aceptar", "Cancelar"),
        ["fr-FR"] = Pack(
            "Ouvrir, compresser et extraire avec boxbox", "Prêt. Ouvrez une archive ou déposez des fichiers ici.",
            "Fichier", "Nouvelle archive", "Compresser un dossier", "Ouvrir une archive", "Quitter",
            "Actions", "Extraire", "Ajouter des fichiers", "Actualiser la liste", "Retirer de la liste",
            "Mot de passe", "Saisir le mot de passe", "Vérifier le mot de passe", "Effacer le mot de passe", "Créer double verrou", "Déverrouiller", "Aide mot de passe",
            "Affichage", "Formats pris en charge", "État du moteur", "Moteur boxbox",
            "Codecs", "Gérer les codecs", "Rechercher les codecs",
            "Mode d'exécution", "Paramètres du mode", "Mode actuel", "Paramètres", "Langue",
            "Ouvrir", "Mot de passe", "Double verrou", "Déverrouiller", "Actualiser", "Supprimer", "Mode",
            "Archive", ".zip, .7z, .rar, .alz, .egg, etc.", "Parcourir", "Liste des fichiers",
            "Nom", "Taille", "Taille compressée", "Modifié", "Chemin", "Choisir le dossier à compresser",
            "Langue: {0} ({1})", "La langue a été enregistrée. Rouvrez la fenêtre pour voir l'interface principale traduite.", "Langue boxbox",
            "Choisissez la langue d'affichage de boxbox.", "OK", "Annuler"),
        ["de-DE"] = Pack(
            "Archive mit boxbox öffnen, packen und entpacken", "Bereit. Öffnen Sie ein Archiv oder ziehen Sie Dateien hierher.",
            "Datei", "Neues Archiv", "Ordner packen", "Archiv öffnen", "Beenden",
            "Aufgaben", "Entpacken", "Dateien hinzufügen", "Liste aktualisieren", "Aus Liste entfernen",
            "Passwort", "Passwort eingeben", "Passwort prüfen", "Passwort löschen", "Doppelsperre erstellen", "Doppelsperre entsperren", "Passworthilfe",
            "Ansicht", "Unterstützte Formate", "Engine-Status", "boxbox-Engine",
            "Codec-Verwaltung", "Kompressionscodecs verwalten", "Codecs erneut suchen",
            "Ausführungsmodus", "Modus einstellen", "Aktuellen Modus anzeigen", "Einstellungen", "Sprache",
            "Öffnen", "Passwort", "Doppelsperre", "Entsperren", "Aktualisieren", "Löschen", "Modus",
            "Archiv", ".zip, .7z, .rar, .alz, .egg usw.", "Durchsuchen", "Dateiliste",
            "Name", "Größe", "Gepackte Größe", "Geändert", "Pfad", "Zu packenden Ordner auswählen",
            "Sprache: {0} ({1})", "Spracheinstellungen gespeichert. Öffnen Sie das Fenster erneut, um die Hauptoberfläche in dieser Sprache zu sehen.", "boxbox-Sprache",
            "Wählen Sie die Anzeigesprache für boxbox.", "OK", "Abbrechen"),
        ["it-IT"] = Pack(
            "Apri, comprimi ed estrai archivi con boxbox", "Pronto. Apri un archivio o trascina qui i file.",
            "File", "Nuovo archivio", "Comprimi cartella", "Apri archivio", "Esci",
            "Operazioni", "Estrai", "Aggiungi file", "Aggiorna elenco", "Rimuovi dall'elenco",
            "Password", "Inserisci password", "Verifica password", "Cancella password", "Crea doppio blocco", "Sblocca doppio blocco", "Aiuto password",
            "Visualizza", "Formati supportati", "Stato motore", "Motore boxbox",
            "Codec", "Gestisci codec di compressione", "Riscansiona codec",
            "Modalità esecuzione", "Impostazioni modalità", "Mostra modalità corrente", "Impostazioni", "Lingua",
            "Apri", "Password", "Doppio blocco", "Sblocca", "Aggiorna", "Elimina", "Modalità",
            "Archivio", ".zip, .7z, .rar, .alz, .egg, ecc.", "Sfoglia", "Elenco file",
            "Nome", "Dimensione", "Dimensione compressa", "Modificato", "Percorso", "Seleziona cartella da comprimere",
            "Lingua: {0} ({1})", "Le impostazioni della lingua sono state salvate. Riapri la finestra per vedere l'interfaccia principale nella lingua selezionata.", "Lingua boxbox",
            "Scegli la lingua di visualizzazione di boxbox.", "OK", "Annulla"),
        ["pt-BR"] = Pack(
            "Abra, compacte e extraia arquivos com o boxbox", "Pronto. Abra um arquivo ou arraste arquivos aqui.",
            "Arquivo", "Novo arquivo", "Compactar pasta", "Abrir arquivo", "Sair",
            "Tarefa", "Extrair", "Adicionar arquivos", "Atualizar lista", "Remover da lista",
            "Senha", "Inserir senha", "Verificar senha", "Limpar senha", "Criar bloqueio duplo", "Desbloquear bloqueio duplo", "Ajuda de senha",
            "Exibir", "Formatos suportados", "Status do mecanismo", "Mecanismo boxbox",
            "Codecs", "Gerenciar codecs de compactação", "Procurar codecs novamente",
            "Modo de execução", "Configurações do modo", "Mostrar modo atual", "Configurações", "Idioma",
            "Abrir", "Senha", "Bloqueio duplo", "Desbloquear", "Atualizar", "Excluir", "Modo",
            "Arquivo", ".zip, .7z, .rar, .alz, .egg etc.", "Procurar", "Lista de arquivos",
            "Nome", "Tamanho", "Tamanho compactado", "Modificado", "Caminho", "Selecionar pasta para compactar",
            "Idioma: {0} ({1})", "As configurações de idioma foram salvas. Reabra a janela para ver a interface principal no idioma selecionado.", "Idioma do boxbox",
            "Escolha o idioma de exibição do boxbox.", "OK", "Cancelar"),
        ["ru-RU"] = Pack(
            "Открывайте, упаковывайте и извлекайте архивы с boxbox", "Готово. Откройте архив или перетащите файлы сюда.",
            "Файл", "Новый архив", "Сжать папку", "Открыть архив", "Выход",
            "Задачи", "Извлечь", "Добавить файлы", "Обновить список", "Удалить из списка",
            "Пароль", "Ввести пароль", "Проверить пароль", "Очистить пароль", "Создать двойную блокировку", "Снять двойную блокировку", "Справка по паролю",
            "Вид", "Поддерживаемые форматы", "Состояние движка", "Движок boxbox",
            "Кодеки", "Управление кодеками сжатия", "Повторный поиск кодеков",
            "Режим запуска", "Настройки режима", "Показать текущий режим", "Настройки", "Язык",
            "Открыть", "Пароль", "Двойная блокировка", "Разблокировать", "Обновить", "Удалить", "Режим",
            "Архив", ".zip, .7z, .rar, .alz, .egg и др.", "Обзор", "Список файлов",
            "Имя", "Размер", "Сжатый размер", "Изменено", "Путь", "Выберите папку для сжатия",
            "Язык: {0} ({1})", "Настройки языка сохранены. Откройте окно заново, чтобы увидеть основной интерфейс на выбранном языке.", "Язык boxbox",
            "Выберите язык интерфейса boxbox.", "OK", "Отмена"),
        ["ar-SA"] = Pack(
            "افتح واضغط واستخرج الأرشيفات باستخدام boxbox", "جاهز. افتح أرشيفا أو اسحب الملفات هنا.",
            "ملف", "أرشيف جديد", "ضغط مجلد", "فتح أرشيف", "خروج",
            "مهمة", "استخراج", "إضافة ملفات", "تحديث القائمة", "إزالة من القائمة",
            "كلمة المرور", "إدخال كلمة المرور", "فحص كلمة المرور", "مسح كلمة المرور", "إنشاء قفل مزدوج", "فتح القفل المزدوج", "مساعدة كلمة المرور",
            "عرض", "الصيغ المدعومة", "حالة المحرك", "محرك boxbox",
            "إدارة الترميزات", "إدارة ترميزات الضغط", "إعادة فحص الترميزات",
            "وضع التشغيل", "إعدادات وضع التشغيل", "عرض الوضع الحالي", "الإعدادات", "إعدادات اللغة",
            "فتح", "كلمة المرور", "قفل مزدوج", "فتح القفل", "تحديث", "حذف", "وضع التشغيل",
            "أرشيف", ".zip و .7z و .rar و .alz و .egg وغيرها", "استعراض", "قائمة الملفات",
            "الاسم", "الحجم", "الحجم المضغوط", "تاريخ التعديل", "المسار", "اختر مجلدا لضغطه",
            "اللغة: {0} ({1})", "تم حفظ إعدادات اللغة. أعد فتح النافذة لرؤية الواجهة الرئيسية باللغة المحددة.", "إعدادات لغة boxbox",
            "اختر لغة العرض في boxbox.", "موافق", "إلغاء"),
        ["hi-IN"] = Pack(
            "boxbox से आर्काइव खोलें, पैक करें और निकालें", "तैयार। आर्काइव खोलें या फाइलें यहां खींचें।",
            "फाइल", "नया आर्काइव", "फोल्डर संपीड़ित करें", "आर्काइव खोलें", "बाहर निकलें",
            "कार्य", "निकालें", "फाइलें जोड़ें", "सूची ताज़ा करें", "सूची से हटाएं",
            "पासवर्ड", "पासवर्ड दर्ज करें", "पासवर्ड जांचें", "पासवर्ड साफ करें", "डबल लॉक बनाएं", "डबल लॉक खोलें", "पासवर्ड मदद",
            "दृश्य", "समर्थित प्रारूप", "इंजन स्थिति", "boxbox इंजन",
            "कोडेक प्रबंधन", "संपीड़न कोडेक प्रबंधित करें", "कोडेक फिर खोजें",
            "रन मोड प्रबंधन", "रन मोड सेटिंग्स", "वर्तमान मोड दिखाएं", "सेटिंग्स", "भाषा सेटिंग्स",
            "खोलें", "पासवर्ड", "डबल लॉक", "अनलॉक", "ताज़ा करें", "हटाएं", "रन मोड",
            "आर्काइव", ".zip, .7z, .rar, .alz, .egg आदि", "ब्राउज़", "फाइल सूची",
            "नाम", "आकार", "संपीड़ित आकार", "संशोधित", "पथ", "संपीड़ित करने के लिए फोल्डर चुनें",
            "भाषा: {0} ({1})", "भाषा सेटिंग्स सहेजी गईं। चयनित भाषा में मुख्य UI देखने के लिए विंडो फिर खोलें।", "boxbox भाषा सेटिंग्स",
            "boxbox के लिए प्रदर्शन भाषा चुनें।", "OK", "रद्द करें"),
        ["bn-BD"] = Pack(
            "boxbox দিয়ে আর্কাইভ খুলুন, প্যাক করুন এবং এক্সট্র্যাক্ট করুন", "প্রস্তুত। একটি আর্কাইভ খুলুন বা ফাইল এখানে টেনে আনুন।",
            "ফাইল", "নতুন আর্কাইভ", "ফোল্ডার কমপ্রেস", "আর্কাইভ খুলুন", "প্রস্থান",
            "কাজ", "এক্সট্র্যাক্ট", "ফাইল যোগ করুন", "তালিকা রিফ্রেশ", "তালিকা থেকে সরান",
            "পাসওয়ার্ড", "পাসওয়ার্ড দিন", "পাসওয়ার্ড পরীক্ষা", "পাসওয়ার্ড মুছুন", "ডাবল লক তৈরি", "ডাবল লক খুলুন", "পাসওয়ার্ড সহায়তা",
            "দেখুন", "সমর্থিত ফরম্যাট", "ইঞ্জিন অবস্থা", "boxbox ইঞ্জিন",
            "কোডেক ব্যবস্থাপনা", "কমপ্রেশন কোডেক ব্যবস্থাপনা", "কোডেক আবার স্ক্যান",
            "রান মোড", "রান মোড সেটিংস", "বর্তমান মোড দেখুন", "সেটিংস", "ভাষা সেটিংস",
            "খুলুন", "পাসওয়ার্ড", "ডাবল লক", "আনলক", "রিফ্রেশ", "মুছুন", "রান মোড",
            "আর্কাইভ", ".zip, .7z, .rar, .alz, .egg ইত্যাদি", "ব্রাউজ", "ফাইল তালিকা",
            "নাম", "আকার", "কমপ্রেসড আকার", "পরিবর্তিত", "পথ", "কমপ্রেস করার ফোল্ডার নির্বাচন করুন",
            "ভাষা: {0} ({1})", "ভাষা সেটিংস সংরক্ষিত হয়েছে। নির্বাচিত ভাষায় প্রধান UI দেখতে উইন্ডো আবার খুলুন।", "boxbox ভাষা সেটিংস",
            "boxbox-এর প্রদর্শন ভাষা নির্বাচন করুন।", "OK", "বাতিল"),
        ["id-ID"] = Pack(
            "Buka, kemas, dan ekstrak arsip dengan boxbox", "Siap. Buka arsip atau seret file ke sini.",
            "File", "Arsip baru", "Kompres folder", "Buka arsip", "Keluar",
            "Tugas", "Ekstrak", "Tambah file", "Segarkan daftar", "Hapus dari daftar",
            "Kata sandi", "Masukkan kata sandi", "Periksa kata sandi", "Hapus kata sandi", "Buat kunci ganda", "Buka kunci ganda", "Bantuan kata sandi",
            "Tampilan", "Format didukung", "Status mesin", "Mesin boxbox",
            "Manajemen codec", "Kelola codec kompresi", "Pindai ulang codec",
            "Mode jalan", "Pengaturan mode", "Tampilkan mode saat ini", "Pengaturan", "Pengaturan bahasa",
            "Buka", "Kata sandi", "Kunci ganda", "Buka kunci", "Segarkan", "Hapus", "Mode jalan",
            "Arsip", ".zip, .7z, .rar, .alz, .egg, dll.", "Telusuri", "Daftar file",
            "Nama", "Ukuran", "Ukuran terkompresi", "Diubah", "Jalur", "Pilih folder untuk dikompres",
            "Bahasa: {0} ({1})", "Pengaturan bahasa disimpan. Buka ulang jendela untuk melihat UI utama dalam bahasa yang dipilih.", "Pengaturan bahasa boxbox",
            "Pilih bahasa tampilan untuk boxbox.", "OK", "Batal"),
        ["vi-VN"] = Pack(
            "Mở, đóng gói và giải nén tệp nén bằng boxbox", "Sẵn sàng. Mở tệp nén hoặc kéo tệp vào đây.",
            "Tệp", "Tệp nén mới", "Nén thư mục", "Mở tệp nén", "Thoát",
            "Tác vụ", "Giải nén", "Thêm tệp", "Làm mới danh sách", "Xóa khỏi danh sách",
            "Mật khẩu", "Nhập mật khẩu", "Kiểm tra mật khẩu", "Xóa mật khẩu", "Tạo khóa kép", "Mở khóa kép", "Trợ giúp mật khẩu",
            "Xem", "Định dạng hỗ trợ", "Trạng thái bộ xử lý", "Bộ xử lý boxbox",
            "Quản lý codec", "Quản lý codec nén", "Quét lại codec",
            "Chế độ chạy", "Cài đặt chế độ", "Hiển thị chế độ hiện tại", "Cài đặt", "Cài đặt ngôn ngữ",
            "Mở", "Mật khẩu", "Khóa kép", "Mở khóa", "Làm mới", "Xóa", "Chế độ chạy",
            "Tệp nén", ".zip, .7z, .rar, .alz, .egg, v.v.", "Duyệt", "Danh sách tệp",
            "Tên", "Kích thước", "Kích thước nén", "Đã sửa", "Đường dẫn", "Chọn thư mục để nén",
            "Ngôn ngữ: {0} ({1})", "Đã lưu cài đặt ngôn ngữ. Mở lại cửa sổ để xem giao diện chính bằng ngôn ngữ đã chọn.", "Cài đặt ngôn ngữ boxbox",
            "Chọn ngôn ngữ hiển thị cho boxbox.", "OK", "Hủy"),
        ["th-TH"] = Pack(
            "เปิด บีบอัด และแตกไฟล์เก็บถาวรด้วย boxbox", "พร้อมแล้ว เปิดไฟล์เก็บถาวรหรือลากไฟล์มาที่นี่",
            "ไฟล์", "ไฟล์เก็บถาวรใหม่", "บีบอัดโฟลเดอร์", "เปิดไฟล์เก็บถาวร", "ออก",
            "งาน", "แตกไฟล์", "เพิ่มไฟล์", "รีเฟรชรายการ", "ลบออกจากรายการ",
            "รหัสผ่าน", "ป้อนรหัสผ่าน", "ตรวจสอบรหัสผ่าน", "ล้างรหัสผ่าน", "สร้างล็อกสองชั้น", "ปลดล็อกสองชั้น", "ช่วยเหลือรหัสผ่าน",
            "มุมมอง", "รูปแบบที่รองรับ", "สถานะเอนจิน", "เอนจิน boxbox",
            "จัดการโคเดก", "จัดการโคเดกบีบอัด", "สแกนโคเดกอีกครั้ง",
            "โหมดการทำงาน", "ตั้งค่าโหมด", "แสดงโหมดปัจจุบัน", "การตั้งค่า", "ตั้งค่าภาษา",
            "เปิด", "รหัสผ่าน", "ล็อกสองชั้น", "ปลดล็อก", "รีเฟรช", "ลบ", "โหมด",
            "ไฟล์เก็บถาวร", ".zip, .7z, .rar, .alz, .egg ฯลฯ", "เรียกดู", "รายการไฟล์",
            "ชื่อ", "ขนาด", "ขนาดที่บีบอัด", "แก้ไขเมื่อ", "เส้นทาง", "เลือกโฟลเดอร์ที่จะบีบอัด",
            "ภาษา: {0} ({1})", "บันทึกการตั้งค่าภาษาแล้ว เปิดหน้าต่างอีกครั้งเพื่อดู UI หลักในภาษาที่เลือก", "ตั้งค่าภาษา boxbox",
            "เลือกภาษาที่แสดงสำหรับ boxbox", "OK", "ยกเลิก"),
        ["tr-TR"] = Pack(
            "Arşivleri boxbox ile açın, paketleyin ve çıkarın", "Hazır. Bir arşiv açın veya dosyaları buraya sürükleyin.",
            "Dosya", "Yeni arşiv", "Klasörü sıkıştır", "Arşiv aç", "Çıkış",
            "Görev", "Çıkar", "Dosya ekle", "Listeyi yenile", "Listeden kaldır",
            "Parola", "Parola gir", "Parolayı denetle", "Parolayı temizle", "Çift kilit oluştur", "Çift kilidi aç", "Parola yardımı",
            "Görünüm", "Desteklenen biçimler", "Motor durumu", "boxbox motoru",
            "Codec yönetimi", "Sıkıştırma codec'lerini yönet", "Codec'leri yeniden tara",
            "Çalıştırma modu", "Mod ayarları", "Geçerli modu göster", "Ayarlar", "Dil ayarları",
            "Aç", "Parola", "Çift kilit", "Kilidi aç", "Yenile", "Sil", "Mod",
            "Arşiv", ".zip, .7z, .rar, .alz, .egg vb.", "Gözat", "Dosya listesi",
            "Ad", "Boyut", "Sıkıştırılmış boyut", "Değiştirilme", "Yol", "Sıkıştırılacak klasörü seç",
            "Dil: {0} ({1})", "Dil ayarları kaydedildi. Ana arayüzü seçili dilde görmek için pencereyi yeniden açın.", "boxbox dil ayarları",
            "boxbox için görüntüleme dilini seçin.", "OK", "İptal"),
        ["pl-PL"] = Pack(
            "Otwieraj, pakuj i rozpakowuj archiwa z boxbox", "Gotowe. Otwórz archiwum lub przeciągnij tutaj pliki.",
            "Plik", "Nowe archiwum", "Spakuj folder", "Otwórz archiwum", "Zakończ",
            "Zadania", "Wypakuj", "Dodaj pliki", "Odśwież listę", "Usuń z listy",
            "Hasło", "Wprowadź hasło", "Sprawdź hasło", "Wyczyść hasło", "Utwórz podwójną blokadę", "Odblokuj podwójną blokadę", "Pomoc hasła",
            "Widok", "Obsługiwane formaty", "Stan silnika", "Silnik boxbox",
            "Kodeki", "Zarządzaj kodekami kompresji", "Skanuj kodeki ponownie",
            "Tryb uruchamiania", "Ustawienia trybu", "Pokaż bieżący tryb", "Ustawienia", "Język",
            "Otwórz", "Hasło", "Podwójna blokada", "Odblokuj", "Odśwież", "Usuń", "Tryb",
            "Archiwum", ".zip, .7z, .rar, .alz, .egg itd.", "Przeglądaj", "Lista plików",
            "Nazwa", "Rozmiar", "Rozmiar spakowany", "Zmodyfikowano", "Ścieżka", "Wybierz folder do spakowania",
            "Język: {0} ({1})", "Ustawienia języka zapisane. Otwórz okno ponownie, aby zobaczyć główny UI w wybranym języku.", "Język boxbox",
            "Wybierz język wyświetlania boxbox.", "OK", "Anuluj"),
        ["nl-NL"] = Pack(
            "Open, pak en extraheer archieven met boxbox", "Gereed. Open een archief of sleep bestanden hierheen.",
            "Bestand", "Nieuw archief", "Map comprimeren", "Archief openen", "Afsluiten",
            "Taak", "Uitpakken", "Bestanden toevoegen", "Lijst vernieuwen", "Uit lijst verwijderen",
            "Wachtwoord", "Wachtwoord invoeren", "Wachtwoord controleren", "Wachtwoord wissen", "Dubbele vergrendeling maken", "Dubbele vergrendeling ontgrendelen", "Wachtwoordhulp",
            "Beeld", "Ondersteunde formaten", "Enginestatus", "boxbox-engine",
            "Codecbeheer", "Compressiecodecs beheren", "Codecs opnieuw scannen",
            "Uitvoermodus", "Modusinstellingen", "Huidige modus tonen", "Instellingen", "Taalinstellingen",
            "Openen", "Wachtwoord", "Dubbele vergrendeling", "Ontgrendelen", "Vernieuwen", "Verwijderen", "Modus",
            "Archief", ".zip, .7z, .rar, .alz, .egg enz.", "Bladeren", "Bestandslijst",
            "Naam", "Grootte", "Gecomprimeerde grootte", "Gewijzigd", "Pad", "Selecteer map om te comprimeren",
            "Taal: {0} ({1})", "Taalinstellingen opgeslagen. Open het venster opnieuw om de hoofdinterface in de gekozen taal te zien.", "boxbox taalinstellingen",
            "Kies de weergavetaal voor boxbox.", "OK", "Annuleren"),
        ["sv-SE"] = Pack(
            "Öppna, packa och extrahera arkiv med boxbox", "Redo. Öppna ett arkiv eller dra filer hit.",
            "Arkiv", "Nytt arkiv", "Komprimera mapp", "Öppna arkiv", "Avsluta",
            "Åtgärd", "Extrahera", "Lägg till filer", "Uppdatera lista", "Ta bort från lista",
            "Lösenord", "Ange lösenord", "Kontrollera lösenord", "Rensa lösenord", "Skapa dubbellås", "Lås upp dubbellås", "Lösenordshjälp",
            "Visa", "Format som stöds", "Motorstatus", "boxbox-motor",
            "Kodekhantering", "Hantera komprimeringskodekar", "Sök kodekar igen",
            "Körläge", "Lägesinställningar", "Visa aktuellt läge", "Inställningar", "Språk",
            "Öppna", "Lösenord", "Dubbellås", "Lås upp", "Uppdatera", "Ta bort", "Läge",
            "Arkiv", ".zip, .7z, .rar, .alz, .egg osv.", "Bläddra", "Fillista",
            "Namn", "Storlek", "Packad storlek", "Ändrad", "Sökväg", "Välj mapp att komprimera",
            "Språk: {0} ({1})", "Språkinställningarna sparades. Öppna fönstret igen för att se huvudgränssnittet på valt språk.", "boxbox språk",
            "Välj visningsspråk för boxbox.", "OK", "Avbryt"),
        ["fi-FI"] = Pack(
            "Avaa, pakkaa ja pura arkistoja boxboxilla", "Valmis. Avaa arkisto tai vedä tiedostot tähän.",
            "Tiedosto", "Uusi arkisto", "Pakkaa kansio", "Avaa arkisto", "Poistu",
            "Tehtävä", "Pura", "Lisää tiedostoja", "Päivitä lista", "Poista listasta",
            "Salasana", "Anna salasana", "Tarkista salasana", "Tyhjennä salasana", "Luo kaksoislukko", "Avaa kaksoislukko", "Salasanaohje",
            "Näytä", "Tuetut muodot", "Moottorin tila", "boxbox-moottori",
            "Koodekkien hallinta", "Hallitse pakkauskoodekkeja", "Etsi koodekit uudelleen",
            "Käynnistystila", "Tilan asetukset", "Näytä nykyinen tila", "Asetukset", "Kieli",
            "Avaa", "Salasana", "Kaksoislukko", "Avaa lukitus", "Päivitä", "Poista", "Tila",
            "Arkisto", ".zip, .7z, .rar, .alz, .egg jne.", "Selaa", "Tiedostolista",
            "Nimi", "Koko", "Pakattu koko", "Muokattu", "Polku", "Valitse pakattava kansio",
            "Kieli: {0} ({1})", "Kieliasetukset tallennettiin. Avaa ikkuna uudelleen nähdäksesi pääkäyttöliittymän valitulla kielellä.", "boxbox kieli",
            "Valitse boxboxin näyttökieli.", "OK", "Peruuta"),
        ["da-DK"] = Pack(
            "Åbn, pak og udpak arkiver med boxbox", "Klar. Åbn et arkiv eller træk filer hertil.",
            "Fil", "Nyt arkiv", "Komprimer mappe", "Åbn arkiv", "Afslut",
            "Opgave", "Udpak", "Tilføj filer", "Opdater liste", "Fjern fra liste",
            "Adgangskode", "Indtast adgangskode", "Kontroller adgangskode", "Ryd adgangskode", "Opret dobbeltlås", "Lås dobbeltlås op", "Adgangskodehjælp",
            "Vis", "Understøttede formater", "Motorstatus", "boxbox-motor",
            "Codecstyring", "Administrer komprimeringscodecs", "Scan codecs igen",
            "Kørselstilstand", "Tilstandsindstillinger", "Vis aktuel tilstand", "Indstillinger", "Sprog",
            "Åbn", "Adgangskode", "Dobbeltlås", "Lås op", "Opdater", "Slet", "Tilstand",
            "Arkiv", ".zip, .7z, .rar, .alz, .egg osv.", "Gennemse", "Filliste",
            "Navn", "Størrelse", "Pakket størrelse", "Ændret", "Sti", "Vælg mappe til komprimering",
            "Sprog: {0} ({1})", "Sprogindstillingerne blev gemt. Åbn vinduet igen for at se hovedgrænsefladen på det valgte sprog.", "boxbox sprog",
            "Vælg visningssprog for boxbox.", "OK", "Annuller"),
        ["nb-NO"] = Pack(
            "Åpne, pakk og pakk ut arkiver med boxbox", "Klar. Åpne et arkiv eller dra filer hit.",
            "Fil", "Nytt arkiv", "Komprimer mappe", "Åpne arkiv", "Avslutt",
            "Oppgave", "Pakk ut", "Legg til filer", "Oppdater liste", "Fjern fra liste",
            "Passord", "Skriv inn passord", "Kontroller passord", "Tøm passord", "Opprett dobbeltlås", "Lås opp dobbeltlås", "Passordhjelp",
            "Vis", "Støttede formater", "Motorstatus", "boxbox-motor",
            "Kodekbehandling", "Administrer komprimeringskodeker", "Søk etter kodeker på nytt",
            "Kjøremodus", "Modusinnstillinger", "Vis gjeldende modus", "Innstillinger", "Språk",
            "Åpne", "Passord", "Dobbeltlås", "Lås opp", "Oppdater", "Slett", "Modus",
            "Arkiv", ".zip, .7z, .rar, .alz, .egg osv.", "Bla gjennom", "Filliste",
            "Navn", "Størrelse", "Pakket størrelse", "Endret", "Bane", "Velg mappe som skal komprimeres",
            "Språk: {0} ({1})", "Språkinnstillingene ble lagret. Åpne vinduet på nytt for å se hovedgrensesnittet på valgt språk.", "boxbox språk",
            "Velg visningsspråk for boxbox.", "OK", "Avbryt"),
        ["cs-CZ"] = Pack(
            "Otevírejte, balte a rozbalujte archivy pomocí boxbox", "Připraveno. Otevřete archiv nebo sem přetáhněte soubory.",
            "Soubor", "Nový archiv", "Komprimovat složku", "Otevřít archiv", "Konec",
            "Úloha", "Rozbalit", "Přidat soubory", "Obnovit seznam", "Odebrat ze seznamu",
            "Heslo", "Zadat heslo", "Zkontrolovat heslo", "Vymazat heslo", "Vytvořit dvojitý zámek", "Odemknout dvojitý zámek", "Nápověda k heslu",
            "Zobrazení", "Podporované formáty", "Stav enginu", "Engine boxbox",
            "Správa kodeků", "Spravovat kompresní kodeky", "Znovu vyhledat kodeky",
            "Režim spuštění", "Nastavení režimu", "Zobrazit aktuální režim", "Nastavení", "Jazyk",
            "Otevřít", "Heslo", "Dvojitý zámek", "Odemknout", "Obnovit", "Smazat", "Režim",
            "Archiv", ".zip, .7z, .rar, .alz, .egg atd.", "Procházet", "Seznam souborů",
            "Název", "Velikost", "Komprimovaná velikost", "Změněno", "Cesta", "Vyberte složku ke kompresi",
            "Jazyk: {0} ({1})", "Nastavení jazyka byla uložena. Znovu otevřete okno, aby se hlavní UI zobrazilo ve vybraném jazyce.", "Jazyk boxbox",
            "Vyberte jazyk zobrazení pro boxbox.", "OK", "Zrušit"),
        ["el-GR"] = Pack(
            "Άνοιγμα, συμπίεση και εξαγωγή αρχείων με το boxbox", "Έτοιμο. Ανοίξτε ένα αρχείο ή σύρετε αρχεία εδώ.",
            "Αρχείο", "Νέο αρχείο", "Συμπίεση φακέλου", "Άνοιγμα αρχείου", "Έξοδος",
            "Εργασία", "Εξαγωγή", "Προσθήκη αρχείων", "Ανανέωση λίστας", "Αφαίρεση από τη λίστα",
            "Κωδικός", "Εισαγωγή κωδικού", "Έλεγχος κωδικού", "Καθαρισμός κωδικού", "Δημιουργία διπλού κλειδώματος", "Ξεκλείδωμα διπλού κλειδώματος", "Βοήθεια κωδικού",
            "Προβολή", "Υποστηριζόμενες μορφές", "Κατάσταση μηχανής", "Μηχανή boxbox",
            "Διαχείριση codec", "Διαχείριση codec συμπίεσης", "Επανασάρωση codec",
            "Λειτουργία εκτέλεσης", "Ρυθμίσεις λειτουργίας", "Εμφάνιση τρέχουσας λειτουργίας", "Ρυθμίσεις", "Ρυθμίσεις γλώσσας",
            "Άνοιγμα", "Κωδικός", "Διπλό κλείδωμα", "Ξεκλείδωμα", "Ανανέωση", "Διαγραφή", "Λειτουργία",
            "Αρχείο", ".zip, .7z, .rar, .alz, .egg κ.λπ.", "Αναζήτηση", "Λίστα αρχείων",
            "Όνομα", "Μέγεθος", "Συμπιεσμένο μέγεθος", "Τροποποιήθηκε", "Διαδρομή", "Επιλέξτε φάκελο για συμπίεση",
            "Γλώσσα: {0} ({1})", "Οι ρυθμίσεις γλώσσας αποθηκεύτηκαν. Ανοίξτε ξανά το παράθυρο για να δείτε το κύριο UI στην επιλεγμένη γλώσσα.", "Ρυθμίσεις γλώσσας boxbox",
            "Επιλέξτε γλώσσα εμφάνισης για το boxbox.", "OK", "Άκυρο"),
        ["he-IL"] = Pack(
            "פתח, ארוז וחלץ ארכיונים עם boxbox", "מוכן. פתח ארכיון או גרור לכאן קבצים.",
            "קובץ", "ארכיון חדש", "דחיסת תיקייה", "פתיחת ארכיון", "יציאה",
            "משימה", "חלץ", "הוסף קבצים", "רענן רשימה", "הסר מהרשימה",
            "סיסמה", "הזן סיסמה", "בדוק סיסמה", "נקה סיסמה", "צור נעילה כפולה", "פתח נעילה כפולה", "עזרה לסיסמה",
            "תצוגה", "פורמטים נתמכים", "מצב מנוע", "מנוע boxbox",
            "ניהול קודקים", "נהל קודקי דחיסה", "סרוק קודקים מחדש",
            "מצב הפעלה", "הגדרות מצב", "הצג מצב נוכחי", "הגדרות", "הגדרות שפה",
            "פתח", "סיסמה", "נעילה כפולה", "בטל נעילה", "רענן", "מחק", "מצב",
            "ארכיון", ".zip, .7z, .rar, .alz, .egg ועוד", "עיון", "רשימת קבצים",
            "שם", "גודל", "גודל דחוס", "שונה", "נתיב", "בחר תיקייה לדחיסה",
            "שפה: {0} ({1})", "הגדרות השפה נשמרו. פתח מחדש את החלון כדי לראות את הממשק הראשי בשפה שנבחרה.", "הגדרות שפת boxbox",
            "בחר את שפת התצוגה של boxbox.", "OK", "ביטול"),
        ["uk-UA"] = Pack(
            "Відкривайте, пакуйте та розпаковуйте архіви з boxbox", "Готово. Відкрийте архів або перетягніть файли сюди.",
            "Файл", "Новий архів", "Стиснути папку", "Відкрити архів", "Вийти",
            "Завдання", "Розпакувати", "Додати файли", "Оновити список", "Видалити зі списку",
            "Пароль", "Ввести пароль", "Перевірити пароль", "Очистити пароль", "Створити подвійний замок", "Розблокувати подвійний замок", "Довідка пароля",
            "Вигляд", "Підтримувані формати", "Стан рушія", "Рушій boxbox",
            "Кодеки", "Керувати кодеками стиснення", "Повторно сканувати кодеки",
            "Режим запуску", "Налаштування режиму", "Показати поточний режим", "Налаштування", "Мова",
            "Відкрити", "Пароль", "Подвійний замок", "Розблокувати", "Оновити", "Видалити", "Режим",
            "Архів", ".zip, .7z, .rar, .alz, .egg тощо", "Огляд", "Список файлів",
            "Назва", "Розмір", "Стиснений розмір", "Змінено", "Шлях", "Виберіть папку для стиснення",
            "Мова: {0} ({1})", "Налаштування мови збережено. Відкрийте вікно знову, щоб побачити головний інтерфейс вибраною мовою.", "Мова boxbox",
            "Виберіть мову інтерфейсу boxbox.", "OK", "Скасувати"),
        ["ro-RO"] = Pack(
            "Deschide, arhivează și extrage arhive cu boxbox", "Gata. Deschide o arhivă sau trage fișiere aici.",
            "Fișier", "Arhivă nouă", "Comprimă folder", "Deschide arhivă", "Ieșire",
            "Sarcină", "Extrage", "Adaugă fișiere", "Reîmprospătează lista", "Elimină din listă",
            "Parolă", "Introdu parola", "Verifică parola", "Șterge parola", "Creează blocare dublă", "Deblochează blocarea dublă", "Ajutor parolă",
            "Vizualizare", "Formate acceptate", "Stare motor", "Motor boxbox",
            "Gestionare codecuri", "Gestionează codecuri de compresie", "Rescanează codecuri",
            "Mod de rulare", "Setări mod", "Afișează modul curent", "Setări", "Setări limbă",
            "Deschide", "Parolă", "Blocare dublă", "Deblochează", "Reîmprospătează", "Șterge", "Mod",
            "Arhivă", ".zip, .7z, .rar, .alz, .egg etc.", "Răsfoiește", "Listă fișiere",
            "Nume", "Dimensiune", "Dimensiune comprimată", "Modificat", "Cale", "Selectează folderul de comprimat",
            "Limbă: {0} ({1})", "Setările de limbă au fost salvate. Redeschide fereastra pentru a vedea UI-ul principal în limba aleasă.", "Setări limbă boxbox",
            "Alege limba de afișare pentru boxbox.", "OK", "Anulează"),
        ["ms-MY"] = Pack(
            "Buka, pek dan ekstrak arkib dengan boxbox", "Sedia. Buka arkib atau seret fail ke sini.",
            "Fail", "Arkib baharu", "Mampatkan folder", "Buka arkib", "Keluar",
            "Tugas", "Ekstrak", "Tambah fail", "Segar semula senarai", "Buang daripada senarai",
            "Kata laluan", "Masukkan kata laluan", "Semak kata laluan", "Kosongkan kata laluan", "Cipta kunci berganda", "Buka kunci berganda", "Bantuan kata laluan",
            "Paparan", "Format disokong", "Status enjin", "Enjin boxbox",
            "Pengurusan codec", "Urus codec pemampatan", "Imbas semula codec",
            "Mod jalan", "Tetapan mod", "Tunjuk mod semasa", "Tetapan", "Tetapan bahasa",
            "Buka", "Kata laluan", "Kunci berganda", "Buka kunci", "Segar semula", "Padam", "Mod",
            "Arkib", ".zip, .7z, .rar, .alz, .egg dan lain-lain", "Semak imbas", "Senarai fail",
            "Nama", "Saiz", "Saiz termampat", "Diubah suai", "Laluan", "Pilih folder untuk dimampatkan",
            "Bahasa: {0} ({1})", "Tetapan bahasa telah disimpan. Buka semula tetingkap untuk melihat UI utama dalam bahasa pilihan.", "Tetapan bahasa boxbox",
            "Pilih bahasa paparan untuk boxbox.", "OK", "Batal")
    };

    static LanguageSettingsService()
    {
        CompleteAllLanguagePacks();
        ValidateLanguagePacks();
    }

    private static readonly Dictionary<string, string> CommonTexts = new(StringComparer.OrdinalIgnoreCase)
    {
        ["CompressionSetupTitle"] = "New archive settings",
        ["CompressionSetupHeader"] = "Select files and compression settings",
        ["InputFilesFolders"] = "Files/folders to compress",
        ["AddFolder"] = "Add folder",
        ["RemoveSelected"] = "Remove selected",
        ["OutputLocation"] = "Save location",
        ["CompressionFormat"] = "Archive format",
        ["UsePasswordCompression"] = "Use password compression",
        ["ShowPassword"] = "Show",
        ["CompressionHint"] = "ZIP uses the built-in codec. Password compression, 7z, and tar may require the 7-Zip codec.",
        ["StartCompression"] = "Start",
        ["SelectFilesToCompress"] = "Select files to compress",
        ["SaveNewArchive"] = "Save new archive",
        ["AddFilesOrFoldersWarning"] = "Add files or folders to compress.",
        ["OutputLocationWarning"] = "Choose a save location.",
        ["PasswordCompressionWarning"] = "Enter a password to use password compression.",
        ["TarPasswordWarning"] = "TAR is not suitable for password compression. Choose ZIP or 7Z for password compression.",
        ["RunModeWindowTitle"] = "boxbox run mode manager",
        ["RunModeInfo"] = "Portable mode is the default. Installation mode registers only the selected tasks for the current user.",
        ["PortableMode"] = "Portable mode",
        ["InstallationMode"] = "Installation mode",
        ["InstallPath"] = "Install path",
        ["CopyProgramFiles"] = "Copy program files to the selected path",
        ["CreateDesktopShortcut"] = "Create desktop shortcut",
        ["CreateStartMenuShortcut"] = "Register in Start menu",
        ["RegisterExplorerMenu"] = "Register Explorer context menu",
        ["AssociateArchiveExtensions"] = "Associate archive extensions",
        ["RegisterProgramsList"] = "Register in installed programs list",
        ["RemoveRegistrationsPortable"] = "Remove registrations when switching to portable mode",
        ["ApplySettings"] = "Apply",
        ["Close"] = "Close",
        ["SelectInstallPath"] = "Select boxbox install path",
        ["InstallationModeApplied"] = "Installation mode settings were applied."
        ,
        ["PasswordHelpText"] = "boxbox can open and extract encrypted archives when you enter a password you already know.\n\nWhen a password is set, new archives can be created with password protection through the 7-Zip engine.\n\nDouble lock creates a boxbox-only .bbox file. One generated key and this Windows account's local security record must both match to unlock it.\n\nBrute-force password recovery is not provided.",
        ["SupportMessage"] = "Built-in support: create/open/extract ZIP files.\n\n1.0 extended recognition: ZIP/ZIPX, 7Z, RAR, TAR families, GZ/BZ2/XZ/ZST/LZ/LZMA/LZ4/BROTLI, CAB/MSI/MSU/WIM/ESD, ISO/IMG/VHD/VMDK/DMG disk images, ARJ/LZH/ACE/ARC/PAK/PEA/ZOO, ALZ/EGG/B1/BH, RPM/DEB/CPIO/SquashFS, APK/AAB/XAPK/JAR/WAR/VSIX/CRX/XPI packages, CHM/HXS/LIT, split volumes, and more.\n\nActual extraction for specialized formats depends on an installed 7-Zip or unar-compatible external engine.",
        ["RunModeStatus"] = "Current mode: {0}\nInstall path: {1}\nExecutable: {2}",
        ["PortableModeDeleted"] = "Switched to portable mode and deleted installed files.",
        ["PortableModeScheduled"] = "Switched to portable mode. Press OK to exit the app and delete the install folder after 3 seconds.",
        ["PortableModeApplied"] = "Switched to portable mode.",
        ["ShortcutDescription"] = "boxbox archive utility",
        ["ExplorerOpen"] = "Open with boxbox",
        ["ExplorerExtract"] = "Extract with boxbox",
        ["ExplorerCompressSetup"] = "Compress with boxbox...",
        ["ExplorerCompressZip"] = "Compress to ZIP with boxbox",
        ["ExplorerCompress7z"] = "Compress to 7Z with boxbox",
        ["ExplorerCompressEach"] = "Compress each item to ZIP with boxbox",
        ["ArchiveFileType"] = "boxbox archive file",
        ["InstallFolderDeleteFailed"] = "Failed to delete the install folder.",
        ["InstallFolderDeleteComplete"] = "Install folder deletion completed.",
        ["ExplorerMenuRepaired"] = "Explorer menu links were registered again.",
        ["ExplorerMenuTitle"] = "boxbox Explorer menu"
        ,
        ["AllFilesFilter"] = "All files (*.*)|*.*",
        ["BoxboxLockFilter"] = "boxbox lock file (*.bbox)|*.bbox",
        ["ArchiveSaveFilter"] = "Archive files (*.zip;*.7z;*.rar;*.alz;*.egg)|*.zip;*.7z;*.rar;*.alz;*.egg|All files (*.*)|*.*",
        ["ArchiveCreateFilter"] = "ZIP archive (*.zip)|*.zip|7-Zip archive (*.7z)|*.7z|TAR file (*.tar)|*.tar|All files (*.*)|*.*",
        ["CodecExecutableFilter"] = "Compression codec (*.exe)|*.exe|All files (*.*)|*.*",
        ["ArchiveOpenFilter"] = "Archive files|{0}|All files (*.*)|*.*",
        ["UnsupportedLanguage"] = "Unsupported language.",
        ["InstallPathRequired"] = "Choose an install path.",
        ["InstallPathInsideCurrentFolder"] = "The install path must not be inside the current executable folder.",
        ["ShortcutUnavailable"] = "Shortcut creation is not available.",
        ["ZipBuiltIn"] = "ZIP built-in",
        ["SevenZipDetected"] = "7-Zip detected",
        ["UnarDetected"] = "unar detected",
        ["DoubleLockEncrypting"] = "Encrypting double lock",
        ["DoubleLockSaved"] = "Double lock saved",
        ["NotBoxboxLockFile"] = "This is not a boxbox double-lock file.",
        ["LockPathMismatch"] = "This .bbox file is not at its original registered path. Copies or moved files cannot be unlocked.",
        ["UnlockKeyNotFound"] = "The entered unlock key is not in this lock file's generated key list.",
        ["DoubleLockUnlocking"] = "Unlocking double lock",
        ["DoubleLockUnlocked"] = "Double lock unlocked",
        ["LockHeaderReadFailed"] = "Could not read the lock file header.",
        ["LocalSecurityRecordMissing"] = "The local security record for this lock file was not found.",
        ["LocalSecurityRecordReadFailed"] = "Could not read the local security record.",
        ["SevenZipRequiredForEncryptedArchive"] = "7-Zip is required to open encrypted archives.",
        ["SevenZipRequiredForNonZip"] = "7-Zip is required to create non-ZIP archives.",
        ["SevenZipRequiredForPasswordArchive"] = "7-Zip is required to create password-protected archives.",
        ["ExternalCompressing"] = "Compressing with external engine",
        ["SevenZipRequiredForAdd"] = "7-Zip is required to add files to this format.",
        ["ExternalAddingFiles"] = "Adding files with external engine",
        ["ExternalExtracting"] = "Extracting with external engine",
        ["ExternalEngineRequired"] = "This archive format requires an external engine. Install 7-Zip or unar to handle ALZ/EGG/RAR and more.",
        ["AddingFiles"] = "Adding files",
        ["Extracting"] = "Extracting",
        ["UnsafeArchivePath"] = "The archive contains an unsafe path."
    };

    private static readonly Dictionary<string, string> KoreanCommonTexts = new(StringComparer.OrdinalIgnoreCase)
    {
        ["CompressionSetupTitle"] = "새 압축 설정",
        ["CompressionSetupHeader"] = "압축할 파일 선택 및 설정",
        ["InputFilesFolders"] = "압축할 파일/폴더",
        ["AddFolder"] = "폴더 추가",
        ["RemoveSelected"] = "선택 제거",
        ["OutputLocation"] = "저장 위치",
        ["CompressionFormat"] = "압축 형식",
        ["UsePasswordCompression"] = "암호 압축 사용",
        ["ShowPassword"] = "보기",
        ["CompressionHint"] = "ZIP은 내장 코덱으로 압축합니다. 암호 압축, 7z, tar 형식은 7-Zip 코덱이 필요할 수 있습니다.",
        ["StartCompression"] = "압축 시작",
        ["SelectFilesToCompress"] = "압축할 파일 선택",
        ["SaveNewArchive"] = "새 압축파일 저장",
        ["AddFilesOrFoldersWarning"] = "압축할 파일 또는 폴더를 추가하세요.",
        ["OutputLocationWarning"] = "저장 위치를 지정하세요.",
        ["PasswordCompressionWarning"] = "암호 압축을 사용하려면 암호를 입력하세요.",
        ["TarPasswordWarning"] = "TAR 형식은 암호 압축에 적합하지 않습니다. 암호 압축은 ZIP 또는 7Z를 선택하세요.",
        ["RunModeWindowTitle"] = "boxbox 실행 모드 관리",
        ["RunModeInfo"] = "기본은 포터블 모드입니다. 인스톨래이션 모드는 선택한 작업만 현재 사용자 설정에 등록합니다.",
        ["PortableMode"] = "포터블 모드",
        ["InstallationMode"] = "인스톨래이션 모드",
        ["InstallPath"] = "설치 경로",
        ["CopyProgramFiles"] = "지정 경로로 프로그램 파일 복사",
        ["CreateDesktopShortcut"] = "바탕화면 바로가기 생성",
        ["CreateStartMenuShortcut"] = "프로그램 시작 메뉴 등록",
        ["RegisterExplorerMenu"] = "탐색기 우클릭 메뉴 등록",
        ["AssociateArchiveExtensions"] = "압축파일 확장자 연결",
        ["RegisterProgramsList"] = "프로그램 목록 등록",
        ["RemoveRegistrationsPortable"] = "휴대 모드 전환 시 등록 정보 제거",
        ["ApplySettings"] = "설정 적용",
        ["Close"] = "닫기",
        ["SelectInstallPath"] = "boxbox 설치 경로 선택",
        ["InstallationModeApplied"] = "인스톨래이션 모드 설정을 적용했습니다."
        ,
        ["PasswordHelpText"] = "boxbox는 사용자가 알고 있는 암호를 입력해 암호 압축파일을 열고 풀 수 있습니다.\n\n암호가 설정된 상태에서 새 압축을 만들면 7-Zip 엔진을 사용해 암호 압축을 만듭니다.\n\n2중 잠금은 boxbox 전용 .bbox 파일을 만들고, 생성 키와 이 Windows 계정의 로컬 보안 기록이 모두 맞아야 해제합니다.\n\n잊어버린 암호를 무차별로 찾아내는 기능은 제공하지 않습니다.",
        ["SupportMessage"] = "기본 지원: ZIP 만들기/열기/풀기\n\n1.0 확장 인식: ZIP/ZIPX, 7Z, RAR, TAR 계열, GZ/BZ2/XZ/ZST/LZ/LZMA/LZ4/BROTLI, CAB/MSI/MSU/WIM/ESD, ISO/IMG/VHD/VMDK/DMG 디스크 이미지, ARJ/LZH/ACE/ARC/PAK/PEA/ZOO, ALZ/EGG/B1/BH, RPM/DEB/CPIO/SquashFS, APK/AAB/XAPK/JAR/WAR/VSIX/CRX/XPI 패키지, CHM/HXS/LIT, 분할 압축 파일 등\n\n특수 형식의 실제 해제는 PC에 설치된 7-Zip 또는 unar 호환 외부 엔진에 따라 달라집니다.",
        ["RunModeStatus"] = "현재 모드: {0}\n설치 경로: {1}\n실행 파일: {2}",
        ["PortableModeDeleted"] = "포터블 모드로 전환했고 설치 파일을 삭제했습니다.",
        ["PortableModeScheduled"] = "포터블 모드로 전환했습니다. 확인을 누르면 앱을 종료하고 3초 후 설치 폴더를 삭제합니다.",
        ["PortableModeApplied"] = "포터블 모드로 전환했습니다.",
        ["ShortcutDescription"] = "boxbox 압축 프로그램",
        ["ExplorerOpen"] = "boxbox 열기",
        ["ExplorerExtract"] = "boxbox 압축 풀기",
        ["ExplorerCompressSetup"] = "boxbox 압축 설정...",
        ["ExplorerCompressZip"] = "boxbox ZIP으로 바로 압축",
        ["ExplorerCompress7z"] = "boxbox 7Z로 바로 압축",
        ["ExplorerCompressEach"] = "boxbox 각각 ZIP으로 압축",
        ["ArchiveFileType"] = "boxbox 압축파일",
        ["InstallFolderDeleteFailed"] = "설치 폴더 삭제에 실패했습니다.",
        ["InstallFolderDeleteComplete"] = "설치 폴더 삭제가 완료되었습니다.",
        ["ExplorerMenuRepaired"] = "탐색기 메뉴 연결을 다시 등록했습니다.",
        ["ExplorerMenuTitle"] = "boxbox 탐색기 메뉴"
        ,
        ["AllFilesFilter"] = "모든 파일 (*.*)|*.*",
        ["BoxboxLockFilter"] = "boxbox 잠금 파일 (*.bbox)|*.bbox",
        ["ArchiveSaveFilter"] = "압축파일 (*.zip;*.7z;*.rar;*.alz;*.egg)|*.zip;*.7z;*.rar;*.alz;*.egg|모든 파일 (*.*)|*.*",
        ["ArchiveCreateFilter"] = "ZIP 압축파일 (*.zip)|*.zip|7-Zip 압축파일 (*.7z)|*.7z|TAR 파일 (*.tar)|*.tar|모든 파일 (*.*)|*.*",
        ["CodecExecutableFilter"] = "압축 코덱 (*.exe)|*.exe|모든 파일 (*.*)|*.*",
        ["ArchiveOpenFilter"] = "압축파일|{0}|모든 파일 (*.*)|*.*",
        ["UnsupportedLanguage"] = "지원하지 않는 언어입니다.",
        ["InstallPathRequired"] = "설치 경로를 지정하세요.",
        ["InstallPathInsideCurrentFolder"] = "설치 경로는 현재 실행 폴더 내부가 아니어야 합니다.",
        ["ShortcutUnavailable"] = "바로가기 생성 기능을 사용할 수 없습니다.",
        ["ZipBuiltIn"] = "ZIP 내장",
        ["SevenZipDetected"] = "7-Zip 감지",
        ["UnarDetected"] = "unar 감지",
        ["DoubleLockEncrypting"] = "2중 잠금 암호화 중",
        ["DoubleLockSaved"] = "2중 잠금 저장 완료",
        ["NotBoxboxLockFile"] = "boxbox 2중 잠금 파일이 아닙니다.",
        ["LockPathMismatch"] = "이 .bbox 파일은 등록 당시 경로와 다릅니다. 복사본 또는 이동된 파일은 해제할 수 없습니다.",
        ["UnlockKeyNotFound"] = "입력한 해제 키가 이 잠금 파일의 생성 키 목록에 없습니다.",
        ["DoubleLockUnlocking"] = "2중 잠금 해제 중",
        ["DoubleLockUnlocked"] = "2중 잠금 해제 완료",
        ["LockHeaderReadFailed"] = "잠금 파일 헤더를 읽을 수 없습니다.",
        ["LocalSecurityRecordMissing"] = "이 잠금 파일의 로컬 보안 기록을 찾을 수 없습니다.",
        ["LocalSecurityRecordReadFailed"] = "로컬 보안 기록을 읽을 수 없습니다.",
        ["SevenZipRequiredForEncryptedArchive"] = "암호 압축파일을 열려면 7-Zip이 필요합니다.",
        ["SevenZipRequiredForNonZip"] = "ZIP 외 형식으로 압축하려면 7-Zip이 필요합니다.",
        ["SevenZipRequiredForPasswordArchive"] = "암호 압축을 만들려면 7-Zip이 필요합니다.",
        ["ExternalCompressing"] = "외부 압축 엔진으로 압축 중",
        ["SevenZipRequiredForAdd"] = "이 형식에 파일을 추가하려면 7-Zip이 필요합니다.",
        ["ExternalAddingFiles"] = "외부 압축 엔진으로 파일 추가 중",
        ["ExternalExtracting"] = "외부 압축 엔진으로 압축 풀기 중",
        ["ExternalEngineRequired"] = "이 압축 형식은 외부 엔진이 필요합니다. 7-Zip 또는 unar를 설치하면 ALZ/EGG/RAR 등도 처리할 수 있습니다.",
        ["AddingFiles"] = "파일 추가 중",
        ["Extracting"] = "압축 풀기 중",
        ["UnsafeArchivePath"] = "압축파일에 안전하지 않은 경로가 포함되어 있습니다."
    };

    public static string GetLanguageCode()
    {
        using var key = Registry.CurrentUser.OpenSubKey(SettingsPath);
        return key?.GetValue("Code") as string ?? "ko-KR";
    }

    public static string Text(string key)
    {
        var code = GetLanguageCode();
        if (Packs.TryGetValue(code, out var pack) && pack.TryGetValue(key, out var value))
        {
            return value;
        }

        if (Packs.TryGetValue("en-US", out var englishPack) && englishPack.TryGetValue(key, out var englishValue))
        {
            return englishValue;
        }

        return key;
    }

    private static void CompleteAllLanguagePacks()
    {
        var requiredKeys = CommonTexts.Keys.Concat(KoreanCommonTexts.Keys).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        foreach (var (code, pack) in Packs)
        {
            if (code.Equals("ko-KR", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var (key, value) in KoreanCommonTexts)
                {
                    pack[key] = value;
                }
            }
            else if (code.Equals("en-US", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var (key, value) in CommonTexts)
                {
                    pack[key] = value;
                }
            }

            foreach (var key in requiredKeys)
            {
                if (pack.ContainsKey(key))
                {
                    continue;
                }

                if (TryDerivedText(key, pack, out var derivedValue))
                {
                    pack[key] = derivedValue;
                }
                else if (CommonTexts.TryGetValue(key, out var commonValue))
                {
                    pack[key] = commonValue;
                }
            }
        }
    }

    private static void ValidateLanguagePacks()
    {
        var requiredKeys = Packs["en-US"].Keys.ToArray();
        foreach (var language in Languages)
        {
            if (!Packs.TryGetValue(language.Code, out var pack))
            {
                throw new InvalidOperationException("Missing language pack: " + language.Code);
            }

            var missing = requiredKeys.Where(key => !pack.ContainsKey(key)).ToArray();
            if (missing.Length > 0)
            {
                throw new InvalidOperationException("Incomplete language pack: " + language.Code + " / " + string.Join(", ", missing));
            }

        }
    }

    private static bool TryDerivedText(string key, Dictionary<string, string> pack, out string value)
    {
        static string P(Dictionary<string, string> pack, string key) => pack.TryGetValue(key, out var value) ? value : key;
        value = key switch
        {
            "CompressionSetupTitle" => P(pack, "NewArchive"),
            "CompressionSetupHeader" => P(pack, "NewArchive"),
            "InputFilesFolders" => P(pack, "ArchiveFile"),
            "AddFolder" => P(pack, "FolderArchive"),
            "RemoveSelected" => P(pack, "Delete"),
            "OutputLocation" => P(pack, "Path"),
            "CompressionFormat" => P(pack, "ArchiveFile"),
            "UsePasswordCompression" => P(pack, "PasswordInput"),
            "ShowPassword" => P(pack, "Open"),
            "CompressionHint" => P(pack, "CompressionCodecManage") + " / 7-Zip",
            "StartCompression" => P(pack, "NewArchive"),
            "SelectFilesToCompress" => P(pack, "NewArchive"),
            "SaveNewArchive" => P(pack, "NewArchive"),
            "AddFilesOrFoldersWarning" => P(pack, "AddFiles"),
            "OutputLocationWarning" => P(pack, "Path"),
            "PasswordCompressionWarning" => P(pack, "PasswordInput"),
            "TarPasswordWarning" => "TAR / ZIP / 7Z",
            "RunModeWindowTitle" => P(pack, "MenuRunMode"),
            "RunModeInfo" => P(pack, "MenuRunMode"),
            "PortableMode" => P(pack, "RunModeShort"),
            "InstallationMode" => P(pack, "RunModeSettings"),
            "InstallPath" => P(pack, "Path"),
            "CopyProgramFiles" => P(pack, "Path"),
            "CreateDesktopShortcut" => P(pack, "RunModeSettings"),
            "CreateStartMenuShortcut" => P(pack, "RunModeSettings"),
            "RegisterExplorerMenu" => P(pack, "RunModeSettings"),
            "AssociateArchiveExtensions" => P(pack, "RunModeSettings"),
            "RegisterProgramsList" => P(pack, "RunModeSettings"),
            "RemoveRegistrationsPortable" => P(pack, "RunModeSettings"),
            "ApplySettings" => P(pack, "RunModeSettings"),
            "Close" => P(pack, "Exit"),
            "SelectInstallPath" => P(pack, "Path"),
            "InstallationModeApplied" => P(pack, "RunModeSettings"),
            "PasswordHelpText" => P(pack, "PasswordHelp"),
            "SupportMessage" => P(pack, "SupportedFormats"),
            "RunModeStatus" => P(pack, "CurrentMode") + ": {0}\n" + P(pack, "Path") + ": {1}\nboxbox: {2}",
            "PortableModeDeleted" => P(pack, "RunModeSettings"),
            "PortableModeScheduled" => P(pack, "RunModeSettings"),
            "PortableModeApplied" => P(pack, "RunModeSettings"),
            "ShortcutDescription" => "boxbox",
            "ExplorerOpen" => P(pack, "OpenArchive"),
            "ExplorerExtract" => P(pack, "Extract"),
            "ExplorerCompressSetup" => P(pack, "NewArchive"),
            "ExplorerCompressZip" => "boxbox ZIP",
            "ExplorerCompress7z" => "boxbox 7Z",
            "ExplorerCompressEach" => P(pack, "NewArchive"),
            "ArchiveFileType" => P(pack, "ArchiveFile"),
            "InstallFolderDeleteFailed" => P(pack, "Delete") + ": " + P(pack, "Path"),
            "InstallFolderDeleteComplete" => P(pack, "Delete") + ": " + P(pack, "Done"),
            "ExplorerMenuRepaired" => P(pack, "RegisterExplorerMenu"),
            "ExplorerMenuTitle" => P(pack, "RegisterExplorerMenu"),
            "AllFilesFilter" => "*.*|*.*",
            "BoxboxLockFilter" => "boxbox (*.bbox)|*.bbox",
            "ArchiveSaveFilter" => P(pack, "ArchiveFile") + " (*.zip;*.7z;*.rar;*.alz;*.egg)|*.zip;*.7z;*.rar;*.alz;*.egg|*.*|*.*",
            "ArchiveCreateFilter" => "ZIP (*.zip)|*.zip|7-Zip (*.7z)|*.7z|TAR (*.tar)|*.tar|*.*|*.*",
            "CodecExecutableFilter" => P(pack, "MenuCodec") + " (*.exe)|*.exe|*.*|*.*",
            "ArchiveOpenFilter" => P(pack, "ArchiveFile") + "|{0}|*.*|*.*",
            "UnsupportedLanguage" => P(pack, "LanguageSettings"),
            "InstallPathRequired" => P(pack, "Path"),
            "InstallPathInsideCurrentFolder" => P(pack, "Path"),
            "ShortcutUnavailable" => P(pack, "RunModeSettings"),
            "ZipBuiltIn" => "ZIP",
            "SevenZipDetected" => "7-Zip",
            "UnarDetected" => "unar",
            "DoubleLockEncrypting" => P(pack, "MakeDoubleLock"),
            "DoubleLockSaved" => P(pack, "MakeDoubleLock") + ": OK",
            "NotBoxboxLockFile" => P(pack, "UnlockDoubleLock"),
            "LockPathMismatch" => P(pack, "Path"),
            "UnlockKeyNotFound" => P(pack, "UnlockDoubleLock"),
            "DoubleLockUnlocking" => P(pack, "UnlockDoubleLock"),
            "DoubleLockUnlocked" => P(pack, "UnlockDoubleLock") + ": OK",
            "LockHeaderReadFailed" => P(pack, "UnlockDoubleLock"),
            "LocalSecurityRecordMissing" => P(pack, "UnlockDoubleLock"),
            "LocalSecurityRecordReadFailed" => P(pack, "UnlockDoubleLock"),
            "SevenZipRequiredForEncryptedArchive" => "7-Zip",
            "SevenZipRequiredForNonZip" => "7-Zip",
            "SevenZipRequiredForPasswordArchive" => "7-Zip",
            "ExternalCompressing" => P(pack, "EngineStatus"),
            "SevenZipRequiredForAdd" => "7-Zip",
            "ExternalAddingFiles" => P(pack, "AddFiles"),
            "ExternalExtracting" => P(pack, "Extract"),
            "ExternalEngineRequired" => P(pack, "EngineStatus"),
            "AddingFiles" => P(pack, "AddFiles"),
            "Extracting" => P(pack, "Extract"),
            "UnsafeArchivePath" => P(pack, "Path"),
            "Compressing" => P(pack, "NewArchive"),
            "CompressionComplete" => P(pack, "NewArchive") + ": {0}",
            "NoArchiveOpen" => P(pack, "OpenArchive"),
            "ArchiveItemsCount" => "{0}: {1:N0}",
            "SelectExtractFolder" => P(pack, "Extract"),
            "ExtractComplete" => P(pack, "Extract") + ": {0}",
            "SelectFilesToAdd" => P(pack, "AddFiles"),
            "FilesAddedComplete" => P(pack, "AddFiles") + ": {0:N0}",
            "SelectItemsToDelete" => P(pack, "Delete"),
            "RemovedFromVisibleList" => P(pack, "DeleteFromList"),
            "SupportedFormatsTitle" => P(pack, "SupportedFormats"),
            "PasswordEmpty" => P(pack, "PasswordClear"),
            "PasswordSet" => P(pack, "PasswordInput"),
            "NoPasswordToCheck" => P(pack, "PasswordCheck"),
            "PasswordCorrect" => P(pack, "PasswordCheck") + ": " + P(pack, "Done"),
            "PasswordIncorrect" => P(pack, "PasswordCheck") + ": " + P(pack, "Error"),
            "PasswordCheckTitle" => P(pack, "PasswordCheck"),
            "PasswordMatch" => P(pack, "PasswordCheck") + ": " + P(pack, "Done"),
            "PasswordMismatch" => P(pack, "PasswordCheck") + ": " + P(pack, "Error"),
            "PasswordCleared" => P(pack, "PasswordClear"),
            "PasswordHelpTitle" => P(pack, "PasswordHelp"),
            "SaveDoubleLockFile" => P(pack, "MakeDoubleLock"),
            "DoubleLockComplete" => P(pack, "MakeDoubleLock") + ": UUID {0}",
            "OpenDoubleLockFile" => P(pack, "UnlockDoubleLock"),
            "EnterDoubleLockKey" => P(pack, "UnlockDoubleLock"),
            "SaveUnlockedArchive" => P(pack, "UnlockDoubleLock"),
            "DoubleLockUnlockComplete" => P(pack, "UnlockDoubleLock") + ": {0}",
            "OpenArchiveFirst" => P(pack, "OpenArchive"),
            "CodecsRescanned" => P(pack, "RescanCodecs"),
            "RunModeChecked" => P(pack, "RunModeSettings"),
            "CompressEach" => P(pack, "NewArchive"),
            "PreparingEachCompression" => P(pack, "NewArchive"),
            "EachCompressionComplete" => P(pack, "NewArchive") + ": {0:N0}",
            "SelectedItems" => P(pack, "DeleteFromList"),
            "ProcessingArchive" => P(pack, "OpenArchive"),
            "ArchivesExtractedComplete" => P(pack, "Extract") + ": {0:N0}",
            "TaskFailed" => P(pack, "Error") + ": {0}",
            "Done" => P(pack, "OK"),
            "DragFilesHint" => P(pack, "NewArchive"),
            "PreparingCurrentFile" => P(pack, "FileList"),
            "CurrentFile" => P(pack, "FileList") + ": {0}",
            "ExternalEngineProcessing" => P(pack, "EngineStatus"),
            "ZipProgressHint" => P(pack, "EngineStatus"),
            "FileProgress" => P(pack, "FileList") + ": {0} / {1}",
            "TotalProgress" => P(pack, "FileList") + ": {0:N0}/{1:N0}, {2} / {3}",
            "ArchivePassword" => P(pack, "MenuPassword"),
            "EnterKnownPassword" => P(pack, "PasswordInput"),
            "DoubleLockKey" => P(pack, "DoubleLockShort"),
            "GeneratedUnlockKeys" => P(pack, "UnlockDoubleLock"),
            "DoubleLockKeysInfo" => P(pack, "UnlockDoubleLock"),
            "CodecWindowTitle" => P(pack, "MenuCodec"),
            "CodecInfo" => P(pack, "MenuCodec"),
            "Codec" => P(pack, "MenuCodec"),
            "Status" => P(pack, "EngineStatus"),
            "Manage" => P(pack, "MenuCodec"),
            "AddCodec" => P(pack, "MenuCodec"),
            "RemoveRegistration" => P(pack, "Delete"),
            "Rescan" => P(pack, "Refresh"),
            "Get7Zip" => "7-Zip",
            "GetUnar" => "unar",
            "Available" => P(pack, "Done"),
            "Missing" => P(pack, "Missing"),
            "Registered" => P(pack, "Done"),
            "AutoDetected" => P(pack, "EngineStatus"),
            "BuiltInOrNotInstalled" => P(pack, "ZipBuiltIn"),
            "SelectCodecExecutable" => P(pack, "MenuCodec"),
            "UnknownCodecQuestion" => P(pack, "MenuCodec") + "?",
            "DownloadOpenFailed" => P(pack, "Error") + ": {0}",
            _ => ""
        };
        return value.Length > 0;
    }

    public static void SetLanguageCode(string code)
    {
        if (!Languages.Any(language => language.Code.Equals(code, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException(Text("UnsupportedLanguage"));
        }

        using var key = Registry.CurrentUser.CreateSubKey(SettingsPath);
        key.SetValue("Code", code, RegistryValueKind.String);
    }

    public static void ApplySavedLanguage()
    {
        ApplyLanguage(GetLanguageCode());
    }

    public static void ApplyLanguage(string code)
    {
        var culture = CultureInfo.GetCultureInfo(code);
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        Thread.CurrentThread.CurrentCulture = culture;
        Thread.CurrentThread.CurrentUICulture = culture;
    }

    private static Dictionary<string, string> Pack(
        string subtitle, string statusReady,
        string menuFile, string newArchive, string folderArchive, string openArchive, string exit,
        string menuWork, string extract, string addFiles, string refreshList, string deleteFromList,
        string menuPassword, string passwordInput, string passwordCheck, string passwordClear, string makeDoubleLock, string unlockDoubleLock, string passwordHelp,
        string menuView, string supportedFormats, string engineStatus, string engineTitle,
        string menuCodec, string compressionCodecManage, string rescanCodecs,
        string menuRunMode, string runModeSettings, string currentMode, string menuSettings, string languageSettings,
        string open, string passwordShort, string doubleLockShort, string unlockShort, string refresh, string delete, string runModeShort,
        string archiveFile, string archivePlaceholder, string browse, string fileList,
        string name, string size, string compressedSize, string modifiedDate, string path, string selectFolderDescription,
        string languageStatus, string languageSaved, string languageSettingsTitle,
        string languageDialogInfo, string ok, string cancel)
    {
        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Subtitle"] = subtitle,
            ["StatusReady"] = statusReady,
            ["MenuFile"] = menuFile,
            ["NewArchive"] = newArchive,
            ["FolderArchive"] = folderArchive,
            ["OpenArchive"] = openArchive,
            ["Exit"] = exit,
            ["MenuWork"] = menuWork,
            ["Extract"] = extract,
            ["AddFiles"] = addFiles,
            ["RefreshList"] = refreshList,
            ["DeleteFromList"] = deleteFromList,
            ["MenuPassword"] = menuPassword,
            ["PasswordInput"] = passwordInput,
            ["PasswordCheck"] = passwordCheck,
            ["PasswordClear"] = passwordClear,
            ["MakeDoubleLock"] = makeDoubleLock,
            ["UnlockDoubleLock"] = unlockDoubleLock,
            ["PasswordHelp"] = passwordHelp,
            ["MenuView"] = menuView,
            ["SupportedFormats"] = supportedFormats,
            ["EngineStatus"] = engineStatus,
            ["EngineTitle"] = engineTitle,
            ["MenuCodec"] = menuCodec,
            ["CompressionCodecManage"] = compressionCodecManage,
            ["RescanCodecs"] = rescanCodecs,
            ["MenuRunMode"] = menuRunMode,
            ["RunModeSettings"] = runModeSettings,
            ["CurrentMode"] = currentMode,
            ["MenuSettings"] = menuSettings,
            ["LanguageSettings"] = languageSettings,
            ["Open"] = open,
            ["PasswordShort"] = passwordShort,
            ["DoubleLockShort"] = doubleLockShort,
            ["UnlockShort"] = unlockShort,
            ["Refresh"] = refresh,
            ["Delete"] = delete,
            ["RunModeShort"] = runModeShort,
            ["ArchiveFile"] = archiveFile,
            ["ArchivePlaceholder"] = archivePlaceholder,
            ["Browse"] = browse,
            ["FileList"] = fileList,
            ["Name"] = name,
            ["Size"] = size,
            ["CompressedSize"] = compressedSize,
            ["ModifiedDate"] = modifiedDate,
            ["Path"] = path,
            ["SelectFolderDescription"] = selectFolderDescription,
            ["LanguageStatus"] = languageStatus,
            ["LanguageSaved"] = languageSaved,
            ["LanguageSettingsTitle"] = languageSettingsTitle,
            ["LanguageDialogInfo"] = languageDialogInfo,
            ["OK"] = ok,
            ["Cancel"] = cancel
            ,
            ["Error"] = "Error",
            ["Missing"] = "Missing"
        };
    }
}

internal sealed class LanguageSettingsDialog : Form
{
    private readonly ListBox languageList = new();
    private readonly Button okButton = new();

    public LanguageOption SelectedLanguage { get; private set; } = LanguageSettingsService.Languages[0];

    public LanguageSettingsDialog(string selectedCode)
    {
        Text = LanguageSettingsService.Text("LanguageSettingsTitle");
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(520, 500);
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Color.FromArgb(246, 248, 251);
        Font = new Font("Segoe UI", 10F);

        var titleLabel = new Label
        {
            Text = LanguageSettingsService.Text("LanguageSettings"),
            Font = new Font("Segoe UI Semibold", 16F, FontStyle.Bold),
            ForeColor = Color.FromArgb(33, 40, 50),
            Location = new Point(22, 18),
            Size = new Size(280, 36)
        };

        var infoLabel = new Label
        {
            Text = LanguageSettingsService.Text("LanguageDialogInfo"),
            ForeColor = Color.FromArgb(83, 93, 108),
            Location = new Point(24, 58),
            Size = new Size(460, 32)
        };

        languageList.Location = new Point(24, 102);
        languageList.Size = new Size(472, 330);
        languageList.IntegralHeight = false;
        foreach (var language in LanguageSettingsService.Languages)
        {
            languageList.Items.Add(language);
        }

        var selected = LanguageSettingsService.Languages.FirstOrDefault(language => language.Code.Equals(selectedCode, StringComparison.OrdinalIgnoreCase))
            ?? LanguageSettingsService.Languages[0];
        languageList.SelectedItem = selected;
        SelectedLanguage = selected;
        languageList.SelectedIndexChanged += (_, _) =>
        {
            if (languageList.SelectedItem is LanguageOption language)
            {
                SelectedLanguage = language;
            }
        };
        languageList.DoubleClick += (_, _) => AcceptSelection();

        okButton.Text = LanguageSettingsService.Text("OK");
        okButton.Location = new Point(330, 450);
        okButton.Size = new Size(76, 32);
        okButton.Click += (_, _) => AcceptSelection();

        var cancelButton = new Button
        {
            Text = LanguageSettingsService.Text("Cancel"),
            Location = new Point(420, 450),
            Size = new Size(76, 32),
            DialogResult = DialogResult.Cancel
        };

        AcceptButton = okButton;
        CancelButton = cancelButton;
        Controls.Add(titleLabel);
        Controls.Add(infoLabel);
        Controls.Add(languageList);
        Controls.Add(okButton);
        Controls.Add(cancelButton);
    }

    private void AcceptSelection()
    {
        if (languageList.SelectedItem is LanguageOption language)
        {
            SelectedLanguage = language;
        }

        DialogResult = DialogResult.OK;
        Close();
    }
}

internal sealed class RunModeManagerDialog : Form
{
    private readonly RadioButton portableModeButton = new();
    private readonly RadioButton installationModeButton = new();
    private readonly TextBox installPathBox = new();
    private readonly CheckBox copyFilesBox = new();
    private readonly CheckBox desktopShortcutBox = new();
    private readonly CheckBox startMenuShortcutBox = new();
    private readonly CheckBox programsListBox = new();
    private readonly CheckBox explorerMenuBox = new();
    private readonly CheckBox fileAssocBox = new();
    private readonly CheckBox removeRegistrationsBox = new();

    public RunModeManagerDialog()
    {
        Text = L("RunModeWindowTitle");
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(680, 470);
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Color.FromArgb(246, 248, 251);
        Font = new Font("Segoe UI", 10F);

        var titleLabel = new Label
        {
            Text = L("MenuRunMode"),
            Font = new Font("Segoe UI Semibold", 16F, FontStyle.Bold),
            ForeColor = Color.FromArgb(33, 40, 50),
            Location = new Point(22, 18),
            Size = new Size(420, 36)
        };

        var infoLabel = new Label
        {
            Text = L("RunModeInfo"),
            ForeColor = Color.FromArgb(83, 93, 108),
            Location = new Point(24, 58),
            Size = new Size(610, 44)
        };

        portableModeButton.Text = L("PortableMode");
        portableModeButton.Location = new Point(28, 112);
        portableModeButton.Size = new Size(150, 28);
        portableModeButton.Checked = !RunModeService.IsInstallationMode();
        portableModeButton.CheckedChanged += (_, _) => UpdateModeState();

        installationModeButton.Text = L("InstallationMode");
        installationModeButton.Location = new Point(190, 112);
        installationModeButton.Size = new Size(180, 28);
        installationModeButton.Checked = RunModeService.IsInstallationMode();
        installationModeButton.CheckedChanged += (_, _) => UpdateModeState();

        var pathLabel = new Label
        {
            Text = L("InstallPath"),
            Location = new Point(28, 156),
            Size = new Size(100, 24),
            ForeColor = Color.FromArgb(33, 40, 50),
            Font = new Font("Segoe UI Semibold", 10F, FontStyle.Bold)
        };

        installPathBox.Location = new Point(28, 184);
        installPathBox.Size = new Size(500, 27);
        installPathBox.Text = RunModeService.GetInstallPath();
        var browseButton = MakeButton(L("Browse"), 546, 182, BrowseInstallPath);

        copyFilesBox.Text = L("CopyProgramFiles");
        copyFilesBox.Location = new Point(32, 232);
        copyFilesBox.Size = new Size(260, 28);
        copyFilesBox.Checked = true;

        desktopShortcutBox.Text = L("CreateDesktopShortcut");
        desktopShortcutBox.Location = new Point(32, 264);
        desktopShortcutBox.Size = new Size(230, 28);
        desktopShortcutBox.Checked = true;

        startMenuShortcutBox.Text = L("CreateStartMenuShortcut");
        startMenuShortcutBox.Location = new Point(32, 296);
        startMenuShortcutBox.Size = new Size(250, 28);
        startMenuShortcutBox.Checked = true;

        explorerMenuBox.Text = L("RegisterExplorerMenu");
        explorerMenuBox.Location = new Point(320, 232);
        explorerMenuBox.Size = new Size(230, 28);
        explorerMenuBox.Checked = true;

        fileAssocBox.Text = L("AssociateArchiveExtensions");
        fileAssocBox.Location = new Point(320, 264);
        fileAssocBox.Size = new Size(230, 28);
        fileAssocBox.Checked = true;

        programsListBox.Text = L("RegisterProgramsList");
        programsListBox.Location = new Point(320, 296);
        programsListBox.Size = new Size(230, 28);
        programsListBox.Checked = true;

        removeRegistrationsBox.Text = L("RemoveRegistrationsPortable");
        removeRegistrationsBox.Location = new Point(32, 348);
        removeRegistrationsBox.Size = new Size(280, 28);
        removeRegistrationsBox.Checked = true;

        var applyButton = MakeButton(L("ApplySettings"), 472, 414, Apply);
        applyButton.Size = new Size(90, 32);
        var closeButton = MakeButton(L("Close"), 574, 414, Close);
        closeButton.Size = new Size(76, 32);

        Controls.Add(titleLabel);
        Controls.Add(infoLabel);
        Controls.Add(portableModeButton);
        Controls.Add(installationModeButton);
        Controls.Add(pathLabel);
        Controls.Add(installPathBox);
        Controls.Add(browseButton);
        Controls.Add(copyFilesBox);
        Controls.Add(desktopShortcutBox);
        Controls.Add(startMenuShortcutBox);
        Controls.Add(explorerMenuBox);
        Controls.Add(fileAssocBox);
        Controls.Add(programsListBox);
        Controls.Add(removeRegistrationsBox);
        Controls.Add(applyButton);
        Controls.Add(closeButton);
        UpdateModeState();
    }

    private static Button MakeButton(string text, int x, int y, Action action)
    {
        var button = new Button
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(92, 30)
        };
        button.Click += (_, _) => action();
        return button;
    }

    private void BrowseInstallPath()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = L("SelectInstallPath"),
            UseDescriptionForTitle = true,
            SelectedPath = Directory.Exists(installPathBox.Text) ? installPathBox.Text : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            installPathBox.Text = Path.Combine(dialog.SelectedPath, "boxbox");
        }
    }

    private void Apply()
    {
        try
        {
            if (installationModeButton.Checked)
            {
                var options = new InstallationOptions(
                    installPathBox.Text.Trim(),
                    copyFilesBox.Checked,
                    desktopShortcutBox.Checked,
                    startMenuShortcutBox.Checked,
                    explorerMenuBox.Checked,
                    fileAssocBox.Checked,
                    programsListBox.Checked);
                RunModeService.ApplyInstallationMode(options);
                MessageBox.Show(this, L("InstallationModeApplied"), "boxbox", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                var result = RunModeService.ApplyPortableMode(removeRegistrationsBox.Checked);
                MessageBox.Show(this, result.Message, "boxbox", MessageBoxButtons.OK, MessageBoxIcon.Information);
                if (result.ExitRequired)
                {
                    if (!string.IsNullOrWhiteSpace(result.DeleteScriptPath))
                    {
                        RunModeService.StartPortableDeleteScript(result.DeleteScriptPath);
                    }

                    BeginInvoke((Action)Application.Exit);
                }
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, L("RunModeWindowTitle"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void UpdateModeState()
    {
        var installation = installationModeButton.Checked;
        installPathBox.Enabled = installation;
        copyFilesBox.Enabled = installation;
        desktopShortcutBox.Enabled = installation;
        startMenuShortcutBox.Enabled = installation;
        explorerMenuBox.Enabled = installation;
        fileAssocBox.Enabled = installation;
        programsListBox.Enabled = installation;
        removeRegistrationsBox.Enabled = !installation;
    }

    private static string L(string key) => LanguageSettingsService.Text(key);
}

internal sealed record InstallationOptions(string InstallPath, bool CopyFiles, bool CreateDesktopShortcut, bool CreateStartMenuShortcut, bool RegisterExplorerMenu, bool AssociateExtensions, bool RegisterProgramsList);

internal sealed record PortableModeResult(string Message, bool ExitRequired, string? DeleteScriptPath = null);

internal sealed record MenuIconSet(string Compress, string Open, string Extract);

internal static class RunModeService
{
    private const string SettingsPath = @"Software\boxbox\RunMode";
    private const string AppProgId = "boxbox.archive";
    private const string UninstallPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\boxbox";
    private const string PreviousDefaultPrefix = "PreviousDefault:";
    private static readonly string[] AssociatedExtensions =
    [
        ".zip", ".zipx", ".z01", ".z02", ".z03", ".z04", ".z05",
        ".7z", ".7z.001", ".001", ".002", ".003",
        ".rar", ".r00", ".r01", ".r02", ".r03", ".rev",
        ".tar", ".tgz", ".tbz", ".tbz2", ".txz", ".tlz", ".tzst", ".taz",
        ".gz", ".gzip", ".bz2", ".bzip2", ".xz", ".lzma", ".lz", ".lzip", ".z", ".zst", ".br", ".lz4",
        ".cab", ".msi", ".msp", ".msu", ".wim", ".swm", ".esd",
        ".iso", ".img", ".ima", ".vhd", ".vhdx", ".vmdk", ".dmg", ".hfs", ".xar",
        ".arj", ".lzh", ".lha", ".ace", ".arc", ".ark", ".pak", ".paq", ".pea", ".zoo",
        ".alz", ".egg", ".bh", ".b1",
        ".rpm", ".deb", ".pkg", ".mpkg", ".cpio", ".cramfs", ".squashfs",
        ".apk", ".aab", ".apks", ".xapk", ".jar", ".war", ".ear", ".nupkg", ".vsix", ".crx", ".xpi",
        ".chm", ".hxs", ".lit",
        ".udf", ".dsk", ".fat", ".ntfs", ".mbr", ".qcow", ".qcow2"
    ];

    public static bool IsInstallationMode()
    {
        using var key = Registry.CurrentUser.OpenSubKey(SettingsPath);
        return string.Equals(key?.GetValue("Mode") as string, "Installation", StringComparison.OrdinalIgnoreCase);
    }

    public static string GetInstallPath()
    {
        using var key = Registry.CurrentUser.OpenSubKey(SettingsPath);
        return key?.GetValue("InstallPath") as string
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "boxbox");
    }

    public static string GetStatus()
    {
        var mode = IsInstallationMode() ? L("InstallationMode") : L("PortableMode");
        return string.Format(L("RunModeStatus"), mode, GetInstallPath(), Application.ExecutablePath);
    }

    public static void ApplyInstallationMode(InstallationOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.InstallPath))
        {
            throw new InvalidOperationException(L("InstallPathRequired"));
        }

        var targetExe = options.CopyFiles ? CopyApplicationFiles(options.InstallPath) : Application.ExecutablePath;
        var icons = EnsureMenuIcons(targetExe);
        if (options.CreateDesktopShortcut)
        {
            CreateDesktopShortcut(targetExe);
        }

        if (options.CreateStartMenuShortcut)
        {
            CreateStartMenuShortcut(targetExe);
        }

        if (options.RegisterExplorerMenu)
        {
            RegisterExplorerMenu(targetExe, icons);
        }

        if (options.AssociateExtensions)
        {
            RegisterFileAssociations(targetExe, icons);
        }

        if (options.RegisterProgramsList)
        {
            RegisterProgramsList(targetExe, options.InstallPath);
        }

        using var key = Registry.CurrentUser.CreateSubKey(SettingsPath);
        key.SetValue("Mode", "Installation", RegistryValueKind.String);
        key.SetValue("InstallPath", options.InstallPath, RegistryValueKind.String);
        key.SetValue("ExecutablePath", targetExe, RegistryValueKind.String);
    }

    public static PortableModeResult ApplyPortableMode(bool removeRegistrations)
    {
        var deleteResult = InstalledDeleteResult.NotNeeded;
        string? deleteScriptPath = null;
        if (removeRegistrations)
        {
            RemoveExplorerMenu();
            RemoveFileAssociations();
            RemoveDesktopShortcut();
            RemoveStartMenuShortcut();
            RemoveProgramsListEntry();
            var deletePlan = RemoveInstalledFilesIfSafe();
            deleteResult = deletePlan.Result;
            deleteScriptPath = deletePlan.DeleteScriptPath;
        }

        Registry.CurrentUser.DeleteSubKeyTree(SettingsPath, throwOnMissingSubKey: false);
        return deleteResult switch
        {
            InstalledDeleteResult.Deleted => new PortableModeResult(L("PortableModeDeleted"), false),
            InstalledDeleteResult.Scheduled => new PortableModeResult(L("PortableModeScheduled"), true, deleteScriptPath),
            _ => new PortableModeResult(L("PortableModeApplied"), false)
        };
    }

    public static void RepairExplorerMenu()
    {
        var targetExe = GetRegisteredExecutablePath();
        var icons = EnsureMenuIcons(targetExe);
        RemoveExplorerMenu();
        RegisterExplorerMenu(targetExe, icons);
    }

    private static string GetRegisteredExecutablePath()
    {
        using var key = Registry.CurrentUser.OpenSubKey(SettingsPath);
        var registered = key?.GetValue("ExecutablePath") as string;
        return !string.IsNullOrWhiteSpace(registered) && File.Exists(registered)
            ? registered
            : Application.ExecutablePath;
    }

    private static string CopyApplicationFiles(string installPath)
    {
        var sourceDir = AppContext.BaseDirectory;
        var targetDir = Path.GetFullPath(installPath);
        var sourceFull = Path.GetFullPath(sourceDir);
        if (targetDir.StartsWith(sourceFull, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(L("InstallPathInsideCurrentFolder"));
        }

        Directory.CreateDirectory(targetDir);
        foreach (var file in Directory.EnumerateFiles(sourceDir, "*", SearchOption.TopDirectoryOnly))
        {
            var targetFile = Path.Combine(targetDir, Path.GetFileName(file));
            File.Copy(file, targetFile, overwrite: true);
        }

        return Path.Combine(targetDir, Path.GetFileName(Application.ExecutablePath));
    }

    private static void CreateDesktopShortcut(string targetExe)
    {
        var shortcutPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "boxbox.lnk");
        CreateShortcut(shortcutPath, targetExe);
    }

    private static void CreateStartMenuShortcut(string targetExe)
    {
        var startMenuPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs", "boxbox");
        Directory.CreateDirectory(startMenuPath);
        var shortcutPath = Path.Combine(startMenuPath, "boxbox.lnk");
        CreateShortcut(shortcutPath, targetExe);
    }

    private static void CreateShortcut(string shortcutPath, string targetExe)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell") ?? throw new InvalidOperationException(L("ShortcutUnavailable"));
        dynamic shell = Activator.CreateInstance(shellType)!;
        dynamic shortcut = shell.CreateShortcut(shortcutPath);
        shortcut.TargetPath = targetExe;
        shortcut.WorkingDirectory = Path.GetDirectoryName(targetExe);
        shortcut.IconLocation = targetExe;
        shortcut.Description = L("ShortcutDescription");
        shortcut.Save();
    }

    private static void RemoveDesktopShortcut()
    {
        var shortcutPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "boxbox.lnk");
        if (File.Exists(shortcutPath))
        {
            File.Delete(shortcutPath);
        }
    }

    private static void RemoveStartMenuShortcut()
    {
        var startMenuPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs", "boxbox");
        var shortcutPath = Path.Combine(startMenuPath, "boxbox.lnk");
        if (File.Exists(shortcutPath))
        {
            File.Delete(shortcutPath);
        }

        if (Directory.Exists(startMenuPath) && Directory.GetFileSystemEntries(startMenuPath).Length == 0)
        {
            Directory.Delete(startMenuPath);
        }
    }

    private static void RegisterProgramsList(string targetExe, string installPath)
    {
        using var key = Registry.CurrentUser.CreateSubKey(UninstallPath);
        key.SetValue("DisplayName", "boxbox", RegistryValueKind.String);
        key.SetValue("DisplayVersion", Application.ProductVersion, RegistryValueKind.String);
        key.SetValue("Publisher", "boxbox", RegistryValueKind.String);
        key.SetValue("InstallLocation", installPath, RegistryValueKind.String);
        key.SetValue("DisplayIcon", targetExe, RegistryValueKind.String);
        key.SetValue("UninstallString", QuoteForProcess(targetExe) + " --portable-mode", RegistryValueKind.String);
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
    }

    private static void RemoveProgramsListEntry()
    {
        Registry.CurrentUser.DeleteSubKeyTree(UninstallPath, throwOnMissingSubKey: false);
    }

    private static MenuIconSet EnsureMenuIcons(string targetExe)
    {
        var directory = Path.GetDirectoryName(targetExe) ?? AppContext.BaseDirectory;
        return new MenuIconSet(
            EnsureGeneratedIcon(Path.Combine(directory, "boxbox-menu-compress.ico"), Color.FromArgb(255, 184, 77), "+"),
            EnsureGeneratedIcon(Path.Combine(directory, "boxbox-menu-open.ico"), Color.FromArgb(88, 166, 255), "O"),
            EnsureGeneratedIcon(Path.Combine(directory, "boxbox-menu-extract.ico"), Color.FromArgb(105, 211, 134), "↓"));
    }

    private static string EnsureGeneratedIcon(string iconPath, Color accent, string mark)
    {
        if (File.Exists(iconPath))
        {
            return iconPath;
        }

        using var bitmap = GeneratedImages.BoxIcon(accent, mark);
        using var icon = Icon.FromHandle(bitmap.GetHicon());
        using var stream = File.Create(iconPath);
        icon.Save(stream);
        return iconPath;
    }

    private static void RegisterExplorerMenu(string targetExe, MenuIconSet icons)
    {
        RegisterFileCompressMenu(@"Software\Classes\*\shell", targetExe, icons.Compress);
        RegisterDirectoryCompressMenu(@"Software\Classes\Directory\shell", targetExe, icons.Compress);
        SetCommand(@"Software\Classes\Directory\Background\shell\boxbox.open", L("ExplorerOpen"), $"\"{targetExe}\"", icons.Open);

        foreach (var extension in AssociatedExtensions)
        {
            SetCommand($@"Software\Classes\SystemFileAssociations\{extension}\shell\boxbox.open", L("ExplorerOpen"), $"\"{targetExe}\" --open \"%1\"", icons.Open, allowMultiSelect: true);
            SetCommand($@"Software\Classes\SystemFileAssociations\{extension}\shell\boxbox.extract", L("ExplorerExtract"), $"\"{targetExe}\" --extract \"%1\"", icons.Extract, allowMultiSelect: true);
        }
    }

    private static void RegisterFileCompressMenu(string rootPath, string targetExe, string iconPath)
    {
        SetCommand(rootPath + @"\boxbox.compress.setup", L("ExplorerCompressSetup"), $"\"{targetExe}\" --compress \"%1\"", iconPath, allowMultiSelect: true);
        SetCommand(rootPath + @"\boxbox.compress.zip", L("ExplorerCompressZip"), $"\"{targetExe}\" --compress-zip \"%1\"", iconPath, allowMultiSelect: true);
        SetCommand(rootPath + @"\boxbox.compress.7z", L("ExplorerCompress7z"), $"\"{targetExe}\" --compress-7z \"%1\"", iconPath, allowMultiSelect: true);
        SetCommand(rootPath + @"\boxbox.compress.each", L("ExplorerCompressEach"), $"\"{targetExe}\" --compress-each \"%1\"", iconPath, allowMultiSelect: true);
    }

    private static void RegisterDirectoryCompressMenu(string rootPath, string targetExe, string iconPath)
    {
        SetCommand(rootPath + @"\boxbox.compress.setup", L("ExplorerCompressSetup"), $"\"{targetExe}\" --compress \"%1\"", iconPath, allowMultiSelect: true);
        SetCommand(rootPath + @"\boxbox.compress.zip", L("ExplorerCompressZip"), $"\"{targetExe}\" --compress-zip \"%1\"", iconPath, allowMultiSelect: true);
        SetCommand(rootPath + @"\boxbox.compress.7z", L("ExplorerCompress7z"), $"\"{targetExe}\" --compress-7z \"%1\"", iconPath, allowMultiSelect: true);
        SetCommand(rootPath + @"\boxbox.compress.each", L("ExplorerCompressEach"), $"\"{targetExe}\" --compress-each \"%1\"", iconPath, allowMultiSelect: true);
    }

    private static void RemoveExplorerMenu()
    {
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\*\shell\boxbox.open", throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\*\shell\boxbox.compress", throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\*\shell\boxbox.compress.setup", throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\*\shell\boxbox.compress.zip", throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\*\shell\boxbox.compress.7z", throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\*\shell\boxbox.compress.each", throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\AllFilesystemObjects\shell\boxbox.compress.setup", throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\AllFilesystemObjects\shell\boxbox.compress.zip", throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\AllFilesystemObjects\shell\boxbox.compress.7z", throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\AllFilesystemObjects\shell\boxbox.compress.each", throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\AllFilesystemObjects\shell\boxbox.compress.custom", throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\Directory\shell\boxbox.compress", throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\Directory\shell\boxbox.compress.setup", throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\Directory\shell\boxbox.compress.zip", throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\Directory\shell\boxbox.compress.7z", throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\Directory\shell\boxbox.compress.each", throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\Directory\Background\shell\boxbox.open", throwOnMissingSubKey: false);
        foreach (var extension in AssociatedExtensions)
        {
            Registry.CurrentUser.DeleteSubKeyTree($@"Software\Classes\SystemFileAssociations\{extension}\shell\boxbox.open", throwOnMissingSubKey: false);
            Registry.CurrentUser.DeleteSubKeyTree($@"Software\Classes\SystemFileAssociations\{extension}\shell\boxbox.extract", throwOnMissingSubKey: false);
        }
    }

    private static void RegisterFileAssociations(string targetExe, MenuIconSet icons)
    {
        using (var progId = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + AppProgId))
        {
            progId.SetValue("", L("ArchiveFileType"), RegistryValueKind.String);
        }
        SetCommand(@"Software\Classes\" + AppProgId + @"\shell\open", L("ExplorerOpen"), $"\"{targetExe}\" --open \"%1\"", icons.Open, allowMultiSelect: true);
        SetCommand(@"Software\Classes\" + AppProgId + @"\shell\extract", L("ExplorerExtract"), $"\"{targetExe}\" --extract \"%1\"", icons.Extract, allowMultiSelect: true);

        foreach (var extension in AssociatedExtensions)
        {
            using var extKey = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + extension);
            BackupPreviousDefault(extension, extKey.GetValue("") as string);
            extKey.SetValue("", AppProgId, RegistryValueKind.String);
            using var openWith = extKey.CreateSubKey("OpenWithProgids");
            openWith.SetValue(AppProgId, Array.Empty<byte>(), RegistryValueKind.None);
        }
    }

    private static void RemoveFileAssociations()
    {
        foreach (var extension in AssociatedExtensions)
        {
            using var extKey = Registry.CurrentUser.OpenSubKey(@"Software\Classes\" + extension, writable: true);
            if (extKey is null)
            {
                continue;
            }

            if (string.Equals(extKey.GetValue("") as string, AppProgId, StringComparison.OrdinalIgnoreCase))
            {
                var previous = GetPreviousDefault(extension);
                if (string.IsNullOrEmpty(previous))
                {
                    extKey.DeleteValue("", throwOnMissingValue: false);
                }
                else
                {
                    extKey.SetValue("", previous, RegistryValueKind.String);
                }
            }
            using var openWith = extKey.OpenSubKey("OpenWithProgids", writable: true);
            openWith?.DeleteValue(AppProgId, throwOnMissingValue: false);
        }

        Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\" + AppProgId, throwOnMissingSubKey: false);
    }

    private static (InstalledDeleteResult Result, string? DeleteScriptPath) RemoveInstalledFilesIfSafe()
    {
        var installPath = GetInstallPath();
        if (string.IsNullOrWhiteSpace(installPath) || !Directory.Exists(installPath))
        {
            return (InstalledDeleteResult.NotNeeded, null);
        }

        var installFull = Path.GetFullPath(installPath);
        var currentFull = Path.GetFullPath(AppContext.BaseDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (installFull.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Equals(currentFull, StringComparison.OrdinalIgnoreCase))
        {
            return (InstalledDeleteResult.Scheduled, CreateDeleteAfterExitScript(installFull));
        }

        var installExe = Path.Combine(installFull, Path.GetFileName(Application.ExecutablePath));
        if (!File.Exists(installExe) || !Path.GetFileName(installExe).Equals("boxbox.exe", StringComparison.OrdinalIgnoreCase))
        {
            return (InstalledDeleteResult.NotNeeded, null);
        }

        var root = Path.GetPathRoot(installFull);
        if (string.IsNullOrEmpty(root) || installFull.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Equals(root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
        {
            return (InstalledDeleteResult.NotNeeded, null);
        }

        Directory.Delete(installFull, recursive: true);
        return (InstalledDeleteResult.Deleted, null);
    }

    private static string CreateDeleteAfterExitScript(string installFull)
    {
        var scriptPath = Path.Combine(Path.GetTempPath(), "boxbox-remove-install-" + Guid.NewGuid().ToString("N") + ".vbs");
        var escapedPath = EscapeVbsString(installFull);
        var deleteFailed = EscapeVbsString(L("InstallFolderDeleteFailed"));
        var deleteComplete = EscapeVbsString(L("InstallFolderDeleteComplete"));
        var script = "Option Explicit\r\n" +
                     "Dim target, selfPath, fso, errorMessage\r\n" +
                     "target = \"" + escapedPath + "\"\r\n" +
                     "selfPath = WScript.ScriptFullName\r\n" +
                     "WScript.Sleep 3000\r\n" +
                     "Set fso = CreateObject(\"Scripting.FileSystemObject\")\r\n" +
                     "On Error Resume Next\r\n" +
                     "If fso.FolderExists(target) Then\r\n" +
                     "  fso.DeleteFolder target, True\r\n" +
                     "End If\r\n" +
                     "If Err.Number <> 0 Then\r\n" +
                     "  errorMessage = Err.Description\r\n" +
                     "  Err.Clear\r\n" +
                     "End If\r\n" +
                     "On Error GoTo 0\r\n" +
                     "If fso.FolderExists(target) Then\r\n" +
                     "  MsgBox \"" + deleteFailed + "\" & vbCrLf & target & vbCrLf & errorMessage, vbExclamation, \"boxbox\"\r\n" +
                     "Else\r\n" +
                     "  MsgBox \"" + deleteComplete + "\" & vbCrLf & target, vbInformation, \"boxbox\"\r\n" +
                     "End If\r\n" +
                     "On Error Resume Next\r\n" +
                     "fso.DeleteFile selfPath, True\r\n";
        File.WriteAllText(scriptPath, script, Encoding.Unicode);
        return scriptPath;
    }

    public static void StartPortableDeleteScript(string scriptPath)
    {
        if (!File.Exists(scriptPath))
        {
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = "wscript.exe",
            Arguments = QuoteForProcess(scriptPath),
            UseShellExecute = true,
            Verb = "runas"
        });
    }

    private static string EscapeVbsString(string value)
    {
        return value.Replace("\"", "\"\"");
    }

    private static string QuoteForProcess(string value)
    {
        return "\"" + value.Replace("\"", "\\\"") + "\"";
    }

    private static string L(string key) => LanguageSettingsService.Text(key);

    private enum InstalledDeleteResult
    {
        NotNeeded,
        Deleted,
        Scheduled
    }

    private static void BackupPreviousDefault(string extension, string? value)
    {
        using var key = Registry.CurrentUser.CreateSubKey(SettingsPath);
        key.SetValue(PreviousDefaultPrefix + extension, value ?? "", RegistryValueKind.String);
    }

    private static string? GetPreviousDefault(string extension)
    {
        using var key = Registry.CurrentUser.OpenSubKey(SettingsPath);
        return key?.GetValue(PreviousDefaultPrefix + extension) as string;
    }

    private static void SetCommand(string keyPath, string title, string command, string iconPath, bool allowMultiSelect = false)
    {
        using var key = Registry.CurrentUser.CreateSubKey(keyPath);
        key.SetValue("", title, RegistryValueKind.String);
        key.SetValue("Icon", iconPath, RegistryValueKind.String);
        if (allowMultiSelect)
        {
            key.SetValue("MultiSelectModel", "Player", RegistryValueKind.String);
        }
        using var commandKey = key.CreateSubKey("command");
        commandKey.SetValue("", command, RegistryValueKind.String);
    }
}

internal static class CommandLineDirectRunner
{
    public static bool TryRunMaintenance(string[] args)
    {
        var command = args.FirstOrDefault(arg => arg.StartsWith("--", StringComparison.Ordinal));
        if (command == "--repair-explorer-menu")
        {
            try
            {
                RunModeService.RepairExplorerMenu();
                MessageBox.Show(LanguageSettingsService.Text("ExplorerMenuRepaired"), LanguageSettingsService.Text("ExplorerMenuTitle"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, LanguageSettingsService.Text("ExplorerMenuTitle"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            return true;
        }

        return false;
    }
}

internal sealed record CodecStatus(string Name, string? Path, bool IsAvailable, bool IsCustom);

internal static class CodecRegistry
{
    private const string RegistryPath = @"Software\boxbox\Codecs";
    private const string PathsValueName = "CustomPaths";

    public static IReadOnlyList<string> GetCustomPaths()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RegistryPath);
        return (key?.GetValue(PathsValueName) as string[] ?? [])
            .Where(File.Exists)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public static void AddCustomPath(string path)
    {
        var paths = GetCustomPaths().Append(path).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        using var key = Registry.CurrentUser.CreateSubKey(RegistryPath);
        key.SetValue(PathsValueName, paths, RegistryValueKind.MultiString);
    }

    public static void RemoveCustomPath(string path)
    {
        var paths = GetCustomPaths().Where(item => !item.Equals(path, StringComparison.OrdinalIgnoreCase)).ToArray();
        using var key = Registry.CurrentUser.CreateSubKey(RegistryPath);
        key.SetValue(PathsValueName, paths, RegistryValueKind.MultiString);
    }

    public static IReadOnlyList<CodecStatus> GetCodecStatus()
    {
        var customPaths = GetCustomPaths();
        var statuses = new List<CodecStatus>
        {
            new(LanguageSettingsService.Text("ZipBuiltIn"), "System.IO.Compression", true, false)
        };

        AddExternalStatus(statuses, "7-Zip", ["7z.exe", "7zz.exe", "7za.exe"], customPaths);
        AddExternalStatus(statuses, "unar", ["unar.exe"], customPaths);
        foreach (var path in customPaths)
        {
            if (!statuses.Any(status => status.Path?.Equals(path, StringComparison.OrdinalIgnoreCase) == true))
            {
                statuses.Add(new(Path.GetFileNameWithoutExtension(path), path, File.Exists(path), true));
            }
        }

        return statuses;
    }

    private static void AddExternalStatus(List<CodecStatus> statuses, string name, IReadOnlyList<string> executableNames, IReadOnlyList<string> customPaths)
    {
        var custom = customPaths.FirstOrDefault(path => executableNames.Contains(Path.GetFileName(path), StringComparer.OrdinalIgnoreCase));
        if (custom is not null)
        {
            statuses.Add(new(name, custom, File.Exists(custom), true));
            return;
        }

        var detected = ArchiveEngine.FindToolPath(executableNames);
        statuses.Add(new(name, detected, detected is not null, false));
    }
}

internal sealed record SecureBoxLockResult(Guid Uuid, IReadOnlyList<string> Keys);

internal sealed class SecureBoxService
{
    private const string Magic = "BOXBOX2FA1";
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const string RegistryPath = @"Software\boxbox\SecurityCards";

    public SecureBoxLockResult LockArchive(string sourceArchivePath, string securePath, IProgress<ArchiveProgress>? progress)
    {
        var uuid = Guid.NewGuid();
        var keys = Enumerable.Range(0, 5).Select(_ => MakeUserKey()).ToArray();
        var deviceSecret = RandomNumberGenerator.GetBytes(32);
        var contentKey = RandomNumberGenerator.GetBytes(32);
        var sourceBytes = File.ReadAllBytes(sourceArchivePath);
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var encrypted = new byte[sourceBytes.Length];
        var tag = new byte[TagSize];

        progress?.Report(new ArchiveProgress(T("DoubleLockEncrypting"), Path.GetFileName(sourceArchivePath), 0, sourceBytes.Length, 0, sourceBytes.Length, 1, 1, false));
        using (var aes = new AesGcm(contentKey, TagSize))
        {
            aes.Encrypt(nonce, sourceBytes, encrypted, tag, Encoding.UTF8.GetBytes(uuid.ToString("N")));
        }

        var header = new SecureBoxHeader(
            Magic,
            1,
            uuid,
            Path.GetFileName(sourceArchivePath),
            Path.GetExtension(sourceArchivePath),
            Convert.ToBase64String(nonce),
            Convert.ToBase64String(tag));

        WriteSecureFile(securePath, header, encrypted);
        SaveSecurityCard(uuid, securePath, deviceSecret, contentKey, keys);
        progress?.Report(new ArchiveProgress(T("DoubleLockSaved"), Path.GetFileName(securePath), sourceBytes.Length, sourceBytes.Length, sourceBytes.Length, sourceBytes.Length, 1, 1, false));
        return new SecureBoxLockResult(uuid, keys);
    }

    public void UnlockArchive(string securePath, string outputArchivePath, string userKey, IProgress<ArchiveProgress>? progress)
    {
        var (header, encrypted) = ReadSecureFile(securePath);
        if (!string.Equals(header.Magic, Magic, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(T("NotBoxboxLockFile"));
        }

        var card = LoadSecurityCard(header.Uuid);
        var fullSecurePath = Path.GetFullPath(securePath);
        if (!string.Equals(card.RegisteredPath, fullSecurePath, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(T("LockPathMismatch"));
        }

        if (!card.KeyHashes.Contains(HashUserKey(userKey), StringComparer.Ordinal))
        {
            throw new InvalidOperationException(T("UnlockKeyNotFound"));
        }

        var decrypted = new byte[encrypted.Length];
        progress?.Report(new ArchiveProgress(T("DoubleLockUnlocking"), Path.GetFileName(securePath), 0, encrypted.Length, 0, encrypted.Length, 1, 1, false));
        using (var aes = new AesGcm(card.ContentKey, TagSize))
        {
            aes.Decrypt(Convert.FromBase64String(header.Nonce), encrypted, Convert.FromBase64String(header.Tag), decrypted, Encoding.UTF8.GetBytes(header.Uuid.ToString("N")));
        }

        File.WriteAllBytes(outputArchivePath, decrypted);
        progress?.Report(new ArchiveProgress(T("DoubleLockUnlocked"), Path.GetFileName(outputArchivePath), encrypted.Length, encrypted.Length, encrypted.Length, encrypted.Length, 1, 1, false));
    }

    private static void WriteSecureFile(string path, SecureBoxHeader header, byte[] encrypted)
    {
        var headerBytes = JsonSerializer.SerializeToUtf8Bytes(header);
        using var stream = File.Create(path);
        using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        writer.Write(Encoding.ASCII.GetBytes(Magic));
        writer.Write(headerBytes.Length);
        writer.Write(headerBytes);
        writer.Write(encrypted);
    }

    private static (SecureBoxHeader Header, byte[] Encrypted) ReadSecureFile(string path)
    {
        using var stream = File.OpenRead(path);
        using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        var magic = Encoding.ASCII.GetString(reader.ReadBytes(Magic.Length));
        if (!string.Equals(magic, Magic, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(T("NotBoxboxLockFile"));
        }

        var headerLength = reader.ReadInt32();
        var header = JsonSerializer.Deserialize<SecureBoxHeader>(reader.ReadBytes(headerLength))
            ?? throw new InvalidOperationException(T("LockHeaderReadFailed"));
        var encrypted = reader.ReadBytes((int)(stream.Length - stream.Position));
        return (header, encrypted);
    }

    private static void SaveSecurityCard(Guid uuid, string securePath, byte[] deviceSecret, byte[] contentKey, IReadOnlyList<string> keys)
    {
        var card = new SecureBoxCard(
            uuid,
            Path.GetFullPath(securePath),
            deviceSecret,
            contentKey,
            keys.Select(HashUserKey).ToArray(),
            DateTimeOffset.UtcNow);
        var json = JsonSerializer.SerializeToUtf8Bytes(card);
        var protectedBytes = ProtectedData.Protect(json, Encoding.UTF8.GetBytes(uuid.ToString("N")), DataProtectionScope.CurrentUser);
        using var key = Registry.CurrentUser.CreateSubKey(RegistryPath);
        key.SetValue(uuid.ToString("N"), Convert.ToBase64String(protectedBytes), RegistryValueKind.String);
    }

    private static SecureBoxCard LoadSecurityCard(Guid uuid)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RegistryPath);
        var value = key?.GetValue(uuid.ToString("N")) as string;
        if (string.IsNullOrEmpty(value))
        {
            throw new InvalidOperationException(T("LocalSecurityRecordMissing"));
        }

        var protectedBytes = Convert.FromBase64String(value);
        var json = ProtectedData.Unprotect(protectedBytes, Encoding.UTF8.GetBytes(uuid.ToString("N")), DataProtectionScope.CurrentUser);
        return JsonSerializer.Deserialize<SecureBoxCard>(json)
            ?? throw new InvalidOperationException(T("LocalSecurityRecordReadFailed"));
    }

    private static string HashUserKey(string key)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key.Trim())));
    }

    private static string MakeUserKey()
    {
        return Base64Url(RandomNumberGenerator.GetBytes(18));
    }

    private static string Base64Url(byte[] bytes)
    {
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    private static string T(string key) => LanguageSettingsService.Text(key);

    private sealed record SecureBoxHeader(string Magic, int Version, Guid Uuid, string OriginalName, string OriginalExtension, string Nonce, string Tag);

    private sealed record SecureBoxCard(Guid Uuid, string RegisteredPath, byte[] DeviceSecret, byte[] ContentKey, string[] KeyHashes, DateTimeOffset CreatedUtc);
}

internal sealed class ArchiveEngine
{
    private static readonly string[] ArchiveExtensions =
    [
        ".zip", ".zipx", ".z01", ".z02", ".z03", ".z04", ".z05",
        ".7z", ".7z.001", ".001", ".002", ".003",
        ".rar", ".r00", ".r01", ".r02", ".r03", ".rev",
        ".tar", ".tgz", ".tbz", ".tbz2", ".txz", ".tlz", ".tzst", ".taz",
        ".gz", ".gzip", ".bz2", ".bzip2", ".xz", ".lzma", ".lz", ".lzip", ".z", ".zst", ".br", ".lz4",
        ".cab", ".msi", ".msp", ".msu", ".wim", ".swm", ".esd",
        ".iso", ".img", ".ima", ".vhd", ".vhdx", ".vmdk", ".dmg", ".hfs", ".xar",
        ".arj", ".lzh", ".lha", ".ace", ".arc", ".ark", ".pak", ".paq", ".pea", ".zoo",
        ".alz", ".egg", ".bh", ".b1",
        ".rpm", ".deb", ".pkg", ".mpkg", ".cpio", ".cramfs", ".squashfs",
        ".apk", ".aab", ".apks", ".xapk", ".jar", ".war", ".ear", ".nupkg", ".vsix", ".crx", ".xpi",
        ".chm", ".hxs", ".lit",
        ".udf", ".dsk", ".fat", ".ntfs", ".mbr", ".qcow", ".qcow2"
    ];

    private readonly string? sevenZipPath;
    private readonly string? unarPath;

    public ArchiveEngine()
    {
        sevenZipPath = FindTool("7z.exe", "7zz.exe", "7za.exe");
        unarPath = FindTool("unar.exe");
    }

    public static string OpenFilter => LanguageSettingsService.Text("ArchiveOpenFilter").Replace("{0}", string.Join(";", ArchiveExtensions.Select(ext => "*" + ext)));

    public static string SupportMessage => LanguageSettingsService.Text("SupportMessage");

    public string EngineStatus
    {
        get
        {
            var engines = new List<string> { T("ZipBuiltIn") };
            if (sevenZipPath is not null)
            {
                engines.Add(T("SevenZipDetected"));
            }
            if (unarPath is not null)
            {
                engines.Add(T("UnarDetected"));
            }
            return string.Join(" · ", engines);
        }
    }

    public static bool LooksLikeArchive(string path) => ArchiveExtensions.Contains(Path.GetExtension(path).ToLowerInvariant());

    public IReadOnlyList<ArchiveEntryInfo> List(string archivePath, string? password = null)
    {
        if (IsZip(archivePath) && string.IsNullOrEmpty(password))
        {
            using var archive = ZipFile.OpenRead(archivePath);
            return archive.Entries
                .Where(entry => !string.IsNullOrEmpty(entry.Name))
                .Select(entry => new ArchiveEntryInfo(entry.Name, entry.FullName, entry.Length, entry.CompressedLength, entry.LastWriteTime))
                .ToList();
        }

        if (sevenZipPath is not null)
        {
            var output = RunProcess(sevenZipPath, $"l -ba -slt {PasswordArgument(password)} {Quote(archivePath)}");
            return ParseSevenZipList(output);
        }

        if (!string.IsNullOrEmpty(password))
        {
            throw new InvalidOperationException(T("SevenZipRequiredForEncryptedArchive"));
        }

        return
        [
            new ArchiveEntryInfo(Path.GetFileName(archivePath), archivePath, new FileInfo(archivePath).Length, new FileInfo(archivePath).Length, File.GetLastWriteTime(archivePath))
        ];
    }

    public void Create(string archivePath, IReadOnlyList<string> inputPaths, string? password = null, IProgress<ArchiveProgress>? progress = null)
    {
        if (IsZip(archivePath) && string.IsNullOrEmpty(password))
        {
            CreateZip(archivePath, inputPaths, progress);
            return;
        }

        if (sevenZipPath is null)
        {
            throw new InvalidOperationException(string.IsNullOrEmpty(password) ? T("SevenZipRequiredForNonZip") : T("SevenZipRequiredForPasswordArchive"));
        }

        progress?.Report(new ArchiveProgress(T("ExternalCompressing"), Path.GetFileName(archivePath), 0, 0, 0, 0, 0, 0, true));
        RunProcess(sevenZipPath, $"a -y {PasswordArgument(password)} {EncryptionArgument(archivePath, password)} {Quote(archivePath)} {string.Join(" ", inputPaths.Select(Quote))}");
    }

    public void Add(string archivePath, IReadOnlyList<string> inputPaths, string? password = null, IProgress<ArchiveProgress>? progress = null)
    {
        if (IsZip(archivePath) && sevenZipPath is null && string.IsNullOrEmpty(password))
        {
            AddToZip(archivePath, inputPaths, progress);
            return;
        }

        if (sevenZipPath is null)
        {
            throw new InvalidOperationException(T("SevenZipRequiredForAdd"));
        }

        progress?.Report(new ArchiveProgress(T("ExternalAddingFiles"), Path.GetFileName(archivePath), 0, 0, 0, 0, 0, 0, true));
        RunProcess(sevenZipPath, $"a -y {PasswordArgument(password)} {EncryptionArgument(archivePath, password)} {Quote(archivePath)} {string.Join(" ", inputPaths.Select(Quote))}");
    }

    public void Extract(string archivePath, string destinationPath, string? password = null, IProgress<ArchiveProgress>? progress = null)
    {
        Directory.CreateDirectory(destinationPath);
        if (IsZip(archivePath) && string.IsNullOrEmpty(password))
        {
            ExtractZip(archivePath, destinationPath, progress);
            return;
        }

        if (sevenZipPath is not null)
        {
            progress?.Report(new ArchiveProgress(T("ExternalExtracting"), Path.GetFileName(archivePath), 0, 0, 0, 0, 0, 0, true));
            RunProcess(sevenZipPath, $"x -y {PasswordArgument(password)} {Quote(archivePath)} -o{Quote(destinationPath)}");
            return;
        }

        if (unarPath is not null)
        {
            progress?.Report(new ArchiveProgress(T("ExternalExtracting"), Path.GetFileName(archivePath), 0, 0, 0, 0, 0, 0, true));
            RunProcess(unarPath, $"{UnarPasswordArgument(password)} -o {Quote(destinationPath)} {Quote(archivePath)}");
            return;
        }

        throw new InvalidOperationException(T("ExternalEngineRequired"));
    }

    public bool TestPassword(string archivePath, string? password)
    {
        if (string.IsNullOrEmpty(password))
        {
            return false;
        }

        if (sevenZipPath is not null)
        {
            try
            {
                RunProcess(sevenZipPath, $"t -y {PasswordArgument(password)} {Quote(archivePath)}");
                return true;
            }
            catch
            {
                return false;
            }
        }

        if (IsZip(archivePath))
        {
            try
            {
                using var archive = ZipFile.OpenRead(archivePath);
                var entry = archive.Entries.FirstOrDefault(item => !string.IsNullOrEmpty(item.Name));
                if (entry is null)
                {
                    return true;
                }

                using var source = entry.Open();
                var buffer = new byte[1];
                _ = source.ReadByte();
                return true;
            }
            catch
            {
                return false;
            }
        }

        return false;
    }

    private static void CreateZip(string archivePath, IReadOnlyList<string> inputPaths, IProgress<ArchiveProgress>? progress)
    {
        if (File.Exists(archivePath))
        {
            File.Delete(archivePath);
        }

        var files = ExpandInputFiles(inputPaths).ToList();
        var totalBytes = files.Sum(file => file.Length);
        var completedBytes = 0L;

        using var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create);
        for (var index = 0; index < files.Count; index++)
        {
            var file = files[index];
            var entry = archive.CreateEntry(file.EntryName, CompressionLevel.Optimal);
            using var source = File.OpenRead(file.FullPath);
            using var target = entry.Open();
            completedBytes += CopyWithProgress(source, target, file.EntryName, file.Length, completedBytes, totalBytes, index + 1, files.Count, T("Compressing"), progress);
        }
    }

    private static void AddToZip(string archivePath, IReadOnlyList<string> inputPaths, IProgress<ArchiveProgress>? progress)
    {
        var files = ExpandInputFiles(inputPaths).ToList();
        var totalBytes = files.Sum(file => file.Length);
        var completedBytes = 0L;

        using var archive = ZipFile.Open(archivePath, ZipArchiveMode.Update);
        for (var index = 0; index < files.Count; index++)
        {
            var file = files[index];
            archive.GetEntry(file.EntryName)?.Delete();
            var entry = archive.CreateEntry(file.EntryName, CompressionLevel.Optimal);
            using var source = File.OpenRead(file.FullPath);
            using var target = entry.Open();
            completedBytes += CopyWithProgress(source, target, file.EntryName, file.Length, completedBytes, totalBytes, index + 1, files.Count, T("AddingFiles"), progress);
        }
    }

    private static void ExtractZip(string archivePath, string destinationPath, IProgress<ArchiveProgress>? progress)
    {
        using var archive = ZipFile.OpenRead(archivePath);
        var entries = archive.Entries.Where(entry => !string.IsNullOrEmpty(entry.Name)).ToList();
        var totalBytes = entries.Sum(entry => entry.Length);
        var completedBytes = 0L;

        for (var index = 0; index < entries.Count; index++)
        {
            var entry = entries[index];
            var targetPath = Path.GetFullPath(Path.Combine(destinationPath, entry.FullName));
            var root = Path.GetFullPath(destinationPath);
            if (!targetPath.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(T("UnsafeArchivePath"));
            }

            Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);
            using var source = entry.Open();
            using var target = File.Create(targetPath);
            completedBytes += CopyWithProgress(source, target, entry.FullName, entry.Length, completedBytes, totalBytes, index + 1, entries.Count, T("Extracting"), progress);
            File.SetLastWriteTime(targetPath, entry.LastWriteTime.LocalDateTime);
        }
    }

    private static long CopyWithProgress(
        Stream source,
        Stream target,
        string name,
        long fileBytes,
        long completedBefore,
        long totalBytes,
        int index,
        int totalFiles,
        string message,
        IProgress<ArchiveProgress>? progress)
    {
        var buffer = new byte[1024 * 128];
        var current = 0L;
        progress?.Report(new ArchiveProgress(message, name, current, fileBytes, completedBefore, totalBytes, index, totalFiles, false));
        while (true)
        {
            var read = source.Read(buffer, 0, buffer.Length);
            if (read == 0)
            {
                break;
            }

            target.Write(buffer, 0, read);
            current += read;
            progress?.Report(new ArchiveProgress(message, name, current, fileBytes, completedBefore + current, totalBytes, index, totalFiles, false));
        }

        return current;
    }

    private static IEnumerable<PendingArchiveFile> ExpandInputFiles(IReadOnlyList<string> inputPaths)
    {
        foreach (var path in inputPaths)
        {
            if (File.Exists(path))
            {
                yield return new PendingArchiveFile(path, Path.GetFileName(path), new FileInfo(path).Length);
            }
            else if (Directory.Exists(path))
            {
                var root = new DirectoryInfo(path);
                foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
                {
                    var relative = Path.Combine(root.Name, Path.GetRelativePath(path, file));
                    yield return new PendingArchiveFile(file, relative, new FileInfo(file).Length);
                }
            }
        }
    }

    private static List<ArchiveEntryInfo> ParseSevenZipList(string output)
    {
        var entries = new List<ArchiveEntryInfo>();
        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var rawLine in output.Split(["\r\n", "\n"], StringSplitOptions.None))
        {
            var line = rawLine.Trim();
            if (line.Length == 0)
            {
                AddCurrent();
                continue;
            }

            var separator = line.IndexOf(" = ", StringComparison.Ordinal);
            if (separator > 0)
            {
                fields[line[..separator]] = line[(separator + 3)..];
            }
        }
        AddCurrent();
        return entries;

        void AddCurrent()
        {
            if (!fields.TryGetValue("Path", out var path) || fields.TryGetValue("Folder", out var folder) && folder.Equals("+", StringComparison.Ordinal))
            {
                fields.Clear();
                return;
            }

            var name = Path.GetFileName(path);
            _ = long.TryParse(fields.GetValueOrDefault("Size"), out var size);
            _ = long.TryParse(fields.GetValueOrDefault("Packed Size"), out var packedSize);
            DateTimeOffset? modified = DateTimeOffset.TryParse(fields.GetValueOrDefault("Modified"), out var date) ? date : null;
            entries.Add(new ArchiveEntryInfo(name, path, size, packedSize, modified));
            fields.Clear();
        }
    }

    public static string? FindToolPath(IReadOnlyList<string> names)
    {
        foreach (var customPath in CodecRegistry.GetCustomPaths())
        {
            if (names.Contains(Path.GetFileName(customPath), StringComparer.OrdinalIgnoreCase) && File.Exists(customPath))
            {
                return customPath;
            }
        }

        var paths = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Concat([
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) + "\\7-Zip",
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) + "\\7-Zip"
            ]);

        foreach (var dir in paths)
        {
            foreach (var name in names)
            {
                var candidate = Path.Combine(dir.Trim(), name);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }
        return null;
    }

    private static string? FindTool(params string[] names) => FindToolPath(names);

    private static string RunProcess(string fileName, string arguments)
    {
        var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            }
        };
        process.Start();
        var output = process.StandardOutput.ReadToEnd();
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(error) ? output : error);
        }

        return output;
    }

    private static bool IsZip(string path) => Path.GetExtension(path).Equals(".zip", StringComparison.OrdinalIgnoreCase);

    private static string PasswordArgument(string? password) => string.IsNullOrEmpty(password) ? "" : "-p" + QuotePassword(password);

    private static string UnarPasswordArgument(string? password) => string.IsNullOrEmpty(password) ? "" : "-password " + Quote(password);

    private static string EncryptionArgument(string archivePath, string? password)
    {
        if (string.IsNullOrEmpty(password))
        {
            return "";
        }

        return IsZip(archivePath) ? "-mem=AES256" : "-mhe=on";
    }

    private static string QuotePassword(string value)
    {
        return "\"" + value.Replace("\"", "\\\"") + "\"";
    }

    private static string Quote(string value) => "\"" + value.Replace("\"", "\\\"") + "\"";

    private static string T(string key) => LanguageSettingsService.Text(key);

    private sealed record PendingArchiveFile(string FullPath, string EntryName, long Length);
}

internal static class GeneratedImages
{
    public static Bitmap BoxIcon(Color accent, string mark)
    {
        var bitmap = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bitmap);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        using var shadow = new SolidBrush(Color.FromArgb(45, 0, 0, 0));
        g.FillEllipse(shadow, 6, 25, 20, 4);

        var top = Lighten(accent, 0.35f);
        var side = Darken(accent, 0.18f);
        using var topBrush = new SolidBrush(top);
        using var frontBrush = new SolidBrush(accent);
        using var sideBrush = new SolidBrush(side);
        using var linePen = new Pen(Color.FromArgb(125, 80, 60, 35), 1.2f);

        PointF[] topFace = [new(7, 9), new(16, 4), new(25, 9), new(16, 14)];
        PointF[] leftFace = [new(7, 9), new(16, 14), new(16, 27), new(7, 21)];
        PointF[] rightFace = [new(25, 9), new(16, 14), new(16, 27), new(25, 21)];
        g.FillPolygon(topBrush, topFace);
        g.FillPolygon(frontBrush, leftFace);
        g.FillPolygon(sideBrush, rightFace);
        g.DrawPolygon(linePen, topFace);
        g.DrawPolygon(linePen, leftFace);
        g.DrawPolygon(linePen, rightFace);

        using var tape = new SolidBrush(Color.FromArgb(245, 239, 201));
        g.FillPolygon(tape, [new PointF(14, 5), new PointF(18, 5), new PointF(18, 13), new PointF(16, 14), new PointF(14, 13)]);

        using var font = new Font("Segoe UI Symbol", mark.Length > 1 ? 9F : 12F, FontStyle.Bold, GraphicsUnit.Point);
        using var textBrush = new SolidBrush(Color.White);
        var size = g.MeasureString(mark, font);
        g.DrawString(mark, font, textBrush, 16 - size.Width / 2, 14 - size.Height / 2);
        return bitmap;
    }

    private static Color Lighten(Color color, float amount) => Mix(color, Color.White, amount);

    private static Color Darken(Color color, float amount) => Mix(color, Color.Black, amount);

    private static Color Mix(Color from, Color to, float amount)
    {
        return Color.FromArgb(
            from.A,
            (int)(from.R + (to.R - from.R) * amount),
            (int)(from.G + (to.G - from.G) * amount),
            (int)(from.B + (to.B - from.B) * amount));
    }
}
