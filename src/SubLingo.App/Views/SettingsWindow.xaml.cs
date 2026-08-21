using System.Windows;
using SubLingo.ViewModels;

namespace SubLingo.Views;

public partial class SettingsWindow : Window
{
    private readonly SettingsViewModel _viewModel;
    public SettingsWindow(SettingsViewModel viewModel)
    {
        InitializeComponent(); DataContext = _viewModel = viewModel;
        VlcPassword.Password = viewModel.Settings.VlcPassword;
        ApiKey.Password = viewModel.Settings.ApiKey;
    }
    private void VlcPassword_Changed(object sender, RoutedEventArgs e) => _viewModel.Settings.VlcPassword = VlcPassword.Password;
    private void ApiKey_Changed(object sender, RoutedEventArgs e) => _viewModel.Settings.ApiKey = ApiKey.Password;
    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        try { await _viewModel.SaveAndNotifyAsync(); DialogResult = true; }
        catch (Exception) { System.Windows.MessageBox.Show("Settings could not be saved.", "SubLingo"); }
    }
}
