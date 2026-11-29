// Hallow Browser 1.23 - the calm look's last pieces: a quiet "more" expander (the details stay one click away, so a page reads short),
// and the themed password field used by every PasswordBox (Theme.xaml "PasswordField", like "Field" for text boxes).
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace HallowBrowser
{
    public static class Quiet
    {
        // a muted link-like toggle with a chevron; the lines under it are hidden until it's clicked
        public static FrameworkElement More(string title, params string[] lines)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
            var chev = Ui.Icon("chevron-right", 9, "Muted"); chev.Margin = new Thickness(0, 0, 8, 0);
            var head = new ToggleButton { Content = Ui.Row(chev, Ui.T(title, 12, true, "Muted")), Style = Ui.S("Ghost"), HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(4, 3, 8, 3), Tag = "more" };
            System.Windows.Automation.AutomationProperties.SetName(head, title);
            var body = new StackPanel { Margin = new Thickness(21, 4, 0, 0), Visibility = Visibility.Collapsed };
            foreach (var l in lines) body.Children.Add(Ui.Muted("•  " + l, 11.5, 4));
            head.Checked += (a, b) => { body.Visibility = Visibility.Visible; chev.Data = Icons.Get("chevron-down"); };
            head.Unchecked += (a, b) => { body.Visibility = Visibility.Collapsed; chev.Data = Icons.Get("chevron-right"); };
            sp.Children.Add(head); sp.Children.Add(body);
            return sp;
        }
        // tests / --snap: open every expander under an element
        public static int OpenAll(DependencyObject root)
        {
            int n = 0; if (root == null) return 0;
            var tb = root as ToggleButton; if (tb != null && (tb.Tag as string) == "more") { tb.IsChecked = true; n++; }
            foreach (var c in LogicalTreeHelper.GetChildren(root)) { var d = c as DependencyObject; if (d != null) n += OpenAll(d); }
            return n;
        }
    }
}
