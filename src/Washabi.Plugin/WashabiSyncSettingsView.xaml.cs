using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Washabi.Plugin.Core;

namespace Washabi.Plugin
{
    public partial class WashabiSyncSettingsView : UserControl
    {
        private bool syncingPassword;

        public WashabiSyncSettingsView()
        {
            InitializeComponent();
            Loaded += WashabiSyncSettingsView_Loaded;
        }

        private void WashabiSyncSettingsView_Loaded(object sender, RoutedEventArgs e)
        {
            if (DataContext is WashabiSyncSettings settings)
            {
                syncingPassword = true;
                ApiKeyBox.Password = settings.ApiKey ?? string.Empty;
                syncingPassword = false;
            }
        }

        private void ApiKeyBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            if (syncingPassword)
            {
                return;
            }

            if (DataContext is WashabiSyncSettings settings)
            {
                settings.ApiKey = ApiKeyBox.Password;
            }
        }

        private async void TestConnectionButton_Click(object sender, RoutedEventArgs e)
        {
            if (!(DataContext is WashabiSyncSettings settings))
            {
                return;
            }

            var url = (settings.ServerUrl ?? string.Empty).Trim();
            var key = (settings.ApiKey ?? string.Empty).Trim();
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
                string.IsNullOrWhiteSpace(key))
            {
                StatusText.Text = "Enter a valid server URL and API key first.";
                return;
            }

            TestConnectionButton.IsEnabled = false;
            StatusText.Text = "Checking connection...";
            try
            {
                using (var api = new HttpWashabiSyncApi(url, key))
                {
                    var compatibility = await Task.Run(async () =>
                        await api.CheckCompatibilityAsync(CancellationToken.None).ConfigureAwait(false)).ConfigureAwait(true);
                    StatusText.Text = $"Connected to Washabi {compatibility.ServerVersion} (sync protocol {compatibility.ProtocolVersion}).";
                }
            }
            catch (WashabiAuthenticationException)
            {
                StatusText.Text = "Connection failed: the server rejected the API key.";
            }
            catch (WashabiIncompatibleException exception)
            {
                StatusText.Text = "The plugin is not compatible with this Washabi server." +
                                  (string.IsNullOrWhiteSpace(exception.ServerVersion)
                                      ? string.Empty
                                      : $" Server version: {exception.ServerVersion}.");
            }
            catch (Exception exception)
            {
                StatusText.Text = "Connection failed: " + exception.Message;
            }
            finally
            {
                TestConnectionButton.IsEnabled = true;
            }
        }
    }
}
