using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace sgx;

public enum PickerMode { Content, Highlight }

public partial class ContentPicker : Window
{
    private readonly Action<Bitmap?> _previewCallback;
    private readonly Action<IEnumerable<string>> _addFilesCallback;
    private readonly Action<string> _addDirectoryCallback;

    private string _currentDirectory = string.Empty;

    // Stores full path; ToString() returns just the filename for ListBox display
    private record FileItem(string FullPath)
    {
        public override string ToString() => Path.GetFileName(FullPath);
    }

    public ContentPicker(
        PickerMode mode,
        Action<Bitmap?> previewCallback,
        Action<IEnumerable<string>> addFilesCallback,
        Action<string> addDirectoryCallback)
    {
        _previewCallback = previewCallback;
        _addFilesCallback = addFilesCallback;
        _addDirectoryCallback = addDirectoryCallback;

        InitializeComponent();

        Title = mode == PickerMode.Content ? "Add Content" : "Add Highlights";

        LoadDrives();
        WireUpEvents();
    }

    private void LoadDrives()
    {
        if (OperatingSystem.IsWindows())
        {
            foreach (var drive in DriveInfo.GetDrives().Where(d => d.IsReady))
                treeDirectories.Items.Add(CreateTreeItem(drive.Name, drive.RootDirectory.FullName));
        }
        else
        {
            treeDirectories.Items.Add(CreateTreeItem("/", "/"));
        }
    }

    private TreeViewItem CreateTreeItem(string header, string path)
    {
        var item = new TreeViewItem { Header = header, Tag = path };
        // Dummy child causes the expand arrow to appear
        item.Items.Add(new TreeViewItem { Header = string.Empty });
        return item;
    }

    private void WireUpEvents()
    {
        treeDirectories.AddHandler(TreeViewItem.ExpandedEvent, OnTreeItemExpanded);
        treeDirectories.SelectionChanged += OnTreeSelectionChanged;
        lstFiles.SelectionChanged += OnFileSelectionChanged;
        btnAddDirectory.Click += OnAddDirectoryClick;
        btnAddFiles.Click += OnAddFilesClick;
    }

    private void OnTreeItemExpanded(object? sender, RoutedEventArgs e)
    {
        if (e.Source is not TreeViewItem item) return;
        if (item.Tag is not string path) return;

        // Only expand once: dummy child is a TreeViewItem with empty header
        if (item.Items.Count != 1 || item.Items[0] is not TreeViewItem dummy
            || dummy.Header is not string h || h != string.Empty)
            return;

        item.Items.Clear();
        try
        {
            foreach (var dir in Directory.GetDirectories(path).Order())
            {
                var name = Path.GetFileName(dir);
                if (string.IsNullOrEmpty(name)) name = dir;
                item.Items.Add(CreateTreeItem(name, dir));
            }
        }
        catch (UnauthorizedAccessException)
        {
            // inaccessible directory: it appears as an empty leaf
        }
        catch (Exception ex)
        {
            ShowWarning("Directories", $"Unable to read '{path}': {ex.Message}");
        }
    }

    private void OnTreeSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (treeDirectories.SelectedItem is TreeViewItem item && item.Tag is string path)
        {
            _currentDirectory = path;
            LoadFiles(path);
        }
    }

    private void LoadFiles(string directory)
    {
        _previewCallback(null);
        lstFiles.ItemsSource = null;

        if (string.IsNullOrEmpty(directory)) return;

        try
        {
            var files = Directory.GetFiles(directory)
                .Where(IsListableImage)
                .Order()
                .Select(f => new FileItem(f))
                .ToList();

            lstFiles.ItemsSource = files;
        }
        catch (Exception ex)
        {
            ShowWarning("File list", $"Unable to read '{directory}': {ex.Message}");
        }
    }

    // Playback ignores hidden and system files (Config.AddFile); the picker's
    // list must agree, or entries could be added that are silently dropped.
    private static bool IsListableImage(string pathname)
    {
        if (!Config.GraphicsExtensions.Contains(Path.GetExtension(pathname)))
            return false;

        try
        {
            var attributes = File.GetAttributes(pathname);
            return (attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0;
        }
        catch
        {
            return false;   // vanished / unreadable since the directory scan
        }
    }

    private void OnFileSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (lstFiles.SelectedItem is FileItem item)
        {
            try { _previewCallback(new Bitmap(item.FullPath)); }
            catch { _previewCallback(null); }
        }
        else
        {
            _previewCallback(null);
        }
    }

    private void OnAddDirectoryClick(object? sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrEmpty(_currentDirectory))
            _addDirectoryCallback(_currentDirectory);
    }

    private void OnAddFilesClick(object? sender, RoutedEventArgs e)
    {
        var selected = lstFiles.SelectedItems?
            .OfType<FileItem>()
            .Select(f => f.FullPath)
            .ToList();

        if (selected?.Count > 0)
            _addFilesCallback(selected);
    }

    private void ShowWarning(string title, string message)
    {
        var ok = new Button { Content = "OK", Width = 80, IsDefault = true };
        ok.Classes.Add("accent");

        var dialog = new Window
        {
            Title = title,
            Width = 380,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new Avalonia.Thickness(16),
                Spacing = 16,
                Children =
                {
                    new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
                    ok
                }
            }
        };

        ok.Click += (_, _) => dialog.Close();
        _ = dialog.ShowDialog(this);
    }
}
