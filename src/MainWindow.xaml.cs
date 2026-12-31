using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace RightSideUp;

public partial class MainWindow : Window
{
    private PdfSession? session;
    private readonly Dictionary<int, int> turns = new();
    private int index;
    private Fit fit = Fit.Page;
    private double scale = 1;
    private bool busy;
    private bool closed;
    private bool saving;
    private bool pageError;
    private int generation;
    private readonly SemaphoreSlim renderGate = new(1);
    private readonly DispatcherTimer resizeDelay = new() { Interval = TimeSpan.FromMilliseconds(105) };

    public MainWindow(string? path)
    {
        InitializeComponent();
        Width = Math.Min(Width, SystemParameters.WorkArea.Width * 0.92);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height * 0.92);
        BottomBar.Visibility = Visibility.Collapsed;
        resizeDelay.Tick += (_, _) => { resizeDelay.Stop(); RequestPage(); };
        DpiChanged += (_, _) => ScheduleResize();
        Loaded += async (_, _) =>
        {
            if (path != null) await OpenAsync(path);
            else StartButton.Focus();
        };
    }

    private void SetBusy(bool active)
    {
        busy = active;
        TopBar.IsEnabled = StartButton.IsEnabled = ChangePanel.IsEnabled = !active;
        Cursor = active ? Cursors.Wait : null;
    }

    private void ShowMessage(string title, string detail) =>
        MessageBox.Show(this, detail, title, MessageBoxButton.OK, MessageBoxImage.Information);

    private async void OpenClick(object sender, RoutedEventArgs e)
    {
        if (busy) return;
        var pick = new OpenFileDialog { Title = "Open PDF", Filter = "PDF documents|*.pdf" };
        if (pick.ShowDialog(this) == true) await OpenAsync(pick.FileName);
    }

    private async Task OpenAsync(string path, int page = 0, bool saved = false)
    {
        if (busy || closed) return;
        SetBusy(true);
        PdfSession? next = null;
        try
        {
            next = await PdfSession.OpenAsync(path);
            if (closed) return;
            // Don't dispose the previous stream while a Windows render still owns a page.
            generation++;
            await renderGate.WaitAsync();
            try
            {
                if (closed) return;
                session?.Dispose();
                session = next;
                next = null;
            }
            finally { renderGate.Release(); }

            index = Math.Min(page, session.Count - 1);
            if (!saved) fit = Fit.Page;
            turns.Clear();
            Paper.Source = null;
            Welcome.Visibility = Visibility.Collapsed;
            TopBar.Visibility = BottomBar.Visibility = Reader.Visibility = Visibility.Visible;
            Reader.Focus();
            PageTotal.Text = "/ " + session.Count;
            Title = Path.GetFileName(session.FilePath) + "  ·  RightSideUp";
            pageError = false;
            Status.Text = saved ? "Saved and opened " + Path.GetFileName(path) : Path.GetFileName(path);
            Status.ToolTip = session.FilePath;
            UpdateControls();
            UpdateLayout();
        }
        catch (Exception ex)
        {
            if (!closed)
                ShowMessage(saved ? "Copy saved, but couldn't reopen it" : "Couldn't open PDF",
                    (saved ? path + Environment.NewLine : "") +
                    "Check that this is a readable PDF without a password.\n\n" + ex.Message);
        }
        finally
        {
            next?.Dispose();
            SetBusy(false);
        }
        if (session != null && !closed) RequestPage(true);
    }

    private void UpdateControls()
    {
        if (session == null) return;
        BackButton.IsEnabled = index > 0;
        NextButton.IsEnabled = index < session.Count - 1;
        if (!PageEntry.IsKeyboardFocused) PageEntry.Text = (index + 1).ToString();
        SaveButton.IsEnabled = turns.Count != 0;
        ChangePanel.Visibility = turns.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        ChangeCount.Text = turns.Count == 1 ? "1 page rotated" : $"{turns.Count} pages rotated";
    }

    private void Navigate(int page, bool startAtBottom = false)
    {
        if (session == null || busy || page < 0 || page >= session.Count || index == page) return;
        index = page;
        Paper.Source = null;
        UpdateControls();
        RequestPage(true, startAtBottom);
    }

    private void Rotate(int delta)
    {
        if (session == null || busy) return;
        if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0)
        {
            for (int i = 0; i < session.Count; i++) ViewMath.Turn(turns, i, delta);
        }
        else ViewMath.Turn(turns, index, delta);
        UpdateControls();
        RequestPage(true);
    }

    private void ResetClick(object sender, RoutedEventArgs e)
    {
        turns.Clear();
        UpdateControls();
        RequestPage(true);
    }

    private async Task SaveAsync()
    {
        if (session == null || busy || turns.Count == 0) return;
        var original = session.FilePath;
        string folder = Path.GetDirectoryName(original)!;
        string stem = Path.GetFileNameWithoutExtension(original) + " - upright";
        string name = stem + ".pdf";
        for (int n = 2; File.Exists(Path.Combine(folder, name)); n++)
            name = $"{stem} ({n}).pdf";
        var picker = new SaveFileDialog
        {
            Title = "Save a new PDF", Filter = "PDF documents|*.pdf", DefaultExt = ".pdf",
            InitialDirectory = folder, FileName = name,
            OverwritePrompt = false
        };
        picker.FileOk += (_, args) =>
        {
            if (!File.Exists(picker.FileName)) return;
            args.Cancel = true;
            ShowMessage("Choose a new file name", "This file already exists. Pick another name to keep both copies.");
        };
        if (picker.ShowDialog(this) != true) return;
        string target = picker.FileName;
        var changes = new Dictionary<int, int>(turns);
        saving = true;
        SetBusy(true);
        Status.Text = "Saving copy…";
        try
        {
            await Task.Run(() => PdfCopy.Save(original, target, changes));
        }
        catch (Exception ex)
        {
            ShowMessage("Couldn't save a copy", "Your original is unchanged.\n\n" + ex.Message);
            return;
        }
        finally
        {
            saving = false;
            SetBusy(false);
            Status.Text = Path.GetFileName(original);
        }
        await OpenAsync(target, index, true);
    }

    private void ScheduleResize()
    {
        if (session == null || busy || closed) return;
        resizeDelay.Stop();
        resizeDelay.Start();
    }

    // Only one page is decoded at once. Stale requests never update the current view.
    private async void RequestPage(bool resetScroll = false, bool bottom = false)
    {
        if (session == null || closed || busy) return;
        resizeDelay.Stop();
        if (resetScroll) AutomationProperties.SetName(Paper, "Loading page");
        int request = ++generation;
        await renderGate.WaitAsync();
        try
        {
            if (closed || request != generation) return;
            using var page = session.Page(index);
            turns.TryGetValue(index, out int turn);
            var size = page.Size;
            if (!(size.Width > 0 && size.Height > 0)) throw new InvalidDataException("Invalid page dimensions.");
            double w = turn % 2 == 0 ? size.Width : size.Height;
            double h = turn % 2 == 0 ? size.Height : size.Width;
            scale = ViewMath.Scale(fit, scale, w, h, Reader.ActualWidth, Reader.ActualHeight,
                                   SystemParameters.VerticalScrollBarWidth);
            ZoomButton.Content = $"{Math.Round(scale * 100)}%";
            MinusButton.IsEnabled = scale > ViewMath.MinZoom;
            PlusButton.IsEnabled = scale < ViewMath.MaxZoom;
            FitButton.ToolTip = fit == Fit.Page ? "Fit width   Ctrl+2" : "Fit page   Ctrl+0";
            FitIcon.Data = Geometry.Parse(fit == Fit.Page
                ? "M2 3 V15 M16 3 V15 M4.5 9 H13.5 M7 6.5 L4.5 9 7 11.5 M11 6.5 L13.5 9 11 11.5"
                : "M4 1.5 H14 V16.5 H4 Z M7 5 H11 M7 8 H11 M7 11 H9");
            // Oversample small on-screen text, within the same decoded pixel budget.
            double density = scale * VisualTreeHelper.GetDpi(this).DpiScaleX;
            var width = ViewMath.RasterWidth(size.Width, size.Height,
                density < 1 ? Math.Min(1, density * 1.6) : density);
            var image = await PdfSession.RenderAsync(page, width, turn);
            if (closed || request != generation) return;
            double oldX = (Reader.HorizontalOffset + Reader.ViewportWidth / 2) / Math.Max(1, Reader.ExtentWidth);
            double oldY = (Reader.VerticalOffset + Reader.ViewportHeight / 2) / Math.Max(1, Reader.ExtentHeight);
            Paper.Width = w * scale;
            Paper.Height = h * scale;
            Paper.Source = image;
            AutomationProperties.SetName(Paper, $"Page {index + 1} of {session.Count}, rotation adjustment {turn * 90} degrees");
            if (pageError)
            {
                Status.Text = Path.GetFileName(session.FilePath);
                pageError = false;
            }
            Reader.UpdateLayout();
            Reader.ScrollToHorizontalOffset(resetScroll ? Reader.ScrollableWidth / 2 :
                oldX * Reader.ExtentWidth - Reader.ViewportWidth / 2);
            Reader.ScrollToVerticalOffset(resetScroll ? (bottom ? Reader.ScrollableHeight : 0) :
                oldY * Reader.ExtentHeight - Reader.ViewportHeight / 2);
            Paper.Cursor = Reader.ScrollableHeight > 0 || Reader.ScrollableWidth > 0 ? Cursors.Hand : Cursors.Arrow;
        }
        catch (Exception ex)
        {
            if (closed || request != generation) return;
            Paper.Source = null;
            pageError = true;
            AutomationProperties.SetName(Paper, "Page unavailable");
            Status.Text = $"Couldn't display page {index + 1}. {ex.Message}";
        }
        finally { renderGate.Release(); }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (saving) e.Cancel = true;
    }

    protected override void OnClosed(EventArgs e)
    {
        closed = true;
        resizeDelay.Stop();
        session?.Dispose();
        base.OnClosed(e);
    }
}
