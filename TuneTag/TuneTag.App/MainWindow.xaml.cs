using System.Windows;
using System.Windows.Controls;
using TuneTag.App.ViewModels;

namespace TuneTag.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    private void OnWindowDragOver(object sender, DragEventArgs e)
    {
        bool hasFiles = e.Data.GetDataPresent(DataFormats.FileDrop);
        e.Effects = hasFiles ? DragDropEffects.Copy : DragDropEffects.None;
        if (hasFiles && DragOverlay is not null)
        {
            DragOverlay.Visibility = Visibility.Visible;
        }
        e.Handled = true;
    }

    private void OnWindowDragLeave(object sender, DragEventArgs e)
    {
        if (DragOverlay is not null)
        {
            DragOverlay.Visibility = Visibility.Collapsed;
        }
    }

    private async void OnWindowDrop(object sender, DragEventArgs e)
    {
        if (DragOverlay is not null)
        {
            DragOverlay.Visibility = Visibility.Collapsed;
        }

        if (e.Data.GetDataPresent(DataFormats.FileDrop) &&
            e.Data.GetData(DataFormats.FileDrop) is string[] droppedPaths &&
            DataContext is MainViewModel vm)
        {
            await vm.ImportPathsAsync(droppedPaths, recursive: true);
        }
    }

    private void OnSelectMenuButtonClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.ContextMenu is ContextMenu menu)
        {
            menu.PlacementTarget = btn;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            menu.DataContext = DataContext;
            menu.IsOpen = true;
        }
    }
}
