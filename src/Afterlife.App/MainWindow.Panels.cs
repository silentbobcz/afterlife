using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Afterlife.App.ViewModels;
using Afterlife.Infrastructure;

namespace Afterlife.App;

public partial class MainWindow
{
    public static readonly RoutedCommand ResetLayoutCommand = new(nameof(ResetLayoutCommand), typeof(MainWindow));
    private PanelWidths _preferred = new(), _visible = new();
    private PanelWidths? _beforeDrag;
    private string _layoutFile = "";

    private void InitializePanels(string layoutFile)
    {
        _layoutFile = layoutFile;
        _preferred = PanelWidths.Load(layoutFile);
        PanelViewport.SizeChanged += (_, _) => FitPanels();
        _vm.Filters.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(FilterPanelVm.Mode) or nameof(FilterPanelVm.IsNarrow)) FitPanels();
        };
        foreach (var grip in new[] { ProfilesGrip, FiltersGrip, DetailsGrip })
        {
            grip.DragStarted += (_, _) => _beforeDrag = _preferred;
            grip.DragDelta += (_, e) => ResizePanel(grip, e.HorizontalChange);
            grip.DragCompleted += (_, e) =>
            {
                if (_beforeDrag is null) return;
                if (e.Canceled) { _preferred = _beforeDrag; FitPanels(); }
                else if (_preferred != _beforeDrag) SavePanels();
                _beforeDrag = null;
            };
            grip.PreviewMouseDoubleClick += (_, e) =>
            {
                if (e.ChangedButton != MouseButton.Left) return;
                ResetPanel(grip);
                e.Handled = true;
            };
            grip.PreviewKeyDown += (_, e) =>
            {
                if (Keyboard.Modifiers != ModifierKeys.None || _vm.Overlay is not null) return;
                if (e.Key == Key.Home) ResetPanel(grip);
                else if (e.Key is Key.Left or Key.Right)
                {
                    var left = e.Key == Key.Left;
                    if (ResizePanel(grip, left == (FlowDirection == FlowDirection.LeftToRight) ? -8 : 8)) SavePanels();
                }
                else return;
                e.Handled = true;
            };
        }
        CommandBindings.Add(new CommandBinding(ResetLayoutCommand, ResetLayout));
        FitPanels();
    }

    private void FitPanels()
    {
        bool open = _vm.Filters.IsOpen, shown = _vm.Filters.IsShown;
        // When scrolling is unavoidable, leave room for the dividers to move as well.
        var minimum = PanelWidths.Minimum.RequiredWidth(open, shown);
        Panes.Width = PanelViewport.ActualWidth <= minimum ? minimum + 48 : PanelViewport.ActualWidth;
        _visible = _preferred.Fit(Panes.Width, open, shown);
        ProfilesColumn.Width = new GridLength(_visible.Profiles);
        FiltersColumn.Width = new GridLength(open ? _visible.Filters : shown ? PanelWidths.Rail : 0);
        FilterGap.Width = new GridLength(shown ? PanelWidths.Gap : 0);
        DetailsColumn.Width = new GridLength(_visible.Details);
    }

    private bool ResizePanel(Thumb grip, double delta)
    {
        var spare = Math.Max(0, Panes.Width - _visible.RequiredWidth(_vm.Filters.IsOpen, _vm.Filters.IsShown));
        double Move(double value, double minimum) =>
            Math.Clamp(value + Math.Round(grip == DetailsGrip ? -delta : delta), minimum, value + Math.Floor(spare));
        var min = PanelWidths.Minimum;
        var next = grip == ProfilesGrip ? _visible with { Profiles = Move(_visible.Profiles, min.Profiles) }
            : grip == DetailsGrip ? _visible with { Details = Move(_visible.Details, min.Details) }
            : _visible with { Filters = Move(_visible.Filters, min.Filters) };
        if (next == _visible) return false;
        _preferred = next;
        FitPanels();
        return true;
    }

    private void ResetPanel(Thumb grip)
    {
        var defaults = new PanelWidths();
        _preferred = grip == ProfilesGrip ? _preferred with { Profiles = defaults.Profiles }
            : grip == DetailsGrip ? _preferred with { Details = defaults.Details }
            : _preferred with { Filters = defaults.Filters };
        FitPanels();
        SavePanels();
    }

    private bool SavePanels()
    {
        try { _preferred.Save(_layoutFile); return true; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    private void ResetLayout(object sender, ExecutedRoutedEventArgs e)
    {
        var area = CurrentWorkArea();
        WindowState = WindowState.Normal;
        Width = 1680;
        Height = 960;
        FitMinimumToScreen(area);
        Left = Math.Clamp(Left, area.Left, Math.Max(area.Left, area.Right - Width));
        Top = Math.Clamp(Top, area.Top, Math.Max(area.Top, area.Bottom - Height));
        _preferred = new();
        FitPanels();
        PanelViewport.ScrollToLeftEnd();
        var saved = SavePanels();
        if (e.Parameter is SettingsVm settings)
        {
            settings.MessageTone = saved ? Tone.Ok : Tone.Warn;
            settings.Message = saved ? I18n.Text("Window size and panel widths restored.") : I18n.Text("Layout reset for this session. Could not save panel widths.");
        }
    }

    // SystemParameters.WorkArea reports only the primary display.
    private Rect CurrentWorkArea()
    {
        var handle = new WindowInteropHelper(this).Handle;
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (handle == IntPtr.Zero || !GetMonitorInfo(MonitorFromWindow(handle, 2), ref info)) return SystemParameters.WorkArea;
        var dpi = VisualTreeHelper.GetDpi(this);
        return new Rect(new Point(info.Left / dpi.DpiScaleX, info.Top / dpi.DpiScaleY),
                        new Point(info.Right / dpi.DpiScaleX, info.Bottom / dpi.DpiScaleY));
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size, MonitorLeft, MonitorTop, MonitorRight, MonitorBottom, Left, Top, Right, Bottom, Flags;
    }

    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr window, int flags);
    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")] private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
}
