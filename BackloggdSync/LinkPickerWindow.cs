using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Playnite.SDK;

namespace BackloggdSync
{
    internal static class LinkPickerWindow
    {
        private class PickerRow
        {
            public GameHit Hit { get; set; }
            public string Title { get { return Hit.ToString(); } }
            public string Url { get { return "backloggd.com/games/" + Hit.Slug; } }
            public string Cover { get { return string.IsNullOrEmpty(Hit.CoverUrl) ? null : Hit.CoverUrl; } }
        }

        public static GameHit Show(IPlayniteAPI api, string title, string initialQuery, List<GameHit> initialHits, Func<string, List<GameHit>> searchFn)
        {
            var win = api.Dialogs.CreateWindow(new WindowCreationOptions
            {
                ShowMinimizeButton = false,
                ShowMaximizeButton = true,
                ShowCloseButton = true
            });
            win.Title = title;
            win.Width = 680;
            win.Height = 560;
            win.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            win.Owner = api.Dialogs.GetCurrentAppWindow();

            var root = new Grid { Margin = new Thickness(14) };
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var list = new ListBox
            {
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 0, 10)
            };
            ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
            list.ItemTemplate = BuildTemplate();
            list.ItemsSource = initialHits.Select(h => new PickerRow { Hit = h }).ToList();
            if (list.Items.Count > 0) list.SelectedIndex = 0;

            Grid.SetRow(list, 0);
            root.Children.Add(list);

            var searchRow = new DockPanel { Margin = new Thickness(0, 0, 0, 10), LastChildFill = true };
            var searchBtn = new Button
            {
                Content = L.T("link.searchbtn"),
                Padding = new Thickness(14, 5, 14, 5),
                Margin = new Thickness(8, 0, 0, 0)
            };
            DockPanel.SetDock(searchBtn, Dock.Right);
            var searchBox = new TextBox
            {
                Text = initialQuery ?? "",
                Padding = new Thickness(6, 5, 6, 5),
                VerticalContentAlignment = VerticalAlignment.Center
            };
            searchRow.Children.Add(searchBtn);
            searchRow.Children.Add(searchBox);
            Grid.SetRow(searchRow, 1);
            root.Children.Add(searchRow);

            var btnRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            var okBtn = new Button
            {
                Content = L.T("link.select"),
                Padding = new Thickness(16, 6, 16, 6),
                Margin = new Thickness(0, 0, 8, 0),
                IsDefault = true
            };
            var cancelBtn = new Button
            {
                Content = L.T("link.cancel"),
                Padding = new Thickness(16, 6, 16, 6),
                IsCancel = true
            };
            btnRow.Children.Add(okBtn);
            btnRow.Children.Add(cancelBtn);
            Grid.SetRow(btnRow, 2);
            root.Children.Add(btnRow);

            GameHit chosen = null;

            Action doSearch = () =>
            {
                var q = (searchBox.Text ?? "").Trim();
                if (q.Length == 0) return;
                var hits = searchFn(q);
                if (hits == null) return;
                list.ItemsSource = hits.Select(h => new PickerRow { Hit = h }).ToList();
                if (list.Items.Count > 0) list.SelectedIndex = 0;
            };

            Action accept = () =>
            {
                var row = list.SelectedItem as PickerRow;
                if (row == null) return;
                chosen = row.Hit;
                win.DialogResult = true;
                win.Close();
            };

            searchBtn.Click += (s, e) => doSearch();
            searchBox.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    e.Handled = true;
                    doSearch();
                }
            };
            okBtn.Click += (s, e) => accept();
            list.MouseDoubleClick += (s, e) => accept();

            win.Content = root;
            win.ShowDialog();
            return chosen;
        }

        private static DataTemplate BuildTemplate()
        {
            var dock = new FrameworkElementFactory(typeof(DockPanel));
            dock.SetValue(FrameworkElement.MarginProperty, new Thickness(4));
            dock.SetValue(DockPanel.LastChildFillProperty, true);

            var border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(FrameworkElement.WidthProperty, 44.0);
            border.SetValue(FrameworkElement.HeightProperty, 58.0);
            border.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 10, 0));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(3));
            border.SetValue(Border.BackgroundProperty, new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)));
            border.SetValue(UIElement.ClipToBoundsProperty, true);
            border.SetValue(DockPanel.DockProperty, Dock.Left);

            var img = new FrameworkElementFactory(typeof(Image));
            img.SetValue(Image.StretchProperty, Stretch.UniformToFill);
            img.SetBinding(Image.SourceProperty, new Binding("Cover"));
            border.AppendChild(img);
            dock.AppendChild(border);

            var stack = new FrameworkElementFactory(typeof(StackPanel));
            stack.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

            var titleTb = new FrameworkElementFactory(typeof(TextBlock));
            titleTb.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
            titleTb.SetValue(TextBlock.FontSizeProperty, 13.0);
            titleTb.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            titleTb.SetBinding(TextBlock.TextProperty, new Binding("Title"));

            var urlTb = new FrameworkElementFactory(typeof(TextBlock));
            urlTb.SetValue(UIElement.OpacityProperty, 0.7);
            urlTb.SetValue(TextBlock.FontSizeProperty, 11.5);
            urlTb.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 2, 0, 0));
            urlTb.SetBinding(TextBlock.TextProperty, new Binding("Url"));

            stack.AppendChild(titleTb);
            stack.AppendChild(urlTb);
            dock.AppendChild(stack);

            return new DataTemplate { VisualTree = dock };
        }
    }
}
