using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Playnite.SDK;

namespace Washabi.Plugin
{
    public sealed class WashabiSyncSettings : ISettings, INotifyPropertyChanged
    {
        private string serverUrl = string.Empty;
        private string apiKey = string.Empty;
        private string backupServerUrl = string.Empty;
        private string backupApiKey = string.Empty;
        private WashabiSyncPlugin plugin;

        public event PropertyChangedEventHandler PropertyChanged;

        public string ServerUrl
        {
            get => serverUrl;
            set
            {
                if (serverUrl != value)
                {
                    serverUrl = value ?? string.Empty;
                    OnPropertyChanged();
                }
            }
        }

        public string ApiKey
        {
            get => apiKey;
            set
            {
                if (apiKey != value)
                {
                    apiKey = value ?? string.Empty;
                    OnPropertyChanged();
                }
            }
        }

        internal void Attach(WashabiSyncPlugin owner)
        {
            plugin = owner;
        }

        public bool IsConfigured()
        {
            return !string.IsNullOrWhiteSpace(ServerUrl) && !string.IsNullOrWhiteSpace(ApiKey);
        }

        public void BeginEdit()
        {
            backupServerUrl = ServerUrl;
            backupApiKey = ApiKey;
        }

        public void CancelEdit()
        {
            ServerUrl = backupServerUrl;
            ApiKey = backupApiKey;
        }

        public void EndEdit()
        {
            ServerUrl = (ServerUrl ?? string.Empty).Trim();
            ApiKey = (ApiKey ?? string.Empty).Trim();
            if (plugin != null)
            {
                plugin.SavePluginSettings(this);
                plugin.OnSettingsSaved();
            }
        }

        public bool VerifySettings(out List<string> errors)
        {
            // Playnite displays ISettings validation errors in a modal dialog. Washabi Sync must not
            // show dialogs or popups, so settings are always accepted here; the settings view reports
            // connection problems inline and missing/invalid configuration is reported via the bell.
            errors = new List<string>();
            return true;
        }

        private void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
