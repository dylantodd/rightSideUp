using System;
using System.IO;
using System.Windows;
using System.Windows.Input;

namespace RightSideUp;

public partial class MainWindow
{
    private Point? panAnchor;
    private double panX, panY;
    private int wheelDelta;

    private void PreviousClick(object sender, RoutedEventArgs e) => Navigate(index - 1);
    private void NextClick(object sender, RoutedEventArgs e) => Navigate(index + 1);
    private void LeftClick(object sender, RoutedEventArgs e) => Rotate(-1);
    private void RightClick(object sender, RoutedEventArgs e) => Rotate(1);
    private void PlusClick(object sender, RoutedEventArgs e) => Zoom(1.25);
    private void MinusClick(object sender, RoutedEventArgs e) => Zoom(0.8);
    private void ActualClick(object sender, RoutedEventArgs e) => SetFit(Fit.Custom);
    private void FitClick(object sender, RoutedEventArgs e) => SetFit(fit == Fit.Page ? Fit.Width : Fit.Page);
    private async void SaveClick(object sender, RoutedEventArgs e) => await SaveAsync();
    private void OnResize(object sender, SizeChangedEventArgs e) => ScheduleResize();

    private void Zoom(double factor)
    {
        fit = Fit.Custom;
        scale = Math.Max(ViewMath.MinZoom, Math.Min(ViewMath.MaxZoom, scale * factor));
        RequestPage();
    }

    private void SetFit(Fit mode)
    {
        fit = mode;
        if (fit == Fit.Custom) scale = 1;
        RequestPage(true);
    }

    private void SelectPageEntry(object sender, MouseButtonEventArgs e)
    {
        if (PageEntry.IsKeyboardFocused) return;
        e.Handled = true;
        PageEntry.Focus();
    }

    private void FocusPageEntry(object sender, KeyboardFocusChangedEventArgs e) => PageEntry.SelectAll();
    private void LeavePageEntry(object sender, KeyboardFocusChangedEventArgs e) => PageEntry.Text = (index + 1).ToString();

    private async void OnKey(object sender, KeyEventArgs e)
    {
        if (busy) return;
        var modifiers = Keyboard.Modifiers;
        if (modifiers == ModifierKeys.Control && e.Key == Key.O)
        {
            e.Handled = true;
            OpenClick(sender, e);
            return;
        }
        if (session == null) return;
        if (PageEntry.IsKeyboardFocused)
        {
            if (e.Key != Key.Enter && e.Key != Key.Escape) return;
            e.Handled = true;
            if (e.Key == Key.Enter && int.TryParse(PageEntry.Text, out int number)) Navigate(number - 1);
            Reader.Focus();
            return;
        }

        if (modifiers == ModifierKeys.Control)
        {
            switch (e.Key)
            {
                case Key.G: PageEntry.Focus(); break;
                case Key.S: e.Handled = true; await SaveAsync(); return;
                case Key.D0: case Key.NumPad0: SetFit(Fit.Page); break;
                case Key.D1: case Key.NumPad1: SetFit(Fit.Custom); break;
                case Key.D2: case Key.NumPad2: SetFit(Fit.Width); break;
                case Key.Add: case Key.OemPlus: Zoom(1.25); break;
                case Key.Subtract: case Key.OemMinus: Zoom(0.8); break;
                default: return;
            }
        }
        else if (modifiers == ModifierKeys.None || modifiers == ModifierKeys.Shift)
        {
            switch (e.Key)
            {
                case Key.Right: case Key.PageDown: Navigate(index + 1); break;
                case Key.Left: case Key.PageUp: Navigate(index - 1); break;
                case Key.Home: Navigate(0); break;
                case Key.End: Navigate(session.Count - 1); break;
                case Key.Up: Reader.LineUp(); break;
                case Key.Down: Reader.LineDown(); break;
                case Key.OemOpenBrackets: Rotate(-1); break;
                case Key.OemCloseBrackets: Rotate(1); break;
                case Key.OemPlus: case Key.Add: Zoom(1.25); break;
                case Key.OemMinus: case Key.Subtract: Zoom(0.8); break;
                default: return;
            }
        }
        else return;
        e.Handled = true;
    }

    private void OnWheel(object sender, MouseWheelEventArgs e)
    {
        if (session == null || busy) return;
        bool zoom = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
        // Let the scroll viewer move through a tall page until it reaches an edge.
        if (!zoom && (e.Delta < 0 ? Reader.VerticalOffset < Reader.ScrollableHeight - 0.5
                                  : Reader.VerticalOffset > 0.5))
        {
            wheelDelta = 0;
            return;
        }
        e.Handled = true;
        if (wheelDelta * e.Delta < 0) wheelDelta = 0;
        wheelDelta += e.Delta;
        if (Math.Abs(wheelDelta) < 120) return;
        wheelDelta = 0;
        if (zoom) Zoom(e.Delta > 0 ? 1.25 : 0.8);
        else if (e.Delta < 0) Navigate(index + 1);
        else Navigate(index - 1, true);
    }

    private void PanStart(object sender, MouseButtonEventArgs e)
    {
        Reader.Focus();
        if (Reader.ScrollableWidth == 0 && Reader.ScrollableHeight == 0) return;
        panAnchor = e.GetPosition(Reader);
        panX = Reader.HorizontalOffset;
        panY = Reader.VerticalOffset;
        Paper.CaptureMouse();
    }

    private void PanMove(object sender, MouseEventArgs e)
    {
        if (panAnchor == null || !Paper.IsMouseCaptured) return;
        var shift = e.GetPosition(Reader) - panAnchor.Value;
        Reader.ScrollToHorizontalOffset(panX - shift.X);
        Reader.ScrollToVerticalOffset(panY - shift.Y);
    }

    private void PanEnd(object sender, MouseButtonEventArgs e) => Paper.ReleaseMouseCapture();
    private void PanLost(object sender, MouseEventArgs e) => panAnchor = null;

    private string? DroppedPdf(DragEventArgs e)
    {
        if (busy || !(e.Data.GetData(DataFormats.FileDrop) is string[] paths) || paths.Length != 1)
            return null;
        return string.Equals(Path.GetExtension(paths[0]), ".pdf", StringComparison.OrdinalIgnoreCase)
            ? paths[0] : null;
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = DroppedPdf(e) == null ? DragDropEffects.None : DragDropEffects.Copy;
        e.Handled = true;
    }

    private async void OnDrop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        var path = DroppedPdf(e);
        if (path != null) await OpenAsync(path);
    }
}
