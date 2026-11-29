using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Playnite.SDK;
using Playnite.SDK.Controls;

namespace BackloggdSync
{
    /// <summary>Página do plugin em Configurações > Extensões: conexão, opções de envio e (recolhido) o modo captura.</summary>
    public class SyncSettingsControl : PluginUserControl
    {
        private readonly BackloggdSyncPlugin _plugin;
        private readonly PluginSettings _settings;
        private readonly StackPanel _main;
        private TextBlock _status;
        private DispatcherTimer _timer;
        private StackPanel _pendPanel;
        private Button _syncLibraryBtn;
        private string _pendSig = "\u0001";

        public SyncSettingsControl(BackloggdSyncPlugin plugin, PluginSettings settings)
        {
            _plugin = plugin;
            _settings = settings;

            _main = new StackPanel { Margin = new Thickness(15) };
            Loaded += (s, e) => { _plugin.Engine.StateChanged += OnEngineStateChanged; StartTimer(); Refresh(); };
            Unloaded += (s, e) => { _plugin.Engine.StateChanged -= OnEngineStateChanged; StopTimer(); };
            IsVisibleChanged += (s, e) => { if (IsVisible) { StartTimer(); Refresh(); } };
            Content = new ScrollViewer { Content = _main, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            Build();
        }

        private void OnEngineStateChanged()
        {
            Dispatcher.BeginInvoke(new Action(Refresh));
        }

        private static TextBlock Text(string text, double size, FontWeight weight, double opacity, Thickness margin)
        {
            return new TextBlock { Text = text, FontSize = size, FontWeight = weight, Opacity = opacity, TextWrapping = TextWrapping.Wrap, Margin = margin };
        }

        private CheckBox Check(string key, bool value, Action<bool> set)
        {
            var cb = new CheckBox { Content = L.T(key), IsChecked = value, Margin = new Thickness(0, 6, 0, 0) };
            cb.Checked += (s, e) => { set(true); _settings.Save(); };
            cb.Unchecked += (s, e) => { set(false); _settings.Save(); };
            return cb;
        }

        private Button Btn(string key, Action click)
        {
            var b = new Button { Content = L.T(key), Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 0, 8, 6) };
            b.Click += (s, e) => click();
            return b;
        }

        private void Build()
        {
            _main.Children.Add(Text("Backloggd Sync", 20, FontWeights.Bold, 1, new Thickness(0)));
            _main.Children.Add(Text(L.T("sync.intro"), 12, FontWeights.Normal, 0.7, new Thickness(0, 6, 0, 0)));

            _status = Text(StatusText(), 13, FontWeights.SemiBold, 1, new Thickness(0, 14, 0, 0));
            _main.Children.Add(_status);

            var row = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            row.Children.Add(Btn("btn.login", OpenLogin));
            row.Children.Add(Btn("btn.check", CheckLogin));
            row.Children.Add(Btn("btn.sendnow", () => _plugin.RunQueueInBackground(0)));
            row.Children.Add(Btn("btn.checkupdate", () => _plugin.Updates.CheckForUpdates(true)));
            row.Children.Add(Btn("btn.diag", ExportDiagnostics));
            row.Children.Add(Btn("btn.sponsor", () => { try { System.Diagnostics.Process.Start("https://ko-fi.com/uWaazy"); } catch { } }));
            _main.Children.Add(row);

            _main.Children.Add(Check("opt.auto", _settings.AutoSyncOnStop, v => _settings.AutoSyncOnStop = v));
            _main.Children.Add(Check("opt.time", _settings.SyncPlaytime, v => _settings.SyncPlaytime = v));
            _main.Children.Add(Check("opt.pullhours", _settings.PullGreaterHours, v => _settings.PullGreaterHours = v));
            _main.Children.Add(Check("opt.status", _settings.SyncStatus, v => _settings.SyncStatus = v));
            _main.Children.Add(Check("opt.rating", _settings.SyncRating, v => _settings.SyncRating = v));
            _main.Children.Add(Check("opt.reviews", _settings.SyncReviews, v => _settings.SyncReviews = v));
            _main.Children.Add(Check("opt.master", _settings.MasterOnFullAchievements, v => _settings.MasterOnFullAchievements = v));
            var uninstalledRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            uninstalledRow.Children.Add(Check("opt.uninstalled", _settings.SyncUninstalledGames, v =>
            {
                _settings.SyncUninstalledGames = v;
                if (_syncLibraryBtn != null) _syncLibraryBtn.IsEnabled = v;
            }));
            uninstalledRow.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(217, 119, 6)),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6, 1, 6, 1),
                Margin = new Thickness(8, 6, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = L.T("badge.beta"),
                    FontSize = 10,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.White
                }
            });
            _main.Children.Add(uninstalledRow);
            _main.Children.Add(Text(L.T("opt.uninstalled.note"), 11, FontWeights.Normal, 0.6, new Thickness(20, 2, 0, 0)));
            _syncLibraryBtn = Btn("btn.synclibrary", RunLibrarySync);
            _syncLibraryBtn.HorizontalAlignment = HorizontalAlignment.Left;
            _syncLibraryBtn.Margin = new Thickness(20, 6, 0, 4);
            _syncLibraryBtn.IsEnabled = _settings.SyncUninstalledGames;
            _main.Children.Add(_syncLibraryBtn);
            _main.Children.Add(Check("opt.ignoresoftware", _settings.IgnoreSoftware, v => _settings.IgnoreSoftware = v));
            _main.Children.Add(Text(L.T("opt.ignorednames"), 12, FontWeights.Normal, 0.9, new Thickness(0, 8, 0, 4)));
            var ignoredBox = new TextBox
            {
                Text = _settings.IgnoredGameNames ?? "",
                Padding = new Thickness(6, 4, 6, 4),
                Margin = new Thickness(0, 0, 0, 4),
                TextWrapping = TextWrapping.Wrap
            };
            ignoredBox.TextChanged += (s, e) => { _settings.IgnoredGameNames = ignoredBox.Text; _settings.Save(); };
            _main.Children.Add(ignoredBox);
            _main.Children.Add(Text(L.T("opt.note"), 11, FontWeights.Normal, 0.6, new Thickness(0, 8, 0, 0)));

            _main.Children.Add(Text(L.T("pend.header"), 15, FontWeights.SemiBold, 1, new Thickness(0, 22, 0, 0)));
            _main.Children.Add(Text(L.T("pend.note"), 11, FontWeights.Normal, 0.6, new Thickness(0, 2, 0, 6)));
            _pendPanel = new StackPanel();
            _main.Children.Add(_pendPanel);
            RefreshPending(true);
        }

        private string StatusText()
        {
            var user = string.IsNullOrEmpty(_settings.Username) ? L.T("status.none") : L.T("status.user", _settings.Username);
            var text = user + "  |  " + L.T("status.pending", _plugin.Engine.PendingCount);
            if (_plugin.Engine.IsRunning)
            {
                if (_plugin.Engine.ProgressTotal > 0)
                {
                    int pct = (int)Math.Round(100.0 * _plugin.Engine.ProgressCurrent / _plugin.Engine.ProgressTotal);
                    text += "  |  " + L.T("status.sending.progress", _plugin.Engine.ProgressCurrent, _plugin.Engine.ProgressTotal, pct);
                    if (!string.IsNullOrEmpty(_plugin.Engine.ProgressGame)) text += ": " + _plugin.Engine.ProgressGame;
                }
                else
                {
                    text += "  |  " + L.T("status.sending");
                }
            }
            else
            {
                var problem = _plugin.Engine.LastProblem;
                if (problem == "login" || problem == "unknown") text += "  |  " + L.T("reason.login");
                else if (problem == "blocked") text += "  |  " + L.T("reason.blocked");
                else if (problem == "stuck") text += "  |  " + L.T("reason.stuck");
                else if (problem == "site") text += "  |  " + L.T("reason.site");
                else if (_plugin.Engine.LastSyncedCount > 0) text += "  |  " + L.T("status.synced", _plugin.Engine.LastSyncedCount);
            }
            return text;
        }

        /// <summary>Atualiza o contador de pendências sozinho enquanto a página está aberta (sem precisar verificar a conexão).</summary>
        private void StartTimer()
        {
            if (_timer != null) return;
            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _timer.Tick += (s, e) => Refresh();
            _timer.Start();
        }

        private void StopTimer()
        {
            if (_timer == null) return;
            _timer.Stop();
            _timer = null;
        }

        private void Refresh()
        {
            if (_status != null) _status.Text = StatusText();
            RefreshPending(false);
        }

        /// <summary>Lista do que está na fila e por quê. Só é refeita quando algo muda.</summary>
        private void RefreshPending(bool force)
        {
            if (_pendPanel == null) return;
            var views = _plugin.Engine.PendingViews();
            var sig = string.Join("|", views.Select(v => v.GameId + "~" + v.Detail + "~" + v.Reason));
            if (!force && sig == _pendSig) return;
            _pendSig = sig;

            _pendPanel.Children.Clear();
            if (views.Count == 0)
            {
                _pendPanel.Children.Add(Text(L.T("pend.none"), 12, FontWeights.Normal, 0.7, new Thickness(0)));
                return;
            }

            foreach (var v in views.Take(60))
            {
                var view = v;
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 8), LastChildFill = true };

                var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                DockPanel.SetDock(buttons, Dock.Right);

                if (view.NeedsLink && view.GameId != Guid.Empty)
                {
                    buttons.Children.Add(SmallBtn("pend.link", () =>
                    {
                        var game = _plugin.PlayniteApi.Database.Games.Get(view.GameId);
                        if (game != null) _plugin.LinkGame(game);
                        RefreshPending(true);
                    }));
                    buttons.Children.Add(SmallBtn("menu.ignore", () =>
                    {
                        _plugin.Engine.SetIgnored(view.GameId, true);
                        RefreshPending(true);
                    }));
                }
                buttons.Children.Add(SmallBtn("pend.discard", () =>
                {
                    _plugin.Engine.Discard(view.Item);
                    RefreshPending(true);
                }));

                var coverBox = new Border
                {
                    Width = 34,
                    Height = 46,
                    CornerRadius = new CornerRadius(3),
                    Margin = new Thickness(0, 0, 10, 0),
                    Background = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)),
                    ClipToBounds = true,
                    VerticalAlignment = VerticalAlignment.Center
                };
                DockPanel.SetDock(coverBox, Dock.Left);
                if (!string.IsNullOrEmpty(view.CoverPath))
                {
                    try
                    {
                        var bmp = new BitmapImage();
                        bmp.BeginInit();
                        bmp.UriSource = new Uri(view.CoverPath, UriKind.Absolute);
                        bmp.DecodePixelWidth = 68;
                        bmp.CacheOption = BitmapCacheOption.OnLoad;
                        bmp.EndInit();
                        coverBox.Child = new Image { Source = bmp, Stretch = Stretch.UniformToFill };
                    }
                    catch { }
                }

                var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                info.Children.Add(Text(view.GameName + "  -  " + view.Detail, 12, FontWeights.SemiBold, 1, new Thickness(0)));
                info.Children.Add(Text(view.Reason, 11, FontWeights.Normal, 0.65, new Thickness(0, 1, 0, 0)));

                row.Children.Add(buttons);
                row.Children.Add(coverBox);
                row.Children.Add(info);
                _pendPanel.Children.Add(row);
            }

            if (views.Count > 60)
                _pendPanel.Children.Add(Text(L.T("pend.more", views.Count - 60), 11, FontWeights.Normal, 0.6, new Thickness(0)));
        }

        private Button SmallBtn(string key, Action click)
        {
            var b = new Button { Content = L.T(key), Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(6, 0, 0, 0) };
            b.Click += (s, e) => click();
            return b;
        }

        private void OpenLogin()
        {
            _plugin.OpenLoginWindow();
            Refresh();
        }

        private async void CheckLogin()
        {
            try
            {
                _status.Text = L.T("status.checking");
                var user = await _plugin.Engine.CheckLoginAsync();
                if (string.IsNullOrEmpty(user)) _status.Text = L.T("status.none");
                else Refresh();
            }
            catch (Exception ex)
            {
                _status.Text = ex.Message;
            }
        }

        private void ExportDiagnostics()
        {
            try
            {
                int lines;
                var report = DiagnosticExporter.BuildReport(_plugin.PlayniteApi, _settings, _plugin.Engine, out lines);

                var dlg = new Microsoft.Win32.SaveFileDialog
                {
                    FileName = "backloggd-sync-diag-" + DateTime.Now.ToString("yyyyMMdd-HHmm") + ".txt",
                    DefaultExt = ".txt",
                    Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*"
                };
                if (dlg.ShowDialog() != true) return;

                System.IO.File.WriteAllText(dlg.FileName, report, System.Text.Encoding.UTF8);
                var msg = lines > 0 ? L.T("diag.saved", dlg.FileName, lines) : L.T("diag.empty", dlg.FileName);
                _plugin.PlayniteApi.Dialogs.ShowMessage(msg, L.T("app.name"));
            }
            catch (Exception ex)
            {
                _plugin.PlayniteApi.Dialogs.ShowErrorMessage(L.T("diag.error", ex.Message), L.T("app.name"));
            }
        }

        private void RunLibrarySync()
        {
            if (!_settings.SyncUninstalledGames) return;
            if (_plugin.Engine.IsRunning)
            {
                _plugin.PlayniteApi.Dialogs.ShowMessage(L.T("libsync.busy"), L.T("app.name"));
                return;
            }
            if (string.IsNullOrEmpty(_settings.Username))
            {
                _plugin.PlayniteApi.Dialogs.ShowMessage(L.T("notify.login"), L.T("app.name"));
                return;
            }

            _settings.LibraryScanDone = true;
            _settings.Save();

            SyncEngine.LibrarySyncSummary summary = null;
            string error = null;

            _plugin.PlayniteApi.Dialogs.ActivateGlobalProgress(args =>
            {
                args.ProgressMaxValue = 1;
                using (var cts = new CancellationTokenSource())
                using (args.CancelToken.Register(() => cts.Cancel()))
                {
                    try
                    {
                        summary = _plugin.Engine.SyncLibraryAsync((idx, total, name) =>
                        {
                            args.ProgressMaxValue = total > 0 ? total : 1;
                            args.CurrentProgressValue = idx;
                            if (!string.IsNullOrEmpty(name))
                                args.Text = L.T("libsync.progress", idx + 1, total, name);
                        }, cts.Token).GetAwaiter().GetResult();
                    }
                    catch (Exception ex)
                    {
                        error = ex.Message;
                    }
                }
            }, new GlobalProgressOptions(L.T("libsync.running"), true) { IsIndeterminate = false });

            Refresh();
            RefreshPending(true);

            if (!string.IsNullOrEmpty(error))
            {
                _plugin.PlayniteApi.Dialogs.ShowErrorMessage(error, L.T("app.name"));
                return;
            }
            if (summary == null) return;

            if (summary.Busy)
            {
                _plugin.PlayniteApi.Dialogs.ShowMessage(L.T("libsync.busy"), L.T("app.name"));
            }
            else if (summary.Problem == "blocked")
            {
                _plugin.PlayniteApi.Dialogs.ShowMessage(L.T("notify.blocked"), L.T("app.name"));
            }
            else if (summary.Problem == "login" || summary.Problem == "unknown")
            {
                _plugin.PlayniteApi.Dialogs.ShowMessage(L.T("notify.login"), L.T("app.name"));
            }
            else if (summary.Total == 0)
            {
                _plugin.PlayniteApi.Dialogs.ShowMessage(L.T("libsync.none"), L.T("app.name"));
            }
            else
            {
                var msg = L.T("libsync.summary", summary.Total, summary.Synced, summary.NeedsLink, summary.Failed);
                if (summary.Cancelled) msg += L.T("libsync.cancelled");
                _plugin.PlayniteApi.Dialogs.ShowMessage(msg, L.T("app.name"));
            }
        }
    }
}
