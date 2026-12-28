using System;
using System.Threading;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using ControlzEx.Theming;
using Vulnerator.Helper;
using Vulnerator.Properties;
using Vulnerator.ViewModel;

namespace Vulnerator.View.UI
{
    /// <summary>
    /// Interaction logic for LoadingWindow.xaml
    /// </summary>
    public partial class LoadingWindow : Window
    {
        public LoadingWindow(LoadingViewModel viewModel, Color background, Color foreground, Color accent)
        {
            // Resource lookups stop at this window instead of reaching the application's styles, which belong to the
            // main thread. Inherited values stop here too, so they are set on the content.
            InheritanceBehavior = InheritanceBehavior.SkipToThemeNow;
            InitializeComponent();
            root.DataContext = viewModel;
            root.Background = new SolidColorBrush(background);
            root.BorderBrush = new SolidColorBrush(accent);
            TextElement.SetForeground(root, new SolidColorBrush(foreground));
            progress.Foreground = new SolidColorBrush(accent);
            progress.Background = new SolidColorBrush(Color.FromArgb(0x33, foreground.R, foreground.G, foreground.B));
        }
    }

    /// <summary>
    /// Shows the loading window on its own thread while the main window (and, the first time, the database) is created.
    /// It is only a courtesy: if it cannot be shown, that is logged and the program starts without it.
    /// </summary>
    public sealed class LoadingScreen
    {
        private readonly object sync = new object();
        private readonly ManualResetEventSlim shown = new ManualResetEventSlim();
        private LoadingWindow window;
        private bool closed;

        private LoadingScreen()
        { }

        /// <summary>
        /// Creates and shows the main window, with the loading window up until it has been drawn. A previous window is
        /// closed once the loading window is there: with no window in between, Windows would bring another program to
        /// the front and the loading window would open behind it.
        /// </summary>
        public static void OpenMainWindow(Window previous = null)
        {
            LoadingScreen loadingScreen = Show();
            try
            {
                if (previous != null)
                {
                    loadingScreen.shown.Wait(TimeSpan.FromSeconds(3));
                    previous.Close();
                }
                MainWindow mainWindow = new MainWindow();
                mainWindow.ContentRendered += (sender, e) => loadingScreen.Close();
                mainWindow.Closed += (sender, e) => loadingScreen.Close();
                mainWindow.Show();
            }
            catch
            {
                loadingScreen.Close();
                throw;
            }
        }

        private static LoadingScreen Show()
        {
            LoadingScreen loadingScreen = new LoadingScreen();
            try
            {
                LoadingViewModel viewModel = ((ViewModelLocator)Application.Current.FindResource("Locator")).Loading;
                viewModel.LoadingActionText = "Starting";
                Theme theme = ThemeCatalog.Get(Settings.Default.Theme, Settings.Default.Accent) ??
                              ThemeManager.Current.DetectTheme(Application.Current);
                Color background = (Color)theme.Resources["MahApps.Colors.ThemeBackground"];
                Color foreground = (Color)theme.Resources["MahApps.Colors.ThemeForeground"];
                Color accent = (Color)theme.Resources["MahApps.Colors.AccentBase"];
                Thread thread = new Thread(() => loadingScreen.Run(viewModel, background, foreground, accent))
                { IsBackground = true, Name = "Loading window" };
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
            }
            catch (Exception exception)
            {
                LogWriter.LogErrorWithDebug("Unable to show the loading window.", exception);
                loadingScreen.shown.Set();
            }
            return loadingScreen;
        }

        private void Run(LoadingViewModel viewModel, Color background, Color foreground, Color accent)
        {
            try
            {
                LoadingWindow loadingWindow = new LoadingWindow(viewModel, background, foreground, accent);
                loadingWindow.Closed += (sender, e) => Dispatcher.CurrentDispatcher.BeginInvokeShutdown(DispatcherPriority.Background);
                lock (sync)
                {
                    if (closed)
                    { return; }
                    window = loadingWindow;
                }
                loadingWindow.Show();
                shown.Set();
                Dispatcher.Run();
            }
            catch (Exception exception)
            {
                LogWriter.LogErrorWithDebug("The loading window stopped.", exception);
                shown.Set();
            }
        }

        private void Close()
        {
            lock (sync)
            {
                if (closed)
                { return; }
                closed = true;
                window?.Dispatcher.BeginInvoke(new Action(window.Close));
            }
        }
    }
}
