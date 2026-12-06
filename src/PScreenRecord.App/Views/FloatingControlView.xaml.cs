using System.Windows;
using System.Windows.Input;
using PScreenRecord.App.ViewModels;

namespace PScreenRecord.App.Views;

public partial class FloatingControlView : Window
{
    public FloatingControlView(FloatingControlViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        DragMove();
    }
}
