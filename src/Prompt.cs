using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;

namespace Fresco
{
    /// <summary>A small dark text-input dialog.</summary>
    internal static class Prompt
    {
        public static string Ask(Window owner, string title, string message, string initial)
        {
            var w = MainWindow.LoadXaml("Prompt.xaml");
            w.Owner = owner;
            ((TextBlock)w.FindName("TitleText")).Text = title;
            ((TextBlock)w.FindName("MessageText")).Text = message;
            var box = (TextBox)w.FindName("Input");
            box.Text = initial ?? "";
            string result = null;
            ((Button)w.FindName("OkBtn")).Click += (s, e) => { result = box.Text; w.DialogResult = true; };
            ((Button)w.FindName("CancelBtn")).Click += (s, e) => w.DialogResult = false;
            w.SourceInitialized += (s, e) => Native.StyleWindow(new WindowInteropHelper(w).Handle);
            w.Loaded += (s, e) => { box.Focus(); box.SelectAll(); };
            w.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter) { result = box.Text; w.DialogResult = true; }
                else if (e.Key == Key.Escape) w.DialogResult = false;
            };
            return w.ShowDialog() == true ? result : null;
        }
    }
}
