using System.Windows;
using PScreenRecord.App.ViewModels;

namespace PScreenRecord.App.Views;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
