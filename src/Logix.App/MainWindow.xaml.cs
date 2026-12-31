using System.Windows;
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

    private void About_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show(this,
            "Logix\nBlock-based PLC engineering environment\n\nEarly development build.",
            "About Logix",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }
}
