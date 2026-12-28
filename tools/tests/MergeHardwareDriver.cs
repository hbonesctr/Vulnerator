// Used by Test-MergeHardware.ps1 (compiled with the C# 5 compiler of Windows PowerShell 5.1).
using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Vulnerator.Model.DataAccess;
using Vulnerator.View.UI.ConfigurationManagement;

public static class MergeHardwareDriver
{
    private static readonly List<string> failures = new List<string>();
    private static Dispatcher ui;
    private static Window host;
    private static string outDir;
    private static int shot;

    public static string[] Run(string screenshots, Action useTestSettings)
    {
        outDir = screenshots;
        Application.ResourceAssembly = typeof(Vulnerator.App).Assembly;
        Vulnerator.App app = new Vulnerator.App();
        app.InitializeComponent();
        app.DispatcherUnhandledException += (s, e) => { Check(false, "no unexpected error: " + e.Exception); e.Handled = true; };
        ui = Dispatcher.CurrentDispatcher;
        // The database worker reports back to this thread.
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(ui));
        host = new Window { Title = "Host", Width = 1000, Height = 700, Left = 0, Top = 0, Topmost = false, Content = new Vulnerator.View.UI.ConfigurationManagement.Tabs.Hardware() };
        // The program reloads the user's settings as it starts: apply the test's again after that, and leave only this window.
        ui.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
        {
            useTestSettings();
            foreach (Window other in app.Windows.OfType<Window>().Where(w => w != host).ToList()) other.Hide();
            host.Activate();
        }));
        host.Show();
        Thread driver = new Thread(() =>
        {
            try { Drive(); }
            catch (Exception exception) { Check(false, "the steps ran: " + exception); Shot("error"); }
            ui.BeginInvokeShutdown(DispatcherPriority.Send);
        });
        driver.IsBackground = true;
        driver.Start();
        Dispatcher.Run();
        return failures.ToArray();
    }

    private static void Drive()
    {
        Thread.Sleep(2000);
        Shot("hardware-tab");
        Check(Rows() == 5, "five hardware records are imported (" + Rows() + ")");

        // 1. Nothing selected: open, look a device up, tick its two records in the window, merge.
        MergeHardwareWindow window = Open();
        if (window == null) return;
        Shot("merge-window");
        ClickTick(window, 1);
        Check(Ticked(window) == 1, "clicking a check box ticks the record (" + Ticked(window) + " ticked)");
        ClickTick(window, 1);
        Check(Ticked(window) == 0, "clicking it again unticks the record (" + Ticked(window) + " ticked)");
        ClickTick(window, 1);
        Check(Ticked(window) == 1, "and again ticks it (" + Ticked(window) + " ticked)");
        Press(0x71); // F2 in the list, then Find: the list must not be stuck in an edit
        TypeInFind(window, "W01");
        Shot("find-w01");
        Click(Get(() => (FrameworkElement)Buttons(window, "Untick All").First()));
        Check(Ticked(window) == 0, "Untick All unticks every record (" + Ticked(window) + " ticked)");
        Check(Visible(window) == 2, "Find W01 shows the two W01 records (" + Visible(window) + " shown)");
        ClickRow(window, 0);
        ClickRow(window, 1);
        Check(Ticked(window) == 2, "clicking the rows ticks both (" + Ticked(window) + " ticked)");
        Shot("two-ticked");
        Merge(window, 4);

        // 2. Records ticked in the Hardware list start ticked.
        DataGrid list = Get(() => Find<DataGrid>(host).First(g => g.Name == "hardwareGrid"));
        for (int i = 0; i < 5; i++)
        {
            int row = i;
            string name = Get(() => row < list.Items.Count ? ((Vulnerator.Model.Entity.Hardware)list.Items[row]).DiscoveredHostName : null);
            if (name != null && name.StartsWith("W02", StringComparison.Ordinal)) Click(Get(() => (FrameworkElement)Find<CheckBox>((DependencyObject)list.ItemContainerGenerator.ContainerFromIndex(row)).First()));
        }
        Shot("ticked-in-list");
        window = Open();
        if (window == null) return;
        Check(Ticked(window) == 2, "the two records ticked in the Hardware list start ticked (" + Ticked(window) + " ticked)");
        Merge(window, 3);

        // 3. A name open for editing in the Hardware list does not break its search box or Merge Hardware.
        Click(Get(() => (FrameworkElement)Find<DataGridCell>((DependencyObject)list.ItemContainerGenerator.ContainerFromIndex(0)).First(c => (c.Column.Header as string) == "Preferred Host Name")));
        Press(0x71);
        Click(Get(() => (FrameworkElement)Find<TextBox>(host).First(b => b.Name == "hardwareSearchBox")));
        Type("W0");
        CloseMessage("Searching the Hardware list");
        Check(Get(() => list.Items.Count) == 2, "the Hardware list search finds the two W0 devices (" + Get(() => list.Items.Count) + " shown)");
        Shot("list-search");
        window = Open();
        if (window == null) return;
        Check(Ticked(window) <= 1 && !Get(() => Buttons(window, "Merge").First().IsEnabled), "with nothing ticked, Merge stays off (" + Ticked(window) + " ticked)");
        Click(Get(() => (FrameworkElement)Buttons(window, "Cancel").First()));
        Check(!Get(() => window.IsVisible) && Rows() == 3, "Cancel changes nothing");
    }

    private static MergeHardwareWindow Open()
    {
        Click(Get(() => (FrameworkElement)Buttons(host, "Merge Hardware...").First()));
        MergeHardwareWindow window = null;
        for (int i = 0; i < 50 && window == null; i++)
        {
            Thread.Sleep(100);
            CloseMessage("Merge Hardware opens");
            window = Get(() => Application.Current.Windows.OfType<MergeHardwareWindow>().FirstOrDefault(w => w.IsVisible));
        }
        Thread.Sleep(700);
        Check(window != null, "Merge Hardware... opens the window");
        if (window == null) Shot("not-open");
        return window;
    }

    private static void Merge(MergeHardwareWindow window, long expected)
    {
        bool enabled = Get(() => Buttons(window, "Merge").First().IsEnabled);
        Check(enabled, "Merge is enabled");
        if (!enabled)
        {
            Click(Get(() => (FrameworkElement)Buttons(window, "Cancel").First()));
            return;
        }
        Click(Get(() => (FrameworkElement)Buttons(window, "Merge").First()));
        for (int i = 0; i < 100 && (Rows() != expected || ListCount() != expected); i++)
        {
            Thread.Sleep(100);
            CloseMessage("Merge finishes");
        }
        Thread.Sleep(500);
        Check(!Get(() => window.IsVisible), "the window closes");
        Check(Rows() == expected, "the records are one device in the database (" + Rows() + " records, expected " + expected + ")");
        Check(ListCount() == expected, "the Hardware list shows the result (" + ListCount() + " shown, expected " + expected + ")");
        Shot("merged");
    }

    private static int ListCount()
    {
        return Get(() =>
        {
            object tab = ((FrameworkElement)host.Content).DataContext;
            return ((System.Collections.ICollection)tab.GetType().GetProperty("Hardwares").GetValue(tab, null)).Count;
        });
    }

    private static long Rows()
    {
        using (SQLiteConnection connection = new SQLiteConnection(DatabaseBuilder.databaseConnection))
        {
            connection.Open();
            using (SQLiteCommand command = connection.CreateCommand())
            {
                command.CommandText = "SELECT COUNT(*) FROM Hardware";
                return Convert.ToInt64(command.ExecuteScalar());
            }
        }
    }

    private static DataGridRow Row(Window window, int index)
    {
        DataGrid grid = Find<DataGrid>(window).First();
        return (DataGridRow)grid.ItemContainerGenerator.ContainerFromIndex(index);
    }

    private static void ClickTick(Window window, int index)
    { Click(Get(() => (FrameworkElement)Find<CheckBox>(Row(window, index)).First())); }

    private static void ClickRow(Window window, int index)
    { Click(Get(() => (FrameworkElement)Find<DataGridCell>(Row(window, index)).First(c => (string)c.Column.Header == "Host Name"))); }

    private static int Visible(Window window)
    { return Get(() => Find<DataGrid>(window).First().Items.Count); }

    private static int Ticked(Window window)
    { return Get(() => Find<CheckBox>(Find<DataGrid>(window).First()).Count(c => c.IsChecked == true)); }

    private static void TypeInFind(Window window, string text)
    {
        Click(Get(() => (FrameworkElement)Find<TextBox>(window).First()));
        Type(text);
        string typed = Get(() => Find<TextBox>(window).First().Text);
        Check(string.Equals(typed, text, StringComparison.OrdinalIgnoreCase), "Find takes the typed text (\"" + typed + "\")");
    }

    private static void Type(string text)
    {
        foreach (char c in text) Press((byte)char.ToUpperInvariant(c));
        Thread.Sleep(400);
    }

    private static void Press(byte key)
    {
        keybd_event(key, 0, 0, UIntPtr.Zero);
        keybd_event(key, 0, 2, UIntPtr.Zero);
        Thread.Sleep(100);
    }

    private static void Click(FrameworkElement element)
    {
        Point point = Get(() => element.PointToScreen(new Point(Math.Min(element.ActualWidth / 2, 60), element.ActualHeight / 2)));
        SetCursorPos((int)point.X, (int)point.Y);
        Thread.Sleep(120);
        mouse_event(2, 0, 0, 0, UIntPtr.Zero);
        Thread.Sleep(60);
        mouse_event(4, 0, 0, 0, UIntPtr.Zero);
        // Longer than a double-click, and time for the program to react.
        Thread.Sleep(700);
    }

    private static T Get<T>(Func<T> read)
    { return (T)ui.Invoke(DispatcherPriority.Background, read); }

    private static IEnumerable<Button> Buttons(DependencyObject root, string content)
    { return Find<Button>(root).Where(b => (b.Content as string) == content); }

    private static List<T> Find<T>(DependencyObject root) where T : DependencyObject
    {
        List<T> found = new List<T>();
        if (root == null) return found;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);
            T match = child as T;
            if (match != null) found.Add(match);
            found.AddRange(Find<T>(child));
        }
        return found;
    }

    private static void Check(bool condition, string message)
    {
        lock (failures)
        {
            Console.WriteLine((condition ? "PASS " : "FAIL ") + message);
            if (!condition) failures.Add(message);
        }
    }

    /// <summary>A message box is a failure here: report its text and close it.</summary>
    private static void CloseMessage(string step)
    {
        EnumWindows((handle, parameter) =>
        {
            uint process;
            GetWindowThreadProcessId(handle, out process);
            StringBuilder name = new StringBuilder(64);
            GetClassName(handle, name, 64);
            if (process != (uint)System.Diagnostics.Process.GetCurrentProcess().Id || name.ToString() != "#32770" || !IsWindowVisible(handle)) return true;
            StringBuilder text = new StringBuilder();
            EnumChildWindows(handle, (child, p) =>
            {
                StringBuilder part = new StringBuilder(2000);
                GetWindowText(child, part, 2000);
                text.Append(part).Append(" | ");
                return true;
            }, IntPtr.Zero);
            Check(false, step + " without a message (" + text + ")");
            Shot("message");
            PostMessage(handle, 0x0010, IntPtr.Zero, IntPtr.Zero);
            return true;
        }, IntPtr.Zero);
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
    [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] private static extern void mouse_event(uint flags, uint x, uint y, uint data, UIntPtr extra);
    [DllImport("user32.dll")] private static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc callback, IntPtr parameter);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, EnumProc callback, IntPtr parameter);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr handle, out uint process);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr handle, StringBuilder name, int size);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr handle, StringBuilder text, int size);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr handle);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr handle, uint message, IntPtr w, IntPtr l);
}
