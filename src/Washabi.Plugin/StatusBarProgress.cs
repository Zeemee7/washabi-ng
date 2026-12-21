using System;
using System.Reflection;
using System.Windows;
using System.Windows.Threading;
using Playnite.SDK;
using Washabi.Plugin.Core;

namespace Washabi.Plugin
{
    /// <summary>
    /// Playnite's status bar is bound to the main view model (ProgressStatus, ProgressValue,
    /// ProgressTotal, ProgressActive). The SDK does not expose a public setter, so this adapter
    /// updates those properties through reflection on the UI thread.
    /// </summary>
    public sealed class StatusBarProgress : ISyncProgress
    {
        private readonly Dispatcher dispatcher;
        private readonly ILogger logger;
        private bool active;

        public StatusBarProgress(Dispatcher dispatcher, ILogger logger)
        {
            this.dispatcher = dispatcher;
            this.logger = logger;
        }

        public void Update(SyncProgressState state)
        {
            Invoke(() =>
            {
                var model = GetMainViewModel();
                if (model == null)
                {
                    return;
                }

                active = true;
                SetProperty(model, "ProgressStatus", state.Text ?? string.Empty);
                SetProperty(model, "ProgressTotal", state.Total > 0 ? state.Total : 1d);
                SetProperty(model, "ProgressValue", state.Indeterminate ? 0d : state.Value);
                SetProperty(model, "ProgressActive", true);
            });
        }

        public void Hide()
        {
            Invoke(() =>
            {
                if (!active)
                {
                    return;
                }

                var model = GetMainViewModel();
                if (model != null)
                {
                    SetProperty(model, "ProgressActive", false);
                }

                active = false;
            });
        }

        private object GetMainViewModel()
        {
            var application = Application.Current;
            return application?.MainWindow?.DataContext;
        }

        private void SetProperty(object target, string propertyName, object value)
        {
            try
            {
                var property = target.GetType().GetProperty(
                    propertyName,
                    BindingFlags.Public | BindingFlags.Instance);
                if (property != null && property.CanWrite)
                {
                    property.SetValue(target, value);
                }
            }
            catch (Exception exception)
            {
                logger.Debug(exception, $"Washabi Sync could not update Playnite status bar property {propertyName}.");
            }
        }

        private void Invoke(Action action)
        {
            try
            {
                if (dispatcher.CheckAccess())
                {
                    action();
                }
                else
                {
                    dispatcher.Invoke(action);
                }
            }
            catch (Exception exception)
            {
                logger.Debug(exception, "Washabi Sync could not update the Playnite status bar.");
            }
        }
    }
}
