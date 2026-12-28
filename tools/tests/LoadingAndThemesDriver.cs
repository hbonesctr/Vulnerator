// Starts the program through the welcome window, watches the loading window, then applies every theme.
// Used by Test-LoadingAndThemes.ps1 (compiled with the C# 5 compiler of Windows PowerShell 5.1).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Configuration;
using System.Diagnostics;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using ControlzEx.Theming;
using Vulnerator.Helper;
using Vulnerator.View.UI;
using Vulnerator.ViewModel;

public static class LoadingAndThemesDriver
{
    private const string LoadingTitle = "Loading Vulnerator";
    private static readonly List<string> failures = new List<string>();
    private static Vulnerator.App app;
    private static Dispatcher ui;
    private static string outDir;
    private static string workDir;
    private static int shot;
    private static volatile string step = "start";

    public static string[] Run(string screenshots, string work)
    {
        outDir = screenshots;
        workDir = work;
        Application.ResourceAssembly = typeof(Vulnerator.App).Assembly;
        // Nothing to import here; importing would also save a settings file for powershell.exe that breaks later scripts.
        if (Settings().Properties["UpgradeSettings"] != null) Settings()["UpgradeSettings"] = false;
        app = new Vulnerator.App();
        app.InitializeComponent();
        app.DispatcherUnhandledException += (s, e) => { Check(false, "no unexpected error: " + e.Exception); e.Handled = true; };
        ui = Dispatcher.CurrentDispatcher;
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(ui));
        Thread driver = new Thread(() =>
        {
            try { Drive(); }
            catch (Exception exception) { Check(false, "the steps ran: " + exception); Shot("error"); }
            ui.BeginInvokeShutdown(DispatcherPriority.Send);
        });
        driver.IsBackground = true;
        driver.Start();
        Thread watchdog = new Thread(() =>
        {
            if (driver.Join(TimeSpan.FromSeconds(200))) return;
            Shot("stuck");
            Console.WriteLine("::error::The program stopped answering at: " + step);
            Environment.Exit(1);
        });
        watchdog.IsBackground = true;
        watchdog.Start();
        Dispatcher.Run();
        return failures.ToArray();
    }

    private static void Drive()
    {
        // 1. First start: the welcome window, then Launch. Settings are only changed in memory.
        step = "welcome window";
        SplashWindow splash = Wait(() => app.Windows.OfType<SplashWindow>().FirstOrDefault(w => w.IsVisible), 60);
        Check(splash != null, "the welcome window opens");
        if (splash == null) return;
        Shot("welcome");
        List<string> texts = new List<string>();
        int uiThread = 0;
        ui.Invoke(new Action(() =>
        {
            uiThread = GetCurrentThreadId();
            splash.Activate();
            Settings()["Theme"] = "PowerShell";
            Settings()["Accent"] = "Cobalt";
            LoadingViewModel loading = ((ViewModelLocator)app.FindResource("Locator")).Loading;
            loading.PropertyChanged += (s, e) => { lock (texts) texts.Add(loading.LoadingActionText); };
            SplashViewModel model = (SplashViewModel)splash.DataContext;
            model.IsPersistent = true;
            model.DatabasePath = Path.Combine(workDir, "loading.sqlite");
        }));

        step = "loading window";
        bool inFront = GetForegroundWindow() == Get(() => new WindowInteropHelper(splash).Handle);
        Stopwatch clock = Stopwatch.StartNew();
        ui.BeginInvoke(new Action(() => ((SplashViewModel)splash.DataContext).LaunchCommand.Execute(splash)));
        IntPtr window = IntPtr.Zero;
        while (window == IntPtr.Zero && clock.Elapsed.TotalSeconds < 30) { Thread.Sleep(10); window = LoadingHandle(); }
        Check(window != IntPtr.Zero, "the loading window appears");
        if (window != IntPtr.Zero)
        {
            Console.WriteLine("Loading window after " + clock.ElapsedMilliseconds + " ms");
            uint process;
            Check(GetWindowThreadProcessId(window, out process) != uiThread, "the loading window has its own thread");
            Thread.Sleep(500);
            if (inFront) Check(GetForegroundWindow() == window, "the loading window takes the welcome window's place in front");
            else Console.WriteLine("Not checked: the welcome window was not in front");
            int answers = 0, asked = 0, busy = 0;
            bool captured = false;
            while (LoadingHandle() != IntPtr.Zero && clock.Elapsed.TotalSeconds < 90)
            {
                IntPtr result;
                asked++;
                if (SendMessageTimeout(window, 0, IntPtr.Zero, IntPtr.Zero, 2, 1000, out result) != IntPtr.Zero || LoadingHandle() == IntPtr.Zero) answers++;
                if (Idle(100) == false) busy++;
                if (!captured && clock.ElapsedMilliseconds > 1200) { captured = true; Shot("loading"); }
            }
            Console.WriteLine("Loading window gone after " + clock.ElapsedMilliseconds + " ms; answered " + answers + " of " + asked + " checks, main thread busy in " + busy);
            Check(LoadingHandle() == IntPtr.Zero, "the loading window closes by itself");
            Check(answers == asked, "the loading window keeps answering while the program loads (" + answers + " of " + asked + ")");
        }
        MainWindow main = Wait(() => app.Windows.OfType<MainWindow>().FirstOrDefault(w => w.IsLoaded && w.IsVisible), 60);
        Check(main != null, "the main window opens");
        if (main == null) return;
        lock (texts)
        {
            Console.WriteLine("Loading texts: " + texts.Count + ", first '" + texts.FirstOrDefault() + "', last '" + texts.LastOrDefault() + "'");
            Check(texts.Any(t => t.StartsWith("Verifying table", StringComparison.Ordinal)), "the loading window names the database tables");
        }
        Check(Get(() => Current()) == "PowerShell.Cobalt", "the saved theme is applied at start (" + Get(() => Current()) + ")");

        // 2. Every theme on the Theme page, with every accent color.
        step = "themes";
        ThemeViewModel themes = Get(() => ((ViewModelLocator)app.FindResource("Locator")).Theme);
        List<string> names = Get(() => themes.Themes.ToList());
        Check(new[] { "Dark", "Light", "Black and White", "PowerShell" }.All(names.Contains), "the Theme page offers all four themes (" + string.Join(", ", names) + ")");
        List<string> accents = Get(() => ThemeManager.Current.Themes.Where(t => t.BaseColorScheme == "Dark").Select(t => t.ColorScheme).ToList());
        Check(accents.Count > 15, "there are accent colors (" + accents.Count + ")");
        List<string> keys = Get(() => ResourceKeys(ThemeManager.Current.GetTheme("Dark.Cobalt")));
        foreach (string name in names)
        {
            foreach (string accent in accents)
            {
                string expected = name + "." + accent;
                step = expected;
                // The accent buttons pass their name in lower case.
                ui.Invoke(new Action(() => { themes.SelectedTheme = name; themes.ChangeThemeCommand.Execute(null); themes.ChangeAccentCommand.Execute(accent.ToLowerInvariant()); }));
                string current = Get(() => Current());
                Check(current == expected, expected + " is applied (" + current + ")");
            }
            string theme = name;
            ui.Invoke(new Action(() => themes.ChangeAccentCommand.Execute("cobalt")));
            List<string> missing = Get(() => keys.Except(ResourceKeys(ThemeManager.Current.GetTheme(theme + ".Cobalt"))).ToList());
            Check(missing.Count == 0, name + " has every color and brush of Dark; missing: " + string.Join(", ", missing.Take(10)));
            Thread.Sleep(1000);
            Shot("theme-" + name.Replace(" ", "-"));
        }
        Check(Background("Black and White") == "#FF000000", "Black and White has a black background (" + Background("Black and White") + ")");
        Check(Background("PowerShell") == "#FF002456", "PowerShell has its blue background (" + Background("PowerShell") + ")");
    }

    private static string Background(string theme)
    {
        return Get(() =>
        {
            ThemeManager.Current.ChangeTheme(app, ThemeCatalog.Get(theme, "Cobalt"));
            return ((SolidColorBrush)app.FindResource("MahApps.Brushes.Window.Background")).Color.ToString();
        });
    }

    private static string Current()
    {
        Theme theme = ThemeManager.Current.DetectTheme(app);
        return theme == null ? "none" : theme.Name;
    }

    private static List<string> ResourceKeys(Theme theme)
    {
        return theme.LibraryThemes.SelectMany(l => l.Resources.MergedDictionaries).SelectMany(d => d.Keys.Cast<object>()).Select(k => k.ToString()).Distinct().ToList();
    }

    private static ApplicationSettingsBase Settings()
    {
        return (ApplicationSettingsBase)typeof(Vulnerator.App).Assembly.GetType("Vulnerator.Properties.Settings", true).GetProperty("Default", BindingFlags.Public | BindingFlags.Static).GetValue(null, null);
    }

    /// <summary>Whether the main thread gets to other work within the time given.</summary>
    private static bool Idle(int milliseconds)
    {
        DispatcherOperation operation = ui.BeginInvoke(DispatcherPriority.Send, new Action(() => { }));
        return operation.Wait(TimeSpan.FromMilliseconds(milliseconds)) == DispatcherOperationStatus.Completed;
    }

    private static T Get<T>(Func<T> read)
    { return (T)ui.Invoke(read); }

    private static T Wait<T>(Func<T> read, int seconds) where T : class
    {
        Stopwatch clock = Stopwatch.StartNew();
        while (clock.Elapsed.TotalSeconds < seconds)
        {
            T value = Get(read);
            if (value != null) return value;
            Thread.Sleep(100);
        }
        return null;
    }

    private static void Check(bool condition, string message)
    {
        Console.WriteLine((condition ? "ok   " : "FAIL ") + message);
        if (!condition) lock (failures) failures.Add(message);
    }

    private static IntPtr LoadingHandle()
    {
        IntPtr found = IntPtr.Zero;
        uint own = (uint)Process.GetCurrentProcess().Id;
        EnumWindows((handle, parameter) =>
        {
            uint process;
            GetWindowThreadProcessId(handle, out process);
            if (process != own || !IsWindowVisible(handle)) return true;
            StringBuilder title = new StringBuilder(200);
            GetWindowText(handle, title, title.Capacity);
            if (title.ToString() != LoadingTitle) return true;
            found = handle;
            return false;
        }, IntPtr.Zero);
        return found;
    }

    private static void Shot(string name)
    {
        if (string.IsNullOrEmpty(outDir)) return;
        try
        {
            using (System.Drawing.Bitmap bitmap = new System.Drawing.Bitmap((int)SystemParameters.PrimaryScreenWidth, (int)SystemParameters.PrimaryScreenHeight))
            {
                using (System.Drawing.Graphics graphics = System.Drawing.Graphics.FromImage(bitmap))
                { graphics.CopyFromScreen(0, 0, 0, 0, bitmap.Size); }
                bitmap.Save(Path.Combine(outDir, (++shot).ToString("00") + "-" + name + ".png"), ImageFormat.Png);
            }
        }
        catch (Exception exception) { Console.WriteLine("Screenshot: " + exception.Message); }
    }

    private delegate bool EnumProc(IntPtr handle, IntPtr parameter);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("kernel32.dll")] private static extern int GetCurrentThreadId();
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc callback, IntPtr parameter);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr handle, out uint process);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr handle, StringBuilder text, int size);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr handle);
    [DllImport("user32.dll")] private static extern IntPtr SendMessageTimeout(IntPtr handle, uint message, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);
}
