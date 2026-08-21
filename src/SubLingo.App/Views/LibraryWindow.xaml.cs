using System.Windows;
using SubLingo.ViewModels;

namespace SubLingo.Views;

public partial class LibraryWindow : Window
{
    public LibraryWindow(LibraryViewModel viewModel) { InitializeComponent(); DataContext = viewModel; }
}
