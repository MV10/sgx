using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using AvGrid = Avalonia.Controls.Grid;

namespace sgx;

// A small modal dialog that collects a grid's position and size. Built
// entirely in code-behind (no XAML) to keep the overlay content reliable
// across platforms. ShowDialog returns the new Grid, or null if cancelled.

public class GridDialog : Window
{
    private readonly TextBox _x = MakeNumberBox();
    private readonly TextBox _y = MakeNumberBox();
    private readonly TextBox _w = MakeNumberBox();
    private readonly TextBox _h = MakeNumberBox();

    public GridDialog()
    {
        Title = "Add Grid";
        Width = 260;
        Height = 240;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        CanResize = false;

        var okButton = new Button { Content = "OK", Width = 80, IsDefault = true };
        okButton.Classes.Add("accent");
        okButton.Click += OnOk;

        var cancelButton = new Button { Content = "Cancel", Width = 80, IsCancel = true };
        cancelButton.Click += (_, _) => Close(null);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8,
            Margin = new Thickness(0, 12, 0, 0),
            Children = { okButton, cancelButton }
        };

        var grid = new AvGrid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto"),
            ColumnDefinitions = new ColumnDefinitions("Auto,*")
        };

        AddRow(grid, 0, "X (left):", _x);
        AddRow(grid, 1, "Y (top):", _y);
        AddRow(grid, 2, "Width:", _w);
        AddRow(grid, 3, "Height:", _h);

        Content = new StackPanel
        {
            Margin = new Thickness(16),
            Children = { grid, buttons }
        };
    }

    private void OnOk(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var x = _x.Text.ToInt32(int.MinValue);
        var y = _y.Text.ToInt32(int.MinValue);
        var w = _w.Text.ToInt32(0);
        var h = _h.Text.ToInt32(0);

        if (x == int.MinValue || y == int.MinValue || w < 1 || h < 1)
        {
            // Invalid input (blank position, or non-positive width/height):
            // keep the dialog open rather than returning a bad grid.
            return;
        }

        Close(new Grid { X = x, Y = y, W = w, H = h });
    }

    private static TextBox MakeNumberBox()
        => new() { Width = 120, HorizontalAlignment = HorizontalAlignment.Left };

    private static void AddRow(AvGrid grid, int row, string label, TextBox box)
    {
        var text = new TextBlock
        {
            Text = label,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 4, 12, 4)
        };
        AvGrid.SetRow(text, row);
        AvGrid.SetColumn(text, 0);

        AvGrid.SetRow(box, row);
        AvGrid.SetColumn(box, 1);
        box.Margin = new Thickness(0, 4, 0, 4);

        grid.Children.Add(text);
        grid.Children.Add(box);
    }
}
