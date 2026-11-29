using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Playnite.SDK;
using Playnite.SDK.Models;

namespace BackloggdSync
{
    /// <summary>Fila de envio ao Backloggd: vincula jogos, grava o tempo por dia e confere status e nota.</summary>
    public class SyncEngine
    {
        private static readonly SemaphoreSlim Gate = new SemaphoreSlim(1, 1);
        private readonly object _lock = new object();

        private readonly IPlayniteAPI _api;
        private readonly PluginSettings _settings;
        private readonly ILogger _logger;

        public SyncEngine(IPlayniteAPI api, PluginSettings settings, ILogger logger)
        {
            _api = api;
            _settings = settings;
            _logger = logger;
        }

        public int PendingCount { get { lock (_lock) return _settings.Pending.Count; } }

        public int ActionablePendingCount
        {
            get
            {
                lock (_lock)
                {
                    return _settings.Pending.Count(p =>
                    {
                        if (!p.NeedsLink) return true;
                        Guid gid;
                        var link = Guid.TryParse(p.GameId, out gid) ? GetLink(gid) : null;
                        return link != null && link.BackloggdId > 0;
                    });
                }
            }
        }

        /// <summary>Definidos pelo plugin: abrir a janela de login / o vínculo de um jogo (usados pelas notificações clicáveis).</summary>
        public Action LoginRequested;
        public Action<Guid> LinkRequested;

        /// <summary>Motivo do último envio que não andou: "", "login", "unknown", "blocked", "stuck" ou "site".</summary>
        public string LastProblem { get; private set; } = "";
        public int LastSyncedCount { get; private set; }
        public int ProgressCurrent { get; private set; }
        public int ProgressTotal { get; private set; }
        public string ProgressGame { get; private set; } = "";
        public event Action StateChanged;

        private void RaiseStateChanged()
        {
            var h = StateChanged;
            if (h != null) h();
        }

        private int _failStreak;
        private long _lastActivityTicks;
        private readonly CancellationTokenSource _stopCts = new CancellationTokenSource();

        private void TouchActivity()
        {
            Interlocked.Exchange(ref _lastActivityTicks, DateTime.UtcNow.Ticks);
        }

        public void RequestStop()
        {
            try { _stopCts.Cancel(); } catch { }
        }

        /// <summary>Linha da lista de pendências nas configurações.</summary>
        public class PendingView
        {
            public PendingItem Item;
            public Guid GameId;
            public string GameName;
            public string Detail;
            public string Reason;
            public string CoverPath;
            public bool NeedsLink;
        }

        public List<PendingView> PendingViews()
        {
            var list = new List<PendingView>();
            List<PendingItem> items;
            lock (_lock) items = _settings.Pending.ToList();

            foreach (var p in items)
            {
                Guid gid;
                Guid.TryParse(p.GameId, out gid);
                var game = gid == Guid.Empty ? null : _api.Database.Games.Get(gid);

                var parts = new List<string>();
                if (p.AddMinutes > 0 || p.Target.HasValue)
                    parts.Add((string.IsNullOrEmpty(p.Day) ? "" : p.Day + ": ") + (p.Target.HasValue ? p.Target.Value : p.AddMinutes) + " min");
                else parts.Add(L.T("pend.statusonly"));

                string reason;
                var link = gid == Guid.Empty ? null : GetLink(gid);
                bool unlinked = link == null || link.BackloggdId <= 0;
                if (p.NeedsLink && unlinked)
                {
                    reason = L.T("reason.needlink");
                    if (game != null && game.ReleaseDate.HasValue)
                        reason += " (Playnite: " + game.ReleaseDate.Value.Year.ToString(CultureInfo.InvariantCulture) + ")";
                }
                else if (!string.IsNullOrEmpty(p.LastError)) reason = L.T("reason.error", p.LastError);
                else if (LastProblem == "login" || LastProblem == "unknown") reason = L.T("reason.login");
                else if (LastProblem == "blocked") reason = L.T("reason.blocked");
                else if (LastProblem == "stuck") reason = L.T("reason.stuck");
                else if (LastProblem == "site") reason = L.T("reason.site");
                else reason = L.T("reason.waiting");

                string coverPath = "";
                if (game != null && !string.IsNullOrEmpty(game.CoverImage))
                {
                    try
                    {
                        var full = _api.Database.GetFullFilePath(game.CoverImage);
                        if (!string.IsNullOrEmpty(full) && System.IO.File.Exists(full)) coverPath = full;
                    }
                    catch { }
                }

                list.Add(new PendingView
                {
                    Item = p,
                    GameId = gid,
                    GameName = game != null ? game.Name : "?",
                    Detail = string.Join(" ", parts),
                    Reason = reason,
                    CoverPath = coverPath,
                    NeedsLink = p.NeedsLink && unlinked
                });
            }

            return list.OrderByDescending(x => x.NeedsLink).ThenBy(x => x.GameName).ToList();
        }

        public void Discard(PendingItem item)
        {
            lock (_lock)
            {
                _settings.Pending.Remove(item);
                _settings.Save();
            }
        }

        // ---------------------------------------------------------------- fila

        public void Enqueue(Guid gameId, DateTime? day, int minutes)
        {
            var id = gameId.ToString();
            var dayKey = day.HasValue ? day.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "";

            lock (_lock)
            {
                var existing = _settings.Pending.FirstOrDefault(p => p.GameId == id && p.Day == dayKey && p.Target == null);
                _logger.Info("[BLS] Queued: game " + id + " day '" + dayKey + "' +" + minutes + " min");
                if (existing != null) existing.AddMinutes += minutes;
                else _settings.Pending.Add(new PendingItem { GameId = id, Day = dayKey, AddMinutes = minutes });
                _settings.Save();
            }
        }

        /// <summary>Libera os itens parados por falta de vínculo para uma nova tentativa automática (ação manual do usuário).</summary>
        public void RetryUnlinked()
        {
            lock (_lock)
            {
                foreach (var p in _settings.Pending) p.NeedsLink = false;
                _settings.Save();
            }
        }

        public GameLink GetLink(Guid gameId)
        {
            GameLink l;
            return _settings.Links.TryGetValue(gameId.ToString(), out l) ? l : null;
        }

        public void SetLink(Guid gameId, GameHit hit)
        {
            lock (_lock)
            {
                GameLink l;
                if (!_settings.Links.TryGetValue(gameId.ToString(), out l)) l = new GameLink();
                if (l.BackloggdId != hit.Id) { l.LastStatus = ""; l.LastRating = 0; }
                l.BackloggdId = hit.Id;
                l.Slug = hit.Slug ?? "";
                l.Title = hit.Title ?? "";
                l.Ignored = false;
                _settings.Links[gameId.ToString()] = l;
                foreach (var p in _settings.Pending.Where(x => x.GameId == gameId.ToString())) p.NeedsLink = false;
                _settings.Save();
            }
        }

        public void SetIgnored(Guid gameId, bool ignored)
        {
            lock (_lock)
            {
                GameLink l;
                if (!_settings.Links.TryGetValue(gameId.ToString(), out l)) l = new GameLink();
                l.Ignored = ignored;
                _settings.Links[gameId.ToString()] = l;
                if (ignored) _settings.Pending.RemoveAll(p => p.GameId == gameId.ToString());
                _settings.Save();
            }
        }

        // ---------------------------------------------------------------- regras

        /// <summary>Nota do Playnite (0-100) para a escala do site (1-10), ou 0 quando não há nota.</summary>
        public static int RatingFor(Game g)
        {
            if (g == null) return 0;
            if (g.UserScore.HasValue && g.UserScore.Value > 0)
            {
                var r = (int)Math.Round(g.UserScore.Value / 10.0, MidpointRounding.AwayFromZero);
                return Math.Max(1, Math.Min(10, r));
            }
            if (g.Favorite) return 10;
            return 0;
        }

        private static string StripAccents(string s)
        {
            var d = (s ?? "").Normalize(System.Text.NormalizationForm.FormD);
            var sb = new System.Text.StringBuilder();
            foreach (var c in d)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
            }
            return sb.ToString().ToLowerInvariant();
        }

        private static bool HasAny(string text, params string[] parts)
        {
            foreach (var p in parts) if (text.Contains(p)) return true;
            return false;
        }

        /// <summary>True quando o status do Playnite indica jogo concluído (zerado, 100%, platinado...).</summary>
        public bool IsCompletedStatus(Game g)
        {
            try
            {
                if (g == null || g.CompletionStatusId == Guid.Empty) return false;
                var cs = _api.Database.CompletionStatuses.Get(g.CompletionStatusId);
                if (cs == null || string.IsNullOrWhiteSpace(cs.Name)) return false;
                return HasAny(StripAccents(cs.Name), "complet", "100%", "platin", "beaten", "zerad", "finaliz", "termin", "conclu", "finished", "mastered", "masteriz");
            }
            catch { return false; }
        }

        /// <summary>
        /// Status de conclusão do Playnite -> botão do Backloggd ("play", "playing" ou "backlog"). Null = não mexer.
        /// O reconhecimento é por palavras (pt/en/es), pois o nome do status muda com o idioma do Playnite.
        /// </summary>
        public string MapStatus(Game g)
        {
            try
            {
                if (g == null || g.CompletionStatusId == Guid.Empty) return null;
                var cs = _api.Database.CompletionStatuses.Get(g.CompletionStatusId);
                if (cs == null || string.IsNullOrWhiteSpace(cs.Name)) return null;

                var n = StripAccents(cs.Name);
                if (HasAny(n, "not played", "nao jogado", "no jugado", "sin jugar", "unplayed")) return null;
                if (HasAny(n, "plan", "backlog", "pendente", "quero", "want", "por jugar")) return "backlog";
                if (HasAny(n, "playing", "jogando", "jugando")) return "playing";
                if (HasAny(n, "complet", "100%", "platin", "beaten", "zerad", "finaliz", "termin", "conclu", "finished", "passad",
                    "abandon", "desist", "dropped", "hold", "espera", "paus", "suspen", "played", "jogado", "jugado")) return "play";

                _logger.Debug("[BLS] Status '" + cs.Name + "' not recognized; the site status will not be changed.");
                return null;
            }
            catch (Exception ex)
            {
                _logger.Debug("[BLS] Could not read the completion status: " + ex.Message);
                return null;
            }
        }

        // ---------------------------------------------------------------- plataforma

        public class PlatformRule
        {
            public int Id;
            public string Name;
            public string[] Contains = new string[0];
            public string[] Exact = new string[0];
        }

        private static PlatformRule R(int id, string name, string[] contains, string[] equals)
        {
            return new PlatformRule { Id = id, Name = name, Contains = contains ?? new string[0], Exact = equals ?? new string[0] };
        }

        /// <summary>
        /// Plataformas do Backloggd (ids do IGDB). Só o 6 (Windows PC) foi confirmado na captura; os demais seguem o IGDB e são
        /// conferidos no log depois de cada envio. A ordem importa: as mais específicas vêm primeiro.
        /// </summary>
        public static readonly PlatformRule[] PlatformRules =
        {
            R(167, "PlayStation 5", new[] { "playstation 5" }, new[] { "ps5" }),
            R(48, "PlayStation 4", new[] { "playstation 4" }, new[] { "ps4" }),
            R(9, "PlayStation 3", new[] { "playstation 3" }, new[] { "ps3" }),
            R(8, "PlayStation 2", new[] { "playstation 2" }, new[] { "ps2" }),
            R(46, "PlayStation Vita", new[] { "vita" }, null),
            R(38, "PlayStation Portable", new[] { "playstation portable" }, new[] { "psp" }),
            R(7, "PlayStation", new[] { "playstation" }, new[] { "psx", "ps1", "psone" }),
            R(169, "Xbox Series X|S", new[] { "xbox series" }, null),
            R(49, "Xbox One", new[] { "xbox one" }, null),
            R(12, "Xbox 360", new[] { "xbox 360" }, null),
            R(11, "Xbox", new[] { "xbox" }, null),
            R(508, "Nintendo Switch 2", new[] { "switch 2" }, null),
            R(130, "Nintendo Switch", new[] { "switch" }, null),
            R(41, "Wii U", new[] { "wii u" }, null),
            R(5, "Wii", new[] { "wii" }, null),
            R(37, "Nintendo 3DS", new[] { "3ds" }, null),
            R(20, "Nintendo DS", new[] { "nintendo ds" }, new[] { "nds", "ds" }),
            R(21, "GameCube", new[] { "gamecube" }, null),
            R(4, "Nintendo 64", new[] { "nintendo 64" }, new[] { "n64" }),
            R(19, "Super Nintendo", new[] { "super nintendo", "super nes" }, new[] { "snes" }),
            R(18, "NES", new[] { "nintendo entertainment" }, new[] { "nes" }),
            R(24, "Game Boy Advance", new[] { "game boy advance" }, new[] { "gba" }),
            R(22, "Game Boy Color", new[] { "game boy color" }, new[] { "gbc" }),
            R(33, "Game Boy", new[] { "game boy" }, new[] { "gb" }),
            R(29, "Sega Mega Drive/Genesis", new[] { "genesis", "mega drive", "megadrive" }, null),
            R(23, "Dreamcast", new[] { "dreamcast" }, null),
            R(32, "Sega Saturn", new[] { "saturn" }, null),
            R(52, "Arcade", new[] { "arcade" }, null),
            R(13, "DOS", new[] { "ms-dos", "msdos" }, new[] { "dos" }),
            R(14, "Mac", new[] { "macos", "os x", "macintosh" }, new[] { "mac" }),
            R(3, "Linux", new[] { "linux" }, null),
            R(34, "Android", new[] { "android" }, null),
            R(39, "iOS", new[] { "iphone", "ipad" }, new[] { "ios" }),
            R(6, "Windows PC", new[] { "windows", "pc (", "pc windows" }, new[] { "pc" })
        };

        /// <summary>Regra de plataforma para um nome de plataforma do Playnite (null = sem equivalente conhecido).</summary>
        public static PlatformRule RuleFor(string platformName)
        {
            var n = StripAccents(platformName).Trim();
            if (n.Length == 0) return null;

            foreach (var r in PlatformRules)
            {
                if (r.Exact.Contains(n)) return r;
                foreach (var c in r.Contains) if (n.Contains(c)) return r;
            }
            return null;
        }

        private static readonly string[] PcSources = { "steam", "epic", "gog", "ea app", "origin", "ubisoft", "battle.net", "itch", "amazon", "humble", "game pass", "xbox" };

        /// <summary>Plataforma do Backloggd para um jogo do Playnite, ou null para não definir.</summary>
        public PlatformRule PlatformRuleFor(Game g)
        {
            try
            {
                if (g.Platforms != null)
                {
                    PlatformRule first = null;
                    foreach (var p in g.Platforms)
                    {
                        var r = RuleFor(p.Name);
                        if (r == null) continue;
                        if (r.Id == 6) return r;   // você joga no PC: se o jogo tem PC entre as plataformas, vale Windows PC
                        if (first == null) first = r;
                    }

                    // Jogo de loja de PC (Steam, Epic...) listado só com plataforma de console (ex.: Xbox): você joga no PC.
                    if (first != null && IsXbox(first) && g.Source != null && !string.IsNullOrEmpty(g.Source.Name))
                    {
                        var src0 = StripAccents(g.Source.Name);
                        if (PcSources.Where(x => x != "xbox" && x != "game pass").Any(x => src0.Contains(x))) return PlatformRules.First(x => x.Id == 6);
                    }

                    if (first != null) return first;
                }

                // Sem plataforma útil no Playnite: bibliotecas de PC conhecidas viram Windows PC.
                if ((g.Platforms == null || g.Platforms.Count == 0) && g.Source != null && !string.IsNullOrEmpty(g.Source.Name))
                {
                    var src = StripAccents(g.Source.Name);
                    if (PcSources.Any(x => src.Contains(x))) return PlatformRules.First(x => x.Id == 6);
                }
            }
            catch (Exception ex)
            {
                _logger.Debug("[BLS] Platform mapping failed: " + ex.Message);
            }

            return null;
        }

        private static bool IsXbox(PlatformRule r)
        {
            return r.Id == 11 || r.Id == 12 || r.Id == 49 || r.Id == 169;
        }

        public int? PlatformIdFor(Game g)
        {
            var r = PlatformRuleFor(g);
            return r == null ? (int?)null : r.Id;
        }

        // ---------------------------------------------------------------- vínculo

        private static readonly string[] SoftwareMarkers =
        {
            "software", "utilities", "utility", "application", "applications", "tool", "tools", "design & illustration",
            "animation & modeling", "audio production", "video production", "photo editing", "web publishing",
            "software training", "game development"
        };

        private static readonly string[] KnownApps =
        {
            "OCCT", "Wallpaper Engine", "MSI Afterburner", "HWiNFO", "CPU-Z", "GPU-Z", "FurMark", "AIDA64",
            "Cinebench", "OBS Studio", "Blender", "Lossless Scaling", "Process Lasso", "Beam Eye Tracker"
        };

        private static bool IsLikelySoftware(Game g)
        {
            try
            {
                var names = new List<string>();
                if (g.Genres != null) names.AddRange(g.Genres.Select(x => x.Name));
                if (g.Tags != null) names.AddRange(g.Tags.Select(x => x.Name));
                if (g.Categories != null) names.AddRange(g.Categories.Select(x => x.Name));
                return names.Any(n => !string.IsNullOrEmpty(n) && SoftwareMarkers.Contains(n.Trim().ToLowerInvariant()));
            }
            catch
            {
                return false;
            }
        }

        private bool IsIgnoredByName(Game g)
        {
            if (_settings.IgnoreSoftware)
            {
                var key = BackloggdApi.Normalize(g.Name);
                if (key.Length > 0 && KnownApps.Any(a => BackloggdApi.Normalize(a) == key)) return true;
            }

            var raw = _settings.IgnoredGameNames;
            if (string.IsNullOrWhiteSpace(raw)) return false;

            var gKey = BackloggdApi.Normalize(g.Name);
            if (gKey.Length == 0) return false;
            foreach (var part in raw.Split(new[] { ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var k = BackloggdApi.Normalize(part.Trim());
                if (k.Length > 0 && k == gKey) return true;
            }
            return false;
        }

        public bool IsFilteredOut(Game g)
        {
            if (g == null) return true;
            var link = GetLink(g.Id);
            if (link != null && link.Ignored) return true;
            if (IsIgnoredByName(g)) return true;
            if (_settings.IgnoreSoftware && g.Name != null && g.Name.TrimEnd().EndsWith("Dedicated Server", StringComparison.OrdinalIgnoreCase)) return true;
            if (_settings.IgnoreSoftware && IsLikelySoftware(g)) return true;
            return false;
        }

        private static readonly Regex YearSuffixRx = new Regex(@"[\(\[]\s*((?:19|20)\d{2})\s*[\)\]]", RegexOptions.Compiled);
        private static readonly Regex TagBracketRx = new Regex(@"\s*[\(\[]\s*(?:game\s+preview|preview|open\s+beta|closed\s+beta|beta|demo|alpha|playtest|early\s+access|showcase|lite|test\s+server)\s*[\)\]]", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex LeadingBetaRx = new Regex(@"^(?:open\s+beta|closed\s+beta|beta\s+aberto(?:\s+do|\s+de)?|beta\s+(?:do|de))\s+", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex TrailingTagRx = new Regex(@"(?:\s*[-:]\s*|\s+)(?:game\s+preview|preview|playtest|open\s+beta|closed\s+beta|beta|demo|alpha|showcase|lite|founders\s+edition|early\s+access|goty(?:\s+edition)?|game\s+of\s+the\s+year(?:\s+edition)?|the\s+complete\s+edition|complete\s+edition|definitive\s+edition|edi[çc][ãa]o\s+definitiva|vers[ãa]o\s+do\s+diretor|director'?s\s+cut|remastered)\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static int ExtractYearFromTitle(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return 0;
            var m = YearSuffixRx.Match(name);
            int y;
            return m.Success && int.TryParse(m.Groups[1].Value, out y) ? y : 0;
        }

        public static string CleanTitleForSearch(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "";
            var s = name.Replace("™", "").Replace("®", "");
            s = YearSuffixRx.Replace(s, " ");
            s = TagBracketRx.Replace(s, " ");
            s = LeadingBetaRx.Replace(s, "");
            s = TrailingTagRx.Replace(s, "");
            s = Regex.Replace(s, @"\s{2,}", " ").Trim(' ', '-', ':');
            return s;
        }

        private static string StripSubtitleMarks(string name)
        {
            return (name ?? "").Replace(":", " ").Replace(" - ", " ").Replace("™", "").Replace("®", "").Trim();
        }

        /// <summary>
        /// Procura o jogo no Backloggd. Ordem: título exato; se houver vários, o ano de lançamento do Playnite (igual, depois ±1);
        /// se não houver exato, um único candidato cujo título contém o outro. Se continuar ambíguo, devolve null (vínculo manual).
        /// </summary>
        public async Task<GameHit> AutoMatchAsync(BackloggdApi api, Game g)
        {
            var queries = new List<string>();
            Action<string> addQ = q =>
            {
                if (!string.IsNullOrWhiteSpace(q) && !queries.Any(x => string.Equals(x, q, StringComparison.OrdinalIgnoreCase)))
                    queries.Add(q);
            };
            addQ(g.Name);
            addQ(StripSubtitleMarks(g.Name));
            var cleaned = CleanTitleForSearch(g.Name);
            addQ(cleaned);
            addQ(StripSubtitleMarks(cleaned));

            var hits = new List<GameHit>();
            foreach (var q in queries)
            {
                hits = await api.SearchAsync(q);
                if (hits.Count > 0) break;
            }

            var rawKey = BackloggdApi.Normalize(g.Name);
            var cleanKey = BackloggdApi.Normalize(cleaned);
            var key = rawKey;
            var exact = hits.Where(h => BackloggdApi.Normalize(h.Title) == rawKey).ToList();
            if (exact.Count == 0 && cleanKey.Length > 0 && cleanKey != rawKey)
            {
                key = cleanKey;
                exact = hits.Where(h => BackloggdApi.Normalize(h.Title) == cleanKey).ToList();
            }

            int year = g.ReleaseDate.HasValue ? g.ReleaseDate.Value.Year : ExtractYearFromTitle(g.Name);

            GameHit pick = null;
            if (exact.Count == 1) pick = exact[0];
            else if (exact.Count > 1 && year > 0)
            {
                var same = exact.Where(h => h.Year == year.ToString(CultureInfo.InvariantCulture)).ToList();
                if (same.Count == 1) pick = same[0];
                else
                {
                    var near = exact.Where(h => { int y; return int.TryParse(h.Year, out y) && Math.Abs(y - year) <= 1; }).ToList();
                    if (near.Count == 1) pick = near[0];
                }
            }
            else if (exact.Count == 0 && key.Length >= 4)
            {
                var like = hits.Where(h =>
                {
                    var n = BackloggdApi.Normalize(h.Title);
                    return n.Length > 0 && (n.Contains(key) || key.Contains(n));
                }).ToList();
                if (like.Count == 1) pick = like[0];
                else if (like.Count > 1 && year > 0)
                {
                    var same = like.Where(h => h.Year == year.ToString(CultureInfo.InvariantCulture)).ToList();
                    if (same.Count == 1) pick = same[0];
                }
            }

            if (pick == null)
                _logger.Info("[BLS] Match for '" + g.Name + "' (" + (year > 0 ? year.ToString(CultureInfo.InvariantCulture) : "no year") + ") failed. Site candidates: " +
                    string.Join(" | ", hits.Take(8).Select(h => h.ToString())));

            return pick;
        }

        public async Task<List<GameHit>> SearchAsync(string query)
        {
            using (var web = new BackloggdWeb(_api, _logger))
            {
                var api = new BackloggdApi(web, _settings, _logger);
                return await api.SearchAsync(query);
            }
        }

        public async Task<List<GameHit>> SearchWithCoversAsync(string query)
        {
            using (var web = new BackloggdWeb(_api, _logger))
            {
                var api = new BackloggdApi(web, _settings, _logger);
                return await api.SearchWithCoversAsync(query);
            }
        }

        public async Task<string> CheckLoginAsync()
        {
            using (var web = new BackloggdWeb(_api, _logger))
            {
                var api = new BackloggdApi(web, _settings, _logger);
                var user = await api.GetLoggedUserAsync();
                if (!string.IsNullOrEmpty(user)) { _settings.Username = user; _settings.Save(); web.SaveCookies(); LastProblem = ""; }
                return user;
            }
        }

        // ---------------------------------------------------------------- execução

        private void Notify(string id, string text, NotificationType type, Action click = null)
        {
            try
            {
                _api.Notifications.Add(click == null
                    ? new NotificationMessage("BLS-" + id, text, type)
                    : new NotificationMessage("BLS-" + id, text, type, click));
            }
            catch { }
        }

        private void NotifyLogin(string key)
        {
            Notify("login", L.T(key), NotificationType.Info, () => { var h = LoginRequested; if (h != null) h(); });
        }

        public bool IsRunning { get { return Gate.CurrentCount == 0; } }

        private void ScheduleBlockedRetry()
        {
            Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(TimeSpan.FromMinutes(5), _stopCts.Token);
                    if (!_stopCts.IsCancellationRequested && PendingCount > 0)
                        await RunAsync();
                }
                catch { }
            });
        }

        /// <summary>Processa a fila. Retorna quantos itens foram concluídos. Só um envio por vez.</summary>
        public async Task<int> RunAsync()
        {
            if (!await Gate.WaitAsync(0)) return 0;

            LastSyncedCount = 0;
            ProgressCurrent = 0;
            ProgressTotal = 0;
            ProgressGame = "";
            TouchActivity();
            RaiseStateChanged();
            try
            {
                using (var coreCts = CancellationTokenSource.CreateLinkedTokenSource(_stopCts.Token))
                using (var delayCts = new CancellationTokenSource())
                {
                    var core = RunCoreAsync(coreCts.Token);
                    while (!core.IsCompleted)
                    {
                        var last = new DateTime(Interlocked.Read(ref _lastActivityTicks), DateTimeKind.Utc);
                        if (DateTime.UtcNow - last >= TimeSpan.FromMinutes(3))
                        {
                            coreCts.Cancel();
                            _logger.Warn("[BLS] The send had no progress for 3 minutes; giving up on this run (it will be tried again next time).");
                            LastProblem = "stuck";
                            Notify("stuck", L.T("notify.stuck"), NotificationType.Error);
                            await Task.WhenAny(core, Task.Delay(5000));
                            if (!core.IsCompleted)
                                _ = core.ContinueWith(t => { var _ = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
                            return 0;
                        }
                        await Task.WhenAny(core, Task.Delay(TimeSpan.FromSeconds(15), delayCts.Token));
                    }
                    delayCts.Cancel();
                    var res = await core;
                    LastSyncedCount = res;
                    return res;
                }
            }
            finally
            {
                ProgressCurrent = 0;
                ProgressTotal = 0;
                ProgressGame = "";
                Gate.Release();
                RaiseStateChanged();
            }
        }

        private async Task<int> RunCoreAsync(CancellationToken ct)
        {
            int done = 0, errors = 0;
            LastProblem = "";
            {
                List<PendingItem> work;
                lock (_lock)
                {
                    work = _settings.Pending.Where(p =>
                    {
                        if (!p.NeedsLink) return true;
                        Guid gid;
                        var link = Guid.TryParse(p.GameId, out gid) ? GetLink(gid) : null;
                        return link != null && link.BackloggdId > 0;
                    }).ToList();
                }
                if (work.Count == 0) { _logger.Info("[BLS] No actionable pending items (waiting for manual link)."); return 0; }
                _logger.Info("[BLS] Sending " + work.Count + " pending item(s).");

                using (var web = new BackloggdWeb(_api, _logger) { CancellationToken = ct })
                {
                    var api = new BackloggdApi(web, _settings, _logger);

                    string user;
                    try { user = await api.GetLoggedUserAsync(); }
                    catch (OperationCanceledException) when (ct.IsCancellationRequested) { return done; }
                    catch (ObjectDisposedException) when (_stopCts.IsCancellationRequested) { return done; }
                    catch (BackloggdBlockedException ex)
                    {
                        _logger.Warn("[BLS] " + ex.Message);
                        LastProblem = "blocked";
                        Notify("blocked", L.T("notify.blocked"), NotificationType.Error);
                        return 0;
                    }

                    if (string.IsNullOrEmpty(user))
                    {
                        _logger.Info("[BLS] No signed-in user detected; the send was not attempted (see the lines above for the reason).");
                        if (api.LoginProblem == "unknownpage")
                        {
                            LastProblem = "unknown";
                            NotifyLogin("notify.unknownpage");
                        }
                        else
                        {
                            LastProblem = "login";
                            NotifyLogin("notify.login");
                        }
                        return 0;
                    }

                    _settings.Username = user;
                    web.SaveCookies();
                    _logger.Info("[BLS] Signed in as " + user + ".");

                    ProgressTotal = work.Count;
                    bool retriedBlock = false;
                    for (int idx = 0; idx < work.Count; idx++)
                    {
                        var item = work[idx];
                        ct.ThrowIfCancellationRequested();
                        TouchActivity();
                        if (idx > 0)
                        {
                            if (idx % 40 == 0) await Task.Delay(5000, ct);
                            else if (work.Count > 10) await Task.Delay(350, ct);
                            TouchActivity();
                        }
                        Guid pgid;
                        var pgame = Guid.TryParse(item.GameId, out pgid) ? _api.Database.Games.Get(pgid) : null;
                        ProgressCurrent = idx + 1;
                        ProgressGame = pgame != null ? pgame.Name : "";
                        RaiseStateChanged();
                        try
                        {
                            if (await ProcessAsync(api, item)) done++;
                            TouchActivity();
                        }
                        catch (OperationCanceledException) when (ct.IsCancellationRequested)
                        {
                            return done;
                        }
                        catch (ObjectDisposedException) when (_stopCts.IsCancellationRequested)
                        {
                            return done;
                        }
                        catch (BackloggdBlockedException ex)
                        {
                            _logger.Warn("[BLS] " + ex.Message);
                            if (!retriedBlock)
                            {
                                retriedBlock = true;
                                _logger.Warn("[BLS] Rate limited; pausing 30s before retrying...");
                                await Task.Delay(TimeSpan.FromSeconds(30), ct);
                                TouchActivity();
                                idx--;
                                continue;
                            }
                            LastProblem = "blocked";
                            Notify("blocked", L.T("notify.blocked"), NotificationType.Error);
                            ScheduleBlockedRetry();
                            break;
                        }
                        catch (Exception ex)
                        {
                            errors++;
                            _logger.Error(ex, "[BLS] Failed to send item for game " + item.GameId + ": " + ex.Message);
                            lock (_lock)
                            {
                                item.Attempts++;
                                item.LastError = ex.Message;
                                _settings.Save();
                            }
                        }
                    }
                }

                if (done > 0)
                {
                    _failStreak = 0;
                    Notify("ok", L.T("notify.synced", done), NotificationType.Info);
                }
                else if (errors > 0 && LastProblem != "blocked")
                {
                    // Várias rodadas seguidas só com erro, com login ok: o site pode ter mudado.
                    _failStreak++;
                    _logger.Warn("[BLS] Run with only failures (" + _failStreak + " in a row).");
                    if (_failStreak >= 3)
                    {
                        LastProblem = "site";
                        Notify("site", L.T("notify.site"), NotificationType.Error);
                    }
                }
            }

            return done;
        }

        private void Finish(PendingItem item)
        {
            lock (_lock)
            {
                _settings.Pending.Remove(item);
                _settings.Save();
            }
            RaiseStateChanged();
        }

        /// <summary>Retorna true quando o item foi concluído (ou descartado por não ter mais o que fazer).</summary>
        private async Task<bool> ProcessAsync(BackloggdApi api, PendingItem item)
        {
            Guid gid;
            Game game = Guid.TryParse(item.GameId, out gid) ? _api.Database.Games.Get(gid) : null;
            if (game == null) { Finish(item); return false; }

            var link = GetLink(gid);
            if (IsFilteredOut(game)) { Finish(item); return false; }
            if (item.NeedsLink && (link == null || link.BackloggdId <= 0)) return false;
            _logger.Info("[BLS] Processing '" + game.Name + "' day '" + item.Day + "' +" + item.AddMinutes + " min (linked: " + (link != null && link.BackloggdId > 0) + ")");

            if (link == null || link.BackloggdId <= 0)
            {
                var hit = await AutoMatchAsync(api, game);
                if (hit == null)
                {
                    _logger.Info("[BLS] No unique automatic match for '" + game.Name + "'.");
                    item.LastError = "No unique match on Backloggd. Use the game menu: Backloggd > Link game.";
                    item.NeedsLink = true;
                    var gidCopy = gid;
                    Notify("link-" + item.GameId, L.T("notify.needlink", game.Name), NotificationType.Info, () => { var h = LinkRequested; if (h != null) h(gidCopy); });
                    lock (_lock) _settings.Save();
                    return false;
                }
                SetLink(gid, hit);
                link = GetLink(gid);
            }

            // 1) Tempo do dia
            Newtonsoft.Json.Linq.JObject siteLog = null;
            if (!string.IsNullOrEmpty(item.Day) && _settings.SyncPlaytime && (item.AddMinutes > 0 || item.Target.HasValue))
            {
                var day = DateTime.ParseExact(item.Day, "yyyy-MM-dd", CultureInfo.InvariantCulture);

                if (!item.Target.HasValue)
                {
                    siteLog = await api.GetLogAsync(link.BackloggdId);
                    item.Target = BackloggdApi.ReadDayMinutes(siteLog, day) + item.AddMinutes;
                    lock (_lock) _settings.Save();
                }

                var res = await api.UpsertDayAsync(link.BackloggdId, link.Slug, day, 0, item.Target, PlatformIdFor(game));
                _logger.Info("[BLS] '" + game.Name + "' " + item.Day + ": site had " + res.BaseMinutes + " min, target " + res.TargetMinutes + ", sent=" + res.Changed + ", verified=" + res.Verified);
                if (!res.Verified) throw new InvalidOperationException("The site did not confirm the new time for " + item.Day + ".");
                siteLog = null;
            }

            if (_settings.PullGreaterHours)
            {
                if (siteLog == null) siteLog = await api.GetLogAsync(link.BackloggdId);
                SortedDictionary<DateTime, int> datedMinutes;
                int siteMinutes = BackloggdApi.ReadSitePlaytime(siteLog, out datedMinutes);
                int localMinutes = (int)(game.Playtime / 60);
                if (siteMinutes > localMinutes)
                {
                    game.Playtime = (ulong)siteMinutes * 60UL;
                    _api.Database.Games.Update(game);
                    _logger.Info("[BLS] Playtime of '" + game.Name + "' updated from Backloggd: " + localMinutes + " -> " + siteMinutes + " min.");
                }
                int gaAdded = GameActivityWriter.MergeFromSite(_api.Paths.ExtensionsDataPath, game, siteMinutes, datedMinutes);
                if (gaAdded > 0)
                    _logger.Info("[BLS] Merged " + gaAdded + " session(s) into GameActivity for '" + game.Name + "'.");
                if (!link.HoursChecked)
                    lock (_lock) { link.HoursChecked = true; _settings.Save(); }
            }

            // 2) Status e nota (só quando mudaram no Playnite desde o último envio)
            if (_settings.SyncStatus)
            {
                var wanted = MapStatus(game);
                if (wanted != null && wanted != link.LastStatus)
                {
                    var sc = await api.ApplyStatusAsync(link.BackloggdId, wanted);
                    _logger.Info("[BLS] '" + game.Name + "' status '" + wanted + "': " + (sc ? "sent" : "already set on the site"));
                    lock (_lock) { link.LastStatus = wanted; _settings.Save(); }
                }
            }

            // Troféu (Mastered): só com 100% das conquistas desbloqueadas (plugins de conquistas do Playnite).
            // Sem isso, o troféu nunca é marcado. Reparo único: tira o troféu indevido que versões antigas marcavam.
            if (_settings.MasterOnFullAchievements && !link.MasterSent && AchievementReader.IsComplete(_api.Paths.ExtensionsDataPath, game.Id))
            {
                var mr = await api.UpsertDaysAsync(link.BackloggdId, link.Slug, new SortedDictionary<DateTime, int>(), null, true);
                if (mr.MasterOk)
                {
                    _logger.Info("[BLS] '" + game.Name + "': 100% achievements -> trophy sent.");
                    lock (_lock) { link.MasterSent = true; link.MasterChecked = true; _settings.Save(); }
                }
            }
            else if (!link.MasterChecked)
            {
                if (!IsCompletedStatus(game) && !AchievementReader.IsComplete(_api.Paths.ExtensionsDataPath, game.Id))
                {
                    await api.UpsertDaysAsync(link.BackloggdId, link.Slug, new SortedDictionary<DateTime, int>(), null, false);
                }
                lock (_lock) { link.MasterChecked = true; _settings.Save(); }
            }

            if (_settings.SyncRating)
            {
                var r = RatingFor(game);
                if (r > 0 && r != link.LastRating)
                {
                    var rc = await api.ApplyRatingAsync(link.BackloggdId, r);
                    _logger.Info("[BLS] '" + game.Name + "' rating " + r + ": " + (rc ? "sent" : "already set on the site"));
                    lock (_lock) { link.LastRating = r; _settings.Save(); }
                }
                else if (r == 0)
                {
                    if (siteLog == null) siteLog = await api.GetLogAsync(link.BackloggdId);
                    int siteRating = BackloggdApi.ReadSiteRating(siteLog);
                    if (siteRating > 0)
                    {
                        lock (_lock) { link.LastRating = siteRating; _settings.Save(); }
                        game.UserScore = siteRating * 10;
                        _api.Database.Games.Update(game);
                        _logger.Info("[BLS] '" + game.Name + "' rating pulled from Backloggd: " + siteRating + " (" + game.UserScore + "/100).");
                    }
                }
            }

            if (_settings.SyncReviews)
            {
                var localNotes = (game.Notes ?? "").Replace("\r\n", "\n").Trim();
                var lastReview = (link.LastReview ?? "").Replace("\r\n", "\n").Trim();
                if (localNotes.Length > 0 && localNotes != lastReview)
                {
                    await api.UpsertDaysAsync(link.BackloggdId, link.Slug, new SortedDictionary<DateTime, int>(), null, null, localNotes);
                    _logger.Info("[BLS] '" + game.Name + "' review sent to Backloggd.");
                    lock (_lock) { link.LastReview = localNotes; _settings.Save(); }
                }
                else if (localNotes.Length == 0)
                {
                    if (siteLog == null) siteLog = await api.GetLogAsync(link.BackloggdId);
                    var siteReview = BackloggdApi.ReadSiteReview(siteLog).Replace("\r\n", "\n").Trim();
                    if (siteReview.Length > 0)
                    {
                        lock (_lock) { link.LastReview = siteReview; _settings.Save(); }
                        game.Notes = siteReview;
                        _api.Database.Games.Update(game);
                        _logger.Info("[BLS] '" + game.Name + "' review pulled from Backloggd.");
                    }
                }
            }

            _logger.Info("[BLS] Done: '" + game.Name + "'.");
            Finish(item);
            return true;
        }

        public bool HasPendingEdit(Game g)
        {
            if (IsFilteredOut(g)) return false;
            var link = GetLink(g.Id);
            if (link == null || link.BackloggdId <= 0)
                return (g.IsInstalled || _settings.SyncUninstalledGames) && NeedsLibrarySync(g);

            if (_settings.SyncStatus)
            {
                var wanted = MapStatus(g);
                if (wanted != null && wanted != link.LastStatus) return true;
            }
            if (_settings.SyncRating)
            {
                var r = RatingFor(g);
                if (r > 0 && r != link.LastRating) return true;
            }
            if (_settings.SyncReviews)
            {
                var notes = (g.Notes ?? "").Replace("\r\n", "\n").Trim();
                var last = (link.LastReview ?? "").Replace("\r\n", "\n").Trim();
                if (notes.Length > 0 && notes != last) return true;
            }
            return false;
        }

        public class LibrarySyncSummary
        {
            public int Total { get; set; }
            public int Synced { get; set; }
            public int NeedsLink { get; set; }
            public int Failed { get; set; }
            public bool Busy { get; set; }
            public bool Cancelled { get; set; }
            public string Problem { get; set; } = "";
        }

        public bool NeedsLibrarySync(Game game)
        {
            if (IsFilteredOut(game)) return false;
            var link = GetLink(game.Id);
            if (!_settings.SyncUninstalledGames && !game.IsInstalled) return false;

            if (_settings.SyncStatus)
            {
                var wanted = MapStatus(game);
                if (wanted != null && (link == null || wanted != link.LastStatus)) return true;
            }
            if (_settings.SyncRating)
            {
                var r = RatingFor(game);
                if (r > 0 && (link == null || r != link.LastRating)) return true;
            }
            if (_settings.SyncReviews)
            {
                var notes = (game.Notes ?? "").Replace("\r\n", "\n").Trim();
                if (notes.Length > 0 && (link == null || notes != (link.LastReview ?? "").Replace("\r\n", "\n").Trim())) return true;
            }
            if ((link == null || link.BackloggdId <= 0) && (_settings.SyncPlaytime || _settings.PullGreaterHours) && game.Playtime >= 60)
                return true;
            if (_settings.PullGreaterHours && (link == null || !link.HoursChecked))
                return true;
            if (_settings.MasterOnFullAchievements && (link == null || !link.MasterSent) && AchievementReader.IsComplete(_api.Paths.ExtensionsDataPath, game.Id))
                return true;
            if (link != null && link.BackloggdId > 0 && !link.MasterChecked)
                return true;

            return false;
        }

        public int EnqueueLibraryGames()
        {
            int added = 0;
            HashSet<string> existing;
            lock (_lock)
            {
                existing = new HashSet<string>(_settings.Pending.Where(p => string.IsNullOrEmpty(p.Day)).Select(p => p.GameId));
            }

            foreach (var g in _api.Database.Games)
            {
                if (!NeedsLibrarySync(g)) continue;
                var id = g.Id.ToString();
                if (existing.Contains(id)) continue;
                Enqueue(g.Id, null, 0);
                existing.Add(id);
                added++;
            }
            return added;
        }

        public async Task<LibrarySyncSummary> SyncLibraryAsync(Action<int, int, string> onProgress, CancellationToken ct)
        {
            if (!await Gate.WaitAsync(0)) return new LibrarySyncSummary { Busy = true };

            var summary = new LibrarySyncSummary();
            try
            {
                var candidates = _api.Database.Games.Where(NeedsLibrarySync).OrderBy(g => g.Name).ToList();
                summary.Total = candidates.Count;
                if (candidates.Count == 0) return summary;

                using (var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _stopCts.Token))
                using (var web = new BackloggdWeb(_api, _logger) { CancellationToken = linked.Token })
                {
                    var api = new BackloggdApi(web, _settings, _logger);

                    string user;
                    try { user = await api.GetLoggedUserAsync(); }
                    catch (OperationCanceledException) when (linked.Token.IsCancellationRequested) { summary.Cancelled = true; return summary; }
                    catch (ObjectDisposedException) when (_stopCts.IsCancellationRequested) { summary.Cancelled = true; return summary; }
                    catch (BackloggdBlockedException ex)
                    {
                        _logger.Warn("[BLS] " + ex.Message);
                        LastProblem = "blocked";
                        summary.Problem = "blocked";
                        return summary;
                    }

                    if (string.IsNullOrEmpty(user))
                    {
                        LastProblem = api.LoginProblem == "unknownpage" ? "unknown" : "login";
                        summary.Problem = LastProblem;
                        return summary;
                    }

                    _settings.Username = user;
                    web.SaveCookies();
                    ProgressTotal = candidates.Count;
                    bool retriedBlock = false;

                    for (int i = 0; i < candidates.Count; i++)
                    {
                        if (linked.Token.IsCancellationRequested) { summary.Cancelled = true; break; }
                        if (i > 0)
                        {
                            if (i % 40 == 0) await Task.Delay(5000, linked.Token);
                            else if (candidates.Count > 10) await Task.Delay(350, linked.Token);
                        }
                        var g = candidates[i];
                        ProgressCurrent = i + 1;
                        ProgressGame = g.Name;
                        RaiseStateChanged();
                        if (onProgress != null) onProgress(i, candidates.Count, g.Name);

                        var item = new PendingItem { GameId = g.Id.ToString(), Day = "", AddMinutes = 0 };
                        try
                        {
                            if (await ProcessAsync(api, item))
                            {
                                summary.Synced++;
                            }
                            else if (item.NeedsLink)
                            {
                                summary.NeedsLink++;
                                lock (_lock)
                                {
                                    if (!_settings.Pending.Any(p => p.GameId == item.GameId && string.IsNullOrEmpty(p.Day)))
                                    {
                                        _settings.Pending.Add(item);
                                        _settings.Save();
                                    }
                                }
                            }
                        }
                        catch (OperationCanceledException) when (linked.Token.IsCancellationRequested)
                        {
                            summary.Cancelled = true;
                            break;
                        }
                        catch (ObjectDisposedException) when (_stopCts.IsCancellationRequested)
                        {
                            summary.Cancelled = true;
                            break;
                        }
                        catch (BackloggdBlockedException ex)
                        {
                            _logger.Warn("[BLS] " + ex.Message);
                            if (!retriedBlock)
                            {
                                retriedBlock = true;
                                _logger.Warn("[BLS] Rate limited; pausing 30s before retrying...");
                                await Task.Delay(TimeSpan.FromSeconds(30), linked.Token);
                                i--;
                                continue;
                            }
                            LastProblem = "blocked";
                            summary.Problem = "blocked";
                            break;
                        }
                        catch (Exception ex)
                        {
                            summary.Failed++;
                            _logger.Error(ex, "[BLS] Library sync failed for '" + g.Name + "': " + ex.Message);
                        }
                    }
                    if (onProgress != null && !summary.Cancelled) onProgress(candidates.Count, candidates.Count, "");
                }
            }
            finally
            {
                ProgressCurrent = 0;
                ProgressTotal = 0;
                ProgressGame = "";
                LastSyncedCount = summary.Synced;
                Gate.Release();
                RaiseStateChanged();
            }
            return summary;
        }
    }
}
