using System.Collections.ObjectModel;
using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;

namespace sgx;

// If the IDE shows symbol-resolution errors for controls defined in the axaml file,
// ensure EmitCompilerGeneratedFiles is in the csproj; without it, Avalonia codegens
// to memory instead of disk, so the IDE never sees the code definitions.

public partial class MainWindow : Window
{
    private const string HelpUrl = "https://github.com/MV10/sgx/wiki";
    private const string GithubUrl = "https://github.com/MV10/sgx#sgx";
    private const int MaxGrids = 10;

    private static readonly FilePickerFileType SgxFileType =
        new("SlideGrid files") { Patterns = new[] { "*.sgx" } };

    private readonly ObservableCollection<Grid> _grids = new();

    // Optional file-caption settings that are not shown in the GUI. They are
    // preserved through load/save and applied at Play time.
    private FileInfoLocation _fileInfoLocation = FileInfoLocation.Bottom;
    private double _fileInfoSize = Config.DefaultFileInfoSize;
    private FileInfoType _fileInfoType = FileInfoType.Pathname;

    // Prevents the advance/resize combo change handlers from writing back to a
    // grid while the selection change is loading that grid's values into them.
    private bool _syncingGridSettings;

    private PlaybackController? _playback;

    public MainWindow() : this(null)
    {
    }

    public MainWindow(string[]? args)
    {
        InitializeComponent();
        InitializeComboBoxes();
        lstGrid.ItemsSource = _grids;
        WireUpEventHandlers();
        ResetForm();

        if (args is { Length: 1 } && File.Exists(args[0]))
        {
            if (LoadFromFile(args[0])) txtPathname.Text = args[0];
            else ResetForm();
        }
    }

    private void WireUpEventHandlers()
    {
        btnPlay.Click += OnPlayClick;
        btnHelp.Click += (_, _) => OpenExternal(HelpUrl);
        btnGithub.Click += (_, _) => OpenExternal(GithubUrl);
        btnNew.Click += OnNewClick;
        btnLoad.Click += OnLoadClick;
        btnSave.Click += OnSaveClick;

        btnContentClear.Click += (_, _) => lstContent.Items.Clear();
        btnHilightClear.Click += (_, _) => lstHighlight.Items.Clear();

        btnGridAdd.Click += OnGridAddClick;
        btnGridRemove.Click += OnGridRemoveClick;
        btnGridUp.Click += OnGridUpClick;
        btnGridDown.Click += OnGridDownClick;

        btnContentAdd.Click += OnContentAddClick;
        btnContentRemove.Click += (_, _) => RemoveSelected(lstContent);
        btnContentUp.Click += (_, _) => MoveSelected(lstContent, -1);
        btnContentDown.Click += (_, _) => MoveSelected(lstContent, +1);

        btnHilightAdd.Click += OnHilightAddClick;
        btnHilightRemove.Click += (_, _) => RemoveSelected(lstHighlight);
        btnHilightUp.Click += (_, _) => MoveSelected(lstHighlight, -1);
        btnHilightDown.Click += (_, _) => MoveSelected(lstHighlight, +1);

        btnOpen.Click += OnOpenClick;

        lstGrid.SelectionChanged += OnGridSelectionChanged;
        lstContent.SelectionChanged += (_, _) => PreviewListItem(lstContent);
        lstHighlight.SelectionChanged += (_, _) => PreviewListItem(lstHighlight);

        cmbAdvance.SelectionChanged += OnGridSettingChanged;
        cmbResize.SelectionChanged += OnGridSettingChanged;
    }

    // Content / Highlights add (file browser)

    private async void OnContentAddClick(object? sender, RoutedEventArgs e)
        => await OpenContentPicker(PickerMode.Content, lstContent);

    private async void OnHilightAddClick(object? sender, RoutedEventArgs e)
        => await OpenContentPicker(PickerMode.Highlight, lstHighlight);

    private async Task OpenContentPicker(PickerMode mode, ListBox targetList)
    {
        ReplacePreview(null);
        targetList.SelectedItems?.Clear();

        var picker = new ContentPicker(
            mode,
            bitmap => picPreview.Source = bitmap,
            paths =>
            {
                object? last = null;
                foreach (var p in paths) { targetList.Items.Add(p); last = p; }
                if (last != null) targetList.ScrollIntoView(last);
            },
            path =>
            {
                var item = Path.Combine(path, "*");
                targetList.Items.Add(item);
                targetList.ScrollIntoView(item);
            });

        await picker.ShowDialog(this);
        ReplacePreview(null);
    }

    // Content / Highlights list management

    private static void RemoveSelected(ListBox list)
    {
        var index = list.SelectedIndex;
        if (index < 0) return;
        list.Items.RemoveAt(index);
        if (list.Items.Count > 0)
            list.SelectedIndex = Math.Min(index, list.Items.Count - 1);
    }

    private static void MoveSelected(ListBox list, int offset)
    {
        var index = list.SelectedIndex;
        var target = index + offset;
        if (index < 0 || target < 0 || target >= list.Items.Count) return;

        var item = list.Items[index];
        list.Items.RemoveAt(index);
        list.Items.Insert(target, item);
        list.SelectedIndex = target;
    }

    private void PreviewListItem(ListBox list)
    {
        if (list.SelectedItem is not string item)
        {
            txtFullPathname.Text = string.Empty;
            picPreview.Source = null;
            return;
        }

        txtFullPathname.Text = item;

        if (item.IsWildcardPath())
        {
            ReplacePreview(null);
            return;
        }

        try { ReplacePreview(new Bitmap(item)); }
        catch { ReplacePreview(null); }
    }

        // Disposes the previous preview bitmap before installing the new one so
    // repeated list selections do not accumulate undisposed bitmaps.
    private void ReplacePreview(Bitmap? bitmap)
    {
        (picPreview.Source as Bitmap)?.Dispose();
        picPreview.Source = bitmap;
    }

// Grid list management

    private async void OnGridAddClick(object? sender, RoutedEventArgs e)
    {
        if (_grids.Count >= MaxGrids)
        {
            await ShowMessageAsync("Add Grid", $"Only {MaxGrids} grids are supported.");
            return;
        }

        var result = await new GridDialog().ShowDialog<Grid?>(this);
        if (result is null) return;

        result.AdvanceMode = (GridAdvanceMode)Math.Max(0, cmbAdvance.SelectedIndex);
        result.ResizeMode = (GridResizeMode)Math.Max(0, cmbResize.SelectedIndex);
        _grids.Add(result);
        lstGrid.SelectedItem = result;
    }

    private void OnGridRemoveClick(object? sender, RoutedEventArgs e)
    {
        var index = lstGrid.SelectedIndex;
        if (index < 0) return;
        _grids.RemoveAt(index);
        if (_grids.Count > 0)
            lstGrid.SelectedIndex = Math.Min(index, _grids.Count - 1);
    }

    private void OnGridUpClick(object? sender, RoutedEventArgs e)
    {
        var index = lstGrid.SelectedIndex;
        if (index < 1) return;
        _grids.Move(index, index - 1);
        lstGrid.SelectedIndex = index - 1;
    }

    private void OnGridDownClick(object? sender, RoutedEventArgs e)
    {
        var index = lstGrid.SelectedIndex;
        if (index < 0 || index >= _grids.Count - 1) return;
        _grids.Move(index, index + 1);
        lstGrid.SelectedIndex = index + 1;
    }

    private void OnGridSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        _syncingGridSettings = true;
        if (lstGrid.SelectedItem is Grid g)
        {
            cmbAdvance.SelectedIndex = (int)g.AdvanceMode;
            cmbResize.SelectedIndex = (int)g.ResizeMode;
        }
        _syncingGridSettings = false;
    }

    private void OnGridSettingChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_syncingGridSettings) return;
        if (lstGrid.SelectedItem is not Grid g) return;
        g.AdvanceMode = (GridAdvanceMode)Math.Max(0, cmbAdvance.SelectedIndex);
        g.ResizeMode = (GridResizeMode)Math.Max(0, cmbResize.SelectedIndex);
    }

    // Open the selected image in the OS default viewer.

    private async void OnOpenClick(object? sender, RoutedEventArgs e)
    {
        var item = (lstContent.SelectedItem ?? lstHighlight.SelectedItem) as string;
        if (item is null || item.IsWildcardPath())
        {
            await ShowMessageAsync("Open", "Select a single image file first.");
            return;
        }
        OpenExternal(item);
    }

    private static void OpenExternal(string target)
    {
        try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }
        catch { /* nothing useful to do if the shell cannot open it */ }
    }

    // New / Load / Save

    private async void OnNewClick(object? sender, RoutedEventArgs e)
    {
        if (!await VerifyDiscardAsync()) return;
        ResetForm();
    }

    private async void OnLoadClick(object? sender, RoutedEventArgs e)
    {
        if (!await VerifyDiscardAsync()) return;

        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Load Configuration",
            AllowMultiple = false,
            FileTypeFilter = new[] { SgxFileType, FilePickerFileTypes.All }
        });

        var path = files.FirstOrDefault()?.TryGetLocalPath();
        if (string.IsNullOrEmpty(path)) return;

        ResetForm();
        if (LoadFromFile(path)) txtPathname.Text = path;
        else ResetForm();
    }

    private async void OnSaveClick(object? sender, RoutedEventArgs e)
    {
        if (_grids.Count == 0 || lstContent.Items.Count == 0)
        {
            await ShowMessageAsync("Unable to Save", "At least one grid and one content entry are required.");
            return;
        }

        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save Configuration",
            DefaultExtension = "sgx",
            FileTypeChoices = new[] { SgxFileType }
        });

        var path = file?.TryGetLocalPath();
        if (string.IsNullOrEmpty(path)) return;

        try
        {
            SaveToFile(path);
            txtPathname.Text = path;
        }
        catch (Exception ex)
        {
            await ShowMessageAsync("Save failed", ex.Message);
        }
    }

    // File format ([Playback] / [Grids] / [Content] / [Highlights]). Options are
    // written and read by enum name so the file remains human editable.

    private void SaveToFile(string path)
    {
        using var writer = new StreamWriter(path, append: false);

        writer.WriteLine(FileHeader);

        writer.WriteLine("[Playback]");
        writer.WriteLine($"RandomizeMode: {(PlaybackRandomizeMode)cmbRandomize.SelectedIndex}");
        writer.WriteLine($"SequenceMode: {(PlaybackSequenceMode)cmbSequencing.SelectedIndex}");
        writer.WriteLine($"HighlightMode: {(HighlightPlayback)cmbHighlights.SelectedIndex}");
        writer.WriteLine($"StaggerMode: {(PlaybackStaggerMode)cmbStagger.SelectedIndex}");
        writer.WriteLine($"ShuffleTime: {txtShuffleTime.Text}");
        writer.WriteLine($"SequenceLength: {txtLength.Text}");
        writer.WriteLine($"HighlightFreq: {txtFreq.Text}");
        writer.WriteLine($"FileInfoLocation: {_fileInfoLocation}");
        writer.WriteLine($"FileInfoSize: {_fileInfoSize}");
        writer.WriteLine($"FileInfoType: {_fileInfoType}");

        writer.WriteLine();
        writer.WriteLine("[Grids]");
        foreach (var g in _grids)
            writer.WriteLine($"{g.X},{g.Y},{g.W},{g.H},{g.AdvanceMode},{g.ResizeMode}");

        writer.WriteLine();
        writer.WriteLine("[Content]");
        foreach (var item in lstContent.Items) writer.WriteLine(item as string);

        writer.WriteLine();
        writer.WriteLine("[Highlights]");
        foreach (var item in lstHighlight.Items) writer.WriteLine(item as string);
    }

    private bool LoadFromFile(string path)
    {
        var section = string.Empty;
        var lineNumber = 0;
        var currentLine = string.Empty;

        try
        {
            foreach (var raw in File.ReadAllLines(path))
            {
                lineNumber++;
                // Only full-line comments are supported; this preserves
                // '#' characters inside file pathnames.
                var text = raw.Trim();
                if (text.StartsWith('#')) continue;
                currentLine = text;
                if (text.Length == 0) continue;

                if (text.StartsWith('['))
                {
                    section = text.ToLowerInvariant();
                    continue;
                }

                switch (section)
                {
                    case "[playback]":
                        ParsePlaybackLine(text);
                        break;

                    case "[grids]":
                        ParseGridLine(text);
                        break;

                    case "[content]":
                        if (!Path.IsPathFullyQualified(text.TrimEnd('*'))) throw new Exception("Content path is not fully qualified.");
                        lstContent.Items.Add(text);
                        break;

                    case "[highlights]":
                        if (!Path.IsPathFullyQualified(text.TrimEnd('*'))) throw new Exception("Highlights path is not fully qualified.");
                        lstHighlight.Items.Add(text);
                        break;
                }
            }
        }
        catch (Exception ex)
        {
            _ = ShowMessageAsync("Load failed", $"{ex.Message}\n\nLine {lineNumber}: {currentLine}");
            return false;
        }

        return true;
    }

    private void ParsePlaybackLine(string text)
    {
        var separator = text.IndexOf(':');
        if (separator < 1) throw new Exception("Cannot parse Playback entry.");

        var key = text[..separator].Trim().ToLowerInvariant();
        var value = text[(separator + 1)..].Trim();

        switch (key)
        {
            case "randomizemode":
                cmbRandomize.SelectedIndex = (int)value.ToEnum(PlaybackRandomizeMode.ShuffleSequences);
                break;
            case "sequencemode":
                cmbSequencing.SelectedIndex = (int)value.ToEnum(PlaybackSequenceMode.ByFilename);
                break;
            case "highlightmode":
                cmbHighlights.SelectedIndex = (int)value.ToEnum(HighlightPlayback.SameAsContent);
                break;
            case "staggermode":
                cmbStagger.SelectedIndex = (int)value.ToEnum(PlaybackStaggerMode.Staggered);
                break;
            case "shuffletime":
                txtShuffleTime.Text = value.ToDouble(10).ToString();
                break;
            case "sequencelength":
                txtLength.Text = value.ToInt32(5).ToString();
                break;
            case "highlightfreq":
                txtFreq.Text = value.ToInt32(5).ToString();
                break;
            case "fileinfolocation":
                _fileInfoLocation = value.ToEnum(FileInfoLocation.Bottom);
                break;
            case "fileinfosize":
                _fileInfoSize = value.ToDouble(Config.DefaultFileInfoSize);
                break;
            case "fileinfotype":
                _fileInfoType = value.ToEnum(FileInfoType.Pathname);
                break;
            default:
                throw new Exception($"Unrecognized Playback entry: {key}");
        }
    }

    private void ParseGridLine(string text)
    {
        if (_grids.Count >= MaxGrids) throw new Exception($"More than {MaxGrids} grids is not supported.");

        var slots = text.Split(',');
        if (slots.Length is < 4 or > 6) throw new Exception("Cannot parse Grids entry.");

        var grid = new Grid
        {
            X = slots[0].Trim().ToInt32(int.MinValue),
            Y = slots[1].Trim().ToInt32(int.MinValue),
            W = slots[2].Trim().ToInt32(0),
            H = slots[3].Trim().ToInt32(0)
        };

        if (grid.X == int.MinValue || grid.Y == int.MinValue || grid.W < 1 || grid.H < 1)
            throw new Exception("Invalid Grids position or size.");

        if (slots.Length > 4) grid.AdvanceMode = slots[4].Trim().ToEnum(GridAdvanceMode.Automatic);
        if (slots.Length > 5) grid.ResizeMode = slots[5].Trim().ToEnum(GridResizeMode.LargestDimension);

        _grids.Add(grid);
    }

    // Play

    private async void OnPlayClick(object? sender, RoutedEventArgs e)
        => await TryStartPlaybackAsync();

    private async Task TryStartPlaybackAsync()
    {
        if (_grids.Count == 0 || lstContent.Items.Count == 0)
        {
            await ShowMessageAsync("Cannot Play", "Define at least one grid and one content entry.");
            return;
        }

        Config.Reset();

        for (var i = 0; i < _grids.Count; i++)
        {
            _grids[i].Id = i;
            Config.Grids.Add(_grids[i]);
        }

        Config.RandomizeMode = (PlaybackRandomizeMode)Math.Max(0, cmbRandomize.SelectedIndex);
        Config.SequenceMode = (PlaybackSequenceMode)Math.Max(0, cmbSequencing.SelectedIndex);
        Config.HighlightMode = (HighlightPlayback)Math.Max(0, cmbHighlights.SelectedIndex);
        Config.StaggerMode = (PlaybackStaggerMode)Math.Max(0, cmbStagger.SelectedIndex);
        // Clamp to the documented ranges (see the saved-file header): a
        // non-positive shuffle time strobes the timer, a non-positive
        // sequence length crashes sequence generation, and a highlight
        // frequency outside 1..99 can starve the content list (100+ hangs
        // sequence generation in an infinite loop).
        Config.ShuffleTime = Math.Max(0.5, txtShuffleTime.Text.ToDouble(10));
        Config.SequenceLength = Math.Max(1, txtLength.Text.ToInt32(5));
        Config.HighlightFrequency = Math.Clamp(txtFreq.Text.ToInt32(5), 1, 99);
        Config.FileInfoLocation = _fileInfoLocation;
        Config.FileInfoSize = _fileInfoSize;
        Config.FileInfoType = _fileInfoType;

        foreach (var item in lstContent.Items)
            if (item is string s) Config.AddImageData(Config.Content, s);
        foreach (var item in lstHighlight.Items)
            if (item is string s) Config.AddImageData(Config.Highlights, s);

        if (Config.Content.Count == 0)
        {
            await ShowMessageAsync("Cannot Play", "No content images were found on disk.");
            return;
        }

        Config.SortLists();

        _playback = new PlaybackController(this);
        _playback.Start();
    }

    // Reset / discard

    private void ResetForm()
    {
        txtPathname.Text = string.Empty;
        txtFullPathname.Text = string.Empty;
        picPreview.Source = null;

        _grids.Clear();
        lstContent.Items.Clear();
        lstHighlight.Items.Clear();

        cmbAdvance.SelectedIndex = 0;
        cmbResize.SelectedIndex = 0;
        cmbStagger.SelectedIndex = 0;
        cmbRandomize.SelectedIndex = 0;
        cmbSequencing.SelectedIndex = 0;
        cmbHighlights.SelectedIndex = 0;

        txtShuffleTime.Text = "10.0";
        txtLength.Text = "5";
        txtFreq.Text = "5";

        _fileInfoLocation = FileInfoLocation.Bottom;
        _fileInfoSize = Config.DefaultFileInfoSize;
        _fileInfoType = FileInfoType.Pathname;
    }

    private async Task<bool> VerifyDiscardAsync()
    {
        if (_grids.Count == 0 && lstContent.Items.Count == 0 && lstHighlight.Items.Count == 0)
            return true;
        return await ConfirmAsync("Discard", "Discard the current settings?");
    }

    // Simple code-behind dialogs (no XAML bindings, for cross-platform reliability)

    private Task ShowMessageAsync(string title, string message)
    {
        var ok = new Button { Content = "OK", Width = 80, IsDefault = true, HorizontalAlignment = HorizontalAlignment.Right };
        ok.Classes.Add("accent");

        var dialog = BuildDialog(title, message, ok);
        ok.Click += (_, _) => dialog.Close();
        return dialog.ShowDialog(this);
    }

    private Task<bool> ConfirmAsync(string title, string message)
    {
        var ok = new Button { Content = "OK", Width = 80, IsDefault = true };
        ok.Classes.Add("accent");
        var cancel = new Button { Content = "Cancel", Width = 80, IsCancel = true };

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8,
            Children = { ok, cancel }
        };

        var dialog = BuildDialog(title, message, buttons);
        ok.Click += (_, _) => dialog.Close(true);
        cancel.Click += (_, _) => dialog.Close(false);
        return dialog.ShowDialog<bool>(this);
    }

    private static Window BuildDialog(string title, string message, Control footer)
        => new()
        {
            Title = title,
            Width = 360,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new Avalonia.Thickness(16),
                Spacing = 16,
                Children =
                {
                    new TextBlock { Text = message, TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                    footer
                }
            }
        };

    private const string FileHeader =
@"##########################################################################
# SlideGridX configuration file
#
# This file is machine-generated by the Save button. If you make changes in
# the GUI and save again, any manual edits (such as comments) will be lost.
#
# Options are written by name. If a value is omitted the first option is
# the default, and ShuffleTime defaults to 10 seconds. Any invalid option
# aborts the file load.
#
# [Playback]
#   RandomizeMode   ShuffleSequences, Sequential
#   SequenceMode    ByFilename, ByDirectory, ByFullPath, ByTimestamp
#   HighlightMode   SameAsContent, AlwaysShuffle, AlwaysSequential
#   StaggerMode     Staggered, Synchronized
#   ShuffleTime     seconds, 0.5 or greater (default 10.0)
#   SequenceLength  maximum images per shuffled block (default 5); actual
#                   block sizes vary, up to two images longer
#   HighlightFreq   percent chance, 1 to 99 (default 5)
#
# The following are optional and are not shown in the GUI:
#   FileInfoLocation  Top, Center, or Bottom (default Bottom); the file
#                     caption position. Center matches the grid ID numbers.
#   FileInfoSize      file caption font size (default 20)
#   FileInfoType      Pathname or Filename (default Pathname); whether the
#                     caption shows the full path or just the file name.
#
# [Grids] entries are X,Y,W,H,AdvanceMode,ResizeMode
#   AdvanceMode     Automatic, Manual
#   ResizeMode      LargestDimension, ByWidth, ByHeight, StretchToFit, NoResize
#
# [Content] and [Highlights] are fully qualified image pathnames or a path
# ending in a '*' wildcard. Supported formats: .jpg, .jpeg, .png, .bmp, .webp, .gif
##########################################################################
";

    private void InitializeComboBoxes()
    {
        // Grid settings - Advance mode
        cmbAdvance.ItemsSource = new[]
        {
            "Automatic advance",
            "Manual advance"
        };
        cmbAdvance.SelectedIndex = 0;

        // Grid settings - Resize mode
        cmbResize.ItemsSource = new[]
        {
            "Resize by largest dimension",
            "Resize by width",
            "Resize by height",
            "Stretch to fit",
            "No resize"
        };
        cmbResize.SelectedIndex = 0;

        // Grid settings - Stagger mode
        cmbStagger.ItemsSource = new[]
        {
            "Staggered shuffle",
            "Synchronized shuffle"
        };
        cmbStagger.SelectedIndex = 0;

        // Playback settings - Randomize mode
        cmbRandomize.ItemsSource = new[]
        {
            "Shuffle sequences",
            "Sequential playback"
        };
        cmbRandomize.SelectedIndex = 0;

        // Playback settings - Sequencing mode
        cmbSequencing.ItemsSource = new[]
        {
            "Sequence by filename",
            "Sequence by directory",
            "Sequence by full path",
            "Sequence by timestamp"
        };
        cmbSequencing.SelectedIndex = 0;

        // Playback settings - Highlights mode
        cmbHighlights.ItemsSource = new[]
        {
            "Same as Content (above)",
            "Always shuffle",
            "Always sequential"
        };
        cmbHighlights.SelectedIndex = 0;
    }
}
