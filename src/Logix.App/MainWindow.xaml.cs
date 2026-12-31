using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Logix.App.ViewModels;
using Microsoft.Win32;

namespace Logix.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel = new();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _viewModel;
    }


    private void BlockSearch_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is not TextBox searchBox)
            return;

        var query = searchBox.Text.Trim();
        foreach (var expander in FindVisualChildren<Expander>(this))
        {
            var buttons = FindVisualChildren<Button>(expander).ToArray();
            var visibleCount = 0;

            foreach (var button in buttons)
            {
                var label = button.Content?.ToString() ?? string.Empty;
                var command = button.CommandParameter?.ToString() ?? string.Empty;
                var matches = string.IsNullOrWhiteSpace(query) ||
                              label.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                              command.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                              (expander.Tag?.ToString()?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false);

                button.Visibility = matches ? Visibility.Visible : Visibility.Collapsed;
                if (matches)
                    visibleCount++;
            }

            expander.Visibility = visibleCount > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (!string.IsNullOrWhiteSpace(query) && visibleCount > 0)
                expander.IsExpanded = true;
        }
    }

    private static IEnumerable<T> FindVisualChildren<T>(DependencyObject parent)
        where T : DependencyObject
    {
        var childCount = VisualTreeHelper.GetChildrenCount(parent);
        for (var i = 0; i < childCount; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T match)
                yield return match;

            foreach (var descendant in FindVisualChildren<T>(child))
                yield return descendant;
        }
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Save Logix project",
            Filter = "Logix project (*.logix)|*.logix|JSON file (*.json)|*.json",
            DefaultExt = ".logix",
            AddExtension = true,
            FileName = $"{_viewModel.ProjectName}.logix"
        };

        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            await _viewModel.SaveProjectAsync(dialog.FileName);
        }
        catch (Exception exception)
        {
            MessageBox.Show(this, exception.Message, "Could not save project",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void Open_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Open Logix project",
            Filter = "Logix project (*.logix;*.json)|*.logix;*.json|All files (*.*)|*.*",
            CheckFileExists = true
        };

        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            await _viewModel.LoadProjectAsync(dialog.FileName);
        }
        catch (Exception exception)
        {
            MessageBox.Show(this, exception.Message, "Could not open project",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void AutoLayout_Click(object sender, RoutedEventArgs e)
    {
        if (!EditorSurface.AutoLayout())
        {
            MessageBox.Show(this,
                "Automatic layout is unavailable because the project contains a connection cycle. No block positions were changed.",
                "Cannot arrange cyclic project",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void ZoomIn_Click(object sender, RoutedEventArgs e) => EditorSurface.ZoomIn();

    private void ZoomOut_Click(object sender, RoutedEventArgs e) => EditorSurface.ZoomOut();

    private void ResetView_Click(object sender, RoutedEventArgs e) => EditorSurface.ResetView();

    private void About_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show(this,
            "Logix\nBlock-based PLC engineering environment\n\nEarly development build.",
            "About Logix",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }
}
