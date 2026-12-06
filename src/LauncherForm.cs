using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace EZGoGamer
{
    public class LauncherForm : Form
    {
        private readonly string _defaultBaseDir;
        private WebView2 _webView;
        private PersistedConfig _config;
        private List<GameEntry> _games = new List<GameEntry>();
        private readonly HashSet<string> _runningIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private bool _isFullscreen = true;
        private Rectangle _windowedBounds = new Rectangle(120, 80, 1366, 768);
        private readonly JavaScriptSerializer _json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

        public LauncherForm(string baseDir)
        {
            _defaultBaseDir = baseDir;
            _config = GameScanner.LoadConfig(_defaultBaseDir);
            _games = GameScanner.ScanLibrary(_config.settings.libraryDir, _config);

            Text = "EZ-Go Gamer";
            BackColor = Color.FromArgb(10, 12, 18);
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(1024, 600);
            KeyPreview = true;

            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch { }

            ApplyWindowMode(_config.settings.startFullscreen);

            _webView = new WebView2
            {
                Dock = DockStyle.Fill,
                DefaultBackgroundColor = Color.FromArgb(10, 12, 18)
            };
            Controls.Add(_webView);

            Load += async (s, e) => await InitializeWebViewAsync();
            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.F11)
                {
                    ToggleFullscreen();
                    e.Handled = true;
                }
            };
        }

        private void ApplyWindowMode(bool fullscreen)
        {
            _isFullscreen = fullscreen;
            if (fullscreen)
            {
                if (FormBorderStyle != FormBorderStyle.None && WindowState == FormWindowState.Normal)
                {
                    _windowedBounds = Bounds;
                }
                FormBorderStyle = FormBorderStyle.None;
                WindowState = FormWindowState.Normal;
                Bounds = Screen.FromControl(this).Bounds;
            }
            else
            {
                FormBorderStyle = FormBorderStyle.Sizable;
                WindowState = FormWindowState.Normal;
                Bounds = _windowedBounds;
            }
        }

        private void ToggleFullscreen()
        {
            ApplyWindowMode(!_isFullscreen);
            SendEvent("windowModeChanged", new { fullscreen = _isFullscreen });
        }

        private async Task InitializeWebViewAsync()
        {
            string userDataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "EZGoGamer", "WebView2Data");
            Directory.CreateDirectory(userDataFolder);

            var env = await CoreWebView2Environment.CreateAsync(null, userDataFolder);
            await _webView.EnsureCoreWebView2Async(env);

            var core = _webView.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = false;

            core.AddWebResourceRequestedFilter("https://ezgo.app/*", CoreWebView2WebResourceContext.All);
            core.AddWebResourceRequestedFilter("https://ezgo.asset/*", CoreWebView2WebResourceContext.All);
            core.WebResourceRequested += OnWebResourceRequested;
            core.WebMessageReceived += OnWebMessageReceived;

            core.Navigate("https://ezgo.app/index.html");

            // Fetch any missing official Steam HD posters in background and push update to UI
            TriggerBackgroundPosterFetch();
        }

        private void TriggerBackgroundPosterFetch()
        {
            var snapshot = _games.ToList();
            Task.Run(() =>
            {
                try
                {
                    bool updated = PosterFetcher.FetchMissingPostersSync(snapshot);
                    if (updated && !IsDisposed)
                    {
                        BeginInvoke((Action)(() =>
                        {
                            if (!IsDisposed)
                            {
                                // Persist any auto-discovered Steam AppIDs so future launches load instantaneously
                                bool savedAny = false;
                                foreach (var g in snapshot)
                                {
                                    if (!string.IsNullOrEmpty(g.steamAppId))
                                    {
                                        SavedGameOverride ov = GetOrCreateOverride(g.id);
                                        if (string.IsNullOrEmpty(ov.steamAppId))
                                        {
                                            ov.steamAppId = g.steamAppId;
                                            savedAny = true;
                                        }
                                    }
                                }
                                if (savedAny) GameScanner.SaveConfig(_config);
                                SendEvent("stateUpdated", BuildStatePayload());
                            }
                        }));
                    }
                }
                catch { }
            });
        }

        private void OnWebResourceRequested(object sender, CoreWebView2WebResourceRequestedEventArgs e)
        {
            try
            {
                Uri uri = new Uri(e.Request.Uri);
                var env = _webView.CoreWebView2.Environment;

                if (uri.Host.Equals("ezgo.app", StringComparison.OrdinalIgnoreCase))
                {
                    if (uri.AbsolutePath.EndsWith("/hls.min.js", StringComparison.OrdinalIgnoreCase))
                    {
                        string js = LoadEmbeddedText("hls.min.js");
                        byte[] jsBytes = Encoding.UTF8.GetBytes(js);
                        MemoryStream jsMs = new MemoryStream(jsBytes);
                        e.Response = env.CreateWebResourceResponse(jsMs, 200, "OK", "Content-Type: application/javascript; charset=utf-8");
                        return;
                    }
                    string html = LoadEmbeddedText("ui.html");
                    byte[] bytes = Encoding.UTF8.GetBytes(html);
                    MemoryStream ms = new MemoryStream(bytes);
                    e.Response = env.CreateWebResourceResponse(ms, 200, "OK", "Content-Type: text/html; charset=utf-8");
                    return;
                }

                if (uri.Host.Equals("ezgo.asset", StringComparison.OrdinalIgnoreCase))
                {
                    string filePath = ParseQueryParam(uri.Query, "p");
                    if (!string.IsNullOrEmpty(filePath) && File.Exists(filePath))
                    {
                        byte[] bytes = File.ReadAllBytes(filePath);
                        MemoryStream ms = new MemoryStream(bytes);
                        string mime = GetMimeType(filePath);
                        e.Response = env.CreateWebResourceResponse(
                            ms, 200, "OK",
                            "Content-Type: " + mime + "\r\nCache-Control: public, max-age=3600");
                        return;
                    }
                    e.Response = env.CreateWebResourceResponse(null, 404, "Not Found", "");
                }
            }
            catch
            {
                // Ignore resource errors
            }
        }

        private void OnWebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            try
            {
                string raw = e.WebMessageAsJson;
                var msg = _json.Deserialize<Dictionary<string, object>>(raw);
                if (msg == null || !msg.ContainsKey("action")) return;

                string action = Convert.ToString(msg["action"]);
                string reqId = msg.ContainsKey("reqId") ? Convert.ToString(msg["reqId"]) : "";
                var payload = msg.ContainsKey("payload") ? msg["payload"] as Dictionary<string, object> : null;

                switch (action)
                {
                    case "getState":
                        Reply(reqId, BuildStatePayload());
                        break;

                    case "rescan":
                        _games = GameScanner.ScanLibrary(_config.settings.libraryDir, _config);
                        Reply(reqId, BuildStatePayload());
                        TriggerBackgroundPosterFetch();
                        break;

                    case "launchGame":
                        HandleLaunchGame(reqId, payload);
                        break;

                    case "launchPath":
                        HandleLaunchPath(reqId, payload);
                        break;

                    case "openFolder":
                        HandleOpenFolder(reqId, payload);
                        break;

                    case "readReadme":
                        HandleReadReadme(reqId, payload);
                        break;

                    case "pickFile":
                        HandlePickFile(reqId, payload);
                        break;

                    case "pickFolder":
                        HandlePickFolder(reqId);
                        break;

                    case "saveGameMeta":
                        HandleSaveGameMeta(reqId, payload);
                        break;

                    case "addCustomGame":
                        HandleAddCustomGame(reqId, payload);
                        break;

                    case "deleteCustomGame":
                        HandleDeleteCustomGame(reqId, payload);
                        break;

                    case "saveSettings":
                        HandleSaveSettings(reqId, payload);
                        break;

                    case "listSaves":
                        HandleListSaves(reqId, payload);
                        break;

                    case "createSaveSnapshot":
                        HandleCreateSaveSnapshot(reqId, payload);
                        break;

                    case "restoreSaveSnapshot":
                        HandleRestoreSaveSnapshot(reqId, payload);
                        break;

                    case "deleteSaveSnapshot":
                        HandleDeleteSaveSnapshot(reqId, payload);
                        break;

                    case "bindSaveDir":
                        HandleBindSaveDir(reqId, payload);
                        break;

                    case "fetchByAppId":
                        HandleFetchByAppId(reqId, payload);
                        break;

                    case "checkUpdate":
                        HandleCheckUpdate(reqId);
                        break;

                    case "openUrl":
                        HandleOpenUrl(reqId, payload);
                        break;

                    case "toggleFullscreen":
                        ToggleFullscreen();
                        Reply(reqId, new { fullscreen = _isFullscreen });
                        break;

                    case "minimize":
                        WindowState = FormWindowState.Minimized;
                        Reply(reqId, new { ok = true });
                        break;

                    case "closeApp":
                        Reply(reqId, new { ok = true });
                        Close();
                        break;
                }
            }
            catch (Exception ex)
            {
                SendEvent("toast", new { message = "操作失败：" + ex.Message, type = "error" });
            }
        }

        private object BuildStatePayload()
        {
            var projected = _games.Select(g => new
            {
                g.id,
                g.folderName,
                g.folderPath,
                g.title,
                g.subtitle,
                g.genre,
                g.description,
                g.category,
                g.exePath,
                g.launchArgs,
                g.iconUrl,
                coverUrl = !string.IsNullOrEmpty(g.coverPath)
                    ? GameScanner.BuildLocalFileUrl(g.coverPath)
                    : (!string.IsNullOrEmpty(g.autoCoverPath)
                        ? GameScanner.BuildLocalFileUrl(g.autoCoverPath)
                        : (!string.IsNullOrEmpty(g.detectedArtPath) ? GameScanner.BuildLocalFileUrl(g.detectedArtPath) : "")),
                bgUrl = !string.IsNullOrEmpty(g.bgPath)
                    ? GameScanner.BuildLocalFileUrl(g.bgPath)
                    : (!string.IsNullOrEmpty(g.posterPath)
                        ? GameScanner.BuildLocalFileUrl(g.posterPath)
                        : (!string.IsNullOrEmpty(g.autoCoverPath)
                            ? GameScanner.BuildLocalFileUrl(g.autoCoverPath)
                            : (!string.IsNullOrEmpty(g.detectedArtPath) ? GameScanner.BuildLocalFileUrl(g.detectedArtPath) : ""))),
                g.coverPath,
                g.bgPath,
                g.steamAppId,
                g.trailerUrl,
                g.saveDir,
                g.bgmPath,
                bgmUrl = !string.IsNullOrEmpty(g.bgmPath) ? GameScanner.BuildLocalFileUrl(g.bgmPath) : "",
                g.accentColor,
                g.accentColor2,
                g.readmePath,
                g.readmePreview,
                g.versionTag,
                g.playSeconds,
                g.launchCount,
                g.lastPlayed,
                g.favorite,
                g.hidden,
                g.isCustom,
                tags = g.tags ?? new List<string>(),
                running = _runningIds.Contains(g.id),
                g.extraActions
            }).ToList();

            return new
            {
                games = projected,
                settings = _config.settings,
                sessions = _config.sessions ?? new List<PlaySession>(),
                totalSnapshots = SaveManager.CountAllSnapshots(),
                appVersion = "1.3.0",
                fullscreen = _isFullscreen
            };
        }

        private void HandleLaunchGame(string reqId, Dictionary<string, object> payload)
        {
            string id = GetStr(payload, "id");
            GameEntry game = _games.FirstOrDefault(g => g.id == id);
            if (game == null || string.IsNullOrEmpty(game.exePath) || !File.Exists(game.exePath))
            {
                Reply(reqId, new { ok = false, error = "找不到游戏启动文件：" + (game != null ? game.exePath : "") });
                return;
            }

            StartTrackedProcess(game, game.exePath, game.launchArgs);
            Reply(reqId, new { ok = true });
        }

        private void HandleLaunchPath(string reqId, Dictionary<string, object> payload)
        {
            string id = GetStr(payload, "id");
            string targetPath = GetStr(payload, "path");
            if (string.IsNullOrEmpty(targetPath) || !File.Exists(targetPath))
            {
                Reply(reqId, new { ok = false, error = "找不到目标文件：" + targetPath });
                return;
            }

            GameEntry game = _games.FirstOrDefault(g => g.id == id);
            if (game != null && targetPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                StartTrackedProcess(game, targetPath, "");
            }
            else
            {
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = targetPath,
                    WorkingDirectory = Path.GetDirectoryName(targetPath),
                    UseShellExecute = true
                };
                Process.Start(psi);
            }
            Reply(reqId, new { ok = true });
        }

        private void StartTrackedProcess(GameEntry game, string exePath, string args)
        {
            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = exePath,
                Arguments = args ?? "",
                WorkingDirectory = Path.GetDirectoryName(exePath),
                UseShellExecute = true
            };

            DateTime startedAt = DateTime.Now;
            Process proc = Process.Start(psi);

            // Update launch count & last played immediately
            SavedGameOverride ov = GetOrCreateOverride(game.id);
            ov.launchCount++;
            ov.lastPlayed = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            game.launchCount = ov.launchCount;
            game.lastPlayed = ov.lastPlayed;
            GameScanner.SaveConfig(_config);

            _runningIds.Add(game.id);
            SendEvent("gameStatus", new { id = game.id, running = true, launchCount = game.launchCount, lastPlayed = game.lastPlayed, playSeconds = game.playSeconds });

            if (_config.settings.minimizeOnLaunch)
            {
                WindowState = FormWindowState.Minimized;
            }

            if (proc != null)
            {
                Task.Run(() =>
                {
                    try
                    {
                        proc.WaitForExit();
                    }
                    catch { }
                    finally
                    {
                        long elapsed = (long)Math.Max(0, (DateTime.Now - startedAt).TotalSeconds);
                        BeginInvoke((Action)(() =>
                        {
                            _runningIds.Remove(game.id);
                            if (elapsed >= 3)
                            {
                                SavedGameOverride ov2 = GetOrCreateOverride(game.id);
                                ov2.playSeconds += elapsed;
                                game.playSeconds = ov2.playSeconds;
                                if (_config.sessions == null) _config.sessions = new List<PlaySession>();
                                _config.sessions.Add(new PlaySession
                                {
                                    gameId = game.id,
                                    date = DateTime.Now.ToString("yyyy-MM-dd"),
                                    seconds = elapsed
                                });
                                GameScanner.SaveConfig(_config);
                            }
                            SendEvent("gameStatus", new
                            {
                                id = game.id,
                                running = false,
                                launchCount = game.launchCount,
                                lastPlayed = game.lastPlayed,
                                playSeconds = game.playSeconds
                            });
                        }));
                    }
                });
            }
            else
            {
                // Shell-delegated process without direct handle: clear running flag after 4s
                Task.Delay(4000).ContinueWith(_ =>
                {
                    if (!IsDisposed)
                    {
                        BeginInvoke((Action)(() =>
                        {
                            _runningIds.Remove(game.id);
                            SendEvent("gameStatus", new { id = game.id, running = false, launchCount = game.launchCount, lastPlayed = game.lastPlayed, playSeconds = game.playSeconds });
                        }));
                    }
                });
            }
        }

        private void HandleOpenFolder(string reqId, Dictionary<string, object> payload)
        {
            string folder = GetStr(payload, "folderPath");
            if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
            {
                Process.Start("explorer.exe", "\"" + folder + "\"");
                Reply(reqId, new { ok = true });
            }
            else
            {
                Reply(reqId, new { ok = false, error = "目录不存在" });
            }
        }

        private void HandleReadReadme(string reqId, Dictionary<string, object> payload)
        {
            string path = GetStr(payload, "readmePath");
            string content = GameScanner.ReadTextSmart(path);
            Reply(reqId, new { ok = true, content = content });
        }

        private void HandlePickFile(string reqId, Dictionary<string, object> payload)
        {
            string kind = GetStr(payload, "kind");
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                if (kind == "image")
                {
                    dlg.Title = "选择图片（封面或背景壁纸）";
                    dlg.Filter = "图片文件 (*.png;*.jpg;*.jpeg;*.webp;*.bmp)|*.png;*.jpg;*.jpeg;*.webp;*.bmp|所有文件 (*.*)|*.*";
                }
                else if (kind == "audio")
                {
                    dlg.Title = "选择游戏专属背景音乐 (BGM)";
                    dlg.Filter = "音频文件 (*.mp3;*.wav;*.ogg;*.m4a;*.flac)|*.mp3;*.wav;*.ogg;*.m4a;*.flac|所有文件 (*.*)|*.*";
                }
                else
                {
                    dlg.Title = "选择游戏启动程序 (.exe)";
                    dlg.Filter = "可执行程序 (*.exe;*.bat;*.cmd)|*.exe;*.bat;*.cmd|所有文件 (*.*)|*.*";
                }

                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    Reply(reqId, new
                    {
                        ok = true,
                        path = dlg.FileName,
                        url = GameScanner.BuildLocalFileUrl(dlg.FileName)
                    });
                }
                else
                {
                    Reply(reqId, new { ok = false, cancelled = true });
                }
            }
        }
        private void HandlePickFolder(string reqId)
        {
            using (FolderBrowserDialog dlg = new FolderBrowserDialog())
            {
                dlg.Description = "选择游戏库根目录";
                dlg.SelectedPath = _config.settings.libraryDir;
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    Reply(reqId, new { ok = true, path = dlg.SelectedPath });
                }
                else
                {
                    Reply(reqId, new { ok = false, cancelled = true });
                }
            }
        }
        private void HandleSaveGameMeta(string reqId, Dictionary<string, object> payload)
        {
            string id = GetStr(payload, "id");
            if (string.IsNullOrEmpty(id))
            {
                Reply(reqId, new { ok = false });
                return;
            }

            SavedGameOverride ov = GetOrCreateOverride(id);
            if (payload.ContainsKey("title")) ov.title = GetStr(payload, "title");
            if (payload.ContainsKey("subtitle")) ov.subtitle = GetStr(payload, "subtitle");
            if (payload.ContainsKey("genre")) ov.genre = GetStr(payload, "genre");
            if (payload.ContainsKey("description")) ov.description = GetStr(payload, "description");
            if (payload.ContainsKey("category")) ov.category = GetStr(payload, "category");
            if (payload.ContainsKey("exePath")) ov.exePath = GetStr(payload, "exePath");
            if (payload.ContainsKey("launchArgs")) ov.launchArgs = GetStr(payload, "launchArgs");
            if (payload.ContainsKey("coverPath")) ov.coverPath = GetStr(payload, "coverPath");
            if (payload.ContainsKey("bgPath")) ov.bgPath = GetStr(payload, "bgPath");
            if (payload.ContainsKey("bgmPath")) ov.bgmPath = GetStr(payload, "bgmPath");
            if (payload.ContainsKey("saveDir")) ov.saveDir = GetStr(payload, "saveDir");
            if (payload.ContainsKey("steamAppId")) ov.steamAppId = GetStr(payload, "steamAppId").Trim();
            if (payload.ContainsKey("favorite")) ov.favorite = Convert.ToBoolean(payload["favorite"]);
            if (payload.ContainsKey("hidden")) ov.hidden = Convert.ToBoolean(payload["hidden"]);
            if (payload.ContainsKey("tags") && payload["tags"] is System.Collections.IList)
            {
                ov.tags = ParseTagsList((System.Collections.IList)payload["tags"]);
            }

            GameScanner.SaveConfig(_config);
            _games = GameScanner.ScanLibrary(_config.settings.libraryDir, _config);
            Reply(reqId, BuildStatePayload());
            TriggerBackgroundPosterFetch();
        }

        private void HandleAddCustomGame(string reqId, Dictionary<string, object> payload)
        {
            string exePath = GetStr(payload, "exePath");
            if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath))
            {
                Reply(reqId, new { ok = false, error = "请选择有效的可执行文件" });
                return;
            }

            string id = "custom:" + Guid.NewGuid().ToString("N").Substring(0, 10);
            SavedGameOverride ov = new SavedGameOverride
            {
                id = id,
                isCustom = true,
                exePath = exePath,
                folderPath = Path.GetDirectoryName(exePath),
                title = GetStr(payload, "title"),
                subtitle = GetStr(payload, "subtitle"),
                genre = GetStr(payload, "genre"),
                description = GetStr(payload, "description"),
                category = string.IsNullOrEmpty(GetStr(payload, "category")) ? "game" : GetStr(payload, "category"),
                coverPath = GetStr(payload, "coverPath"),
                bgPath = GetStr(payload, "bgPath"),
                bgmPath = GetStr(payload, "bgmPath"),
                steamAppId = GetStr(payload, "steamAppId").Trim(),
                tags = (payload.ContainsKey("tags") && payload["tags"] is System.Collections.IList)
                    ? ParseTagsList((System.Collections.IList)payload["tags"])
                    : new List<string>(),
                launchArgs = GetStr(payload, "launchArgs")
            };
            _config.overrides[id] = ov;
            GameScanner.SaveConfig(_config);
            _games = GameScanner.ScanLibrary(_config.settings.libraryDir, _config);
            Reply(reqId, new { ok = true, id = id, state = BuildStatePayload() });
            TriggerBackgroundPosterFetch();
        }

        private void HandleDeleteCustomGame(string reqId, Dictionary<string, object> payload)
        {
            string id = GetStr(payload, "id");
            if (_config.overrides.ContainsKey(id) && _config.overrides[id].isCustom)
            {
                _config.overrides.Remove(id);
                GameScanner.SaveConfig(_config);
                _games = GameScanner.ScanLibrary(_config.settings.libraryDir, _config);
            }
            Reply(reqId, BuildStatePayload());
        }

        private void HandleSaveSettings(string reqId, Dictionary<string, object> payload)
        {
            if (payload != null)
            {
                if (payload.ContainsKey("userName")) _config.settings.userName = GetStr(payload, "userName");
                if (payload.ContainsKey("theme")) _config.settings.theme = GetStr(payload, "theme");
                if (payload.ContainsKey("language")) _config.settings.language = GetStr(payload, "language");
                if (payload.ContainsKey("sortBy")) _config.settings.sortBy = GetStr(payload, "sortBy");
                if (payload.ContainsKey("soundEnabled")) _config.settings.soundEnabled = Convert.ToBoolean(payload["soundEnabled"]);
                if (payload.ContainsKey("bgmEnabled")) _config.settings.bgmEnabled = Convert.ToBoolean(payload["bgmEnabled"]);
                if (payload.ContainsKey("trailerAutoplay")) _config.settings.trailerAutoplay = Convert.ToBoolean(payload["trailerAutoplay"]);
                if (payload.ContainsKey("startFullscreen")) _config.settings.startFullscreen = Convert.ToBoolean(payload["startFullscreen"]);
                if (payload.ContainsKey("minimizeOnLaunch")) _config.settings.minimizeOnLaunch = Convert.ToBoolean(payload["minimizeOnLaunch"]);
                if (payload.ContainsKey("showHidden")) _config.settings.showHidden = Convert.ToBoolean(payload["showHidden"]);
                if (payload.ContainsKey("tutorialSeen")) _config.settings.tutorialSeen = Convert.ToBoolean(payload["tutorialSeen"]);
                if (payload.ContainsKey("libraryDir"))
                {
                    string dir = GetStr(payload, "libraryDir");
                    if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                    {
                        _config.settings.libraryDir = dir;
                    }
                }
                if (payload.ContainsKey("extraLibraryDirs") && payload["extraLibraryDirs"] is System.Collections.IList)
                {
                    var list = new List<string>();
                    foreach (object item in (System.Collections.IList)payload["extraLibraryDirs"])
                    {
                        string d = Convert.ToString(item ?? "").Trim();
                        if (!string.IsNullOrEmpty(d) && Directory.Exists(d) && !list.Contains(d, StringComparer.OrdinalIgnoreCase))
                            list.Add(d);
                    }
                    _config.settings.extraLibraryDirs = list;
                }
            }
            GameScanner.SaveConfig(_config);
            _games = GameScanner.ScanLibrary(_config.settings.libraryDir, _config);
            Reply(reqId, BuildStatePayload());
            TriggerBackgroundPosterFetch();
        }

        private void HandleListSaves(string reqId, Dictionary<string, object> payload)
        {
            string id = GetStr(payload, "id");
            GameEntry game = _games.FirstOrDefault(g => g.id == id);
            string saveDir = game != null ? (game.saveDir ?? "") : "";
            var snaps = SaveManager.ListSnapshots(id);
            Reply(reqId, new
            {
                ok = true,
                saveDir = saveDir,
                saveDirExists = !string.IsNullOrEmpty(saveDir) && Directory.Exists(saveDir),
                snapshots = snaps
            });
        }

        private void HandleCreateSaveSnapshot(string reqId, Dictionary<string, object> payload)
        {
            string id = GetStr(payload, "id");
            string note = GetStr(payload, "note");
            GameEntry game = _games.FirstOrDefault(g => g.id == id);
            if (game == null)
            {
                Reply(reqId, new { ok = false, error = "找不到对应游戏" });
                return;
            }
            try
            {
                var snap = SaveManager.CreateSnapshot(id, game.saveDir, note);
                Reply(reqId, new
                {
                    ok = true,
                    snapshot = snap,
                    snapshots = SaveManager.ListSnapshots(id),
                    totalSnapshots = SaveManager.CountAllSnapshots()
                });
            }
            catch (Exception ex)
            {
                Reply(reqId, new { ok = false, error = ex.Message });
            }
        }

        private void HandleRestoreSaveSnapshot(string reqId, Dictionary<string, object> payload)
        {
            string id = GetStr(payload, "id");
            string snapshotId = GetStr(payload, "snapshotId");
            GameEntry game = _games.FirstOrDefault(g => g.id == id);
            if (game == null)
            {
                Reply(reqId, new { ok = false, error = "找不到对应游戏" });
                return;
            }
            try
            {
                SaveManager.RestoreSnapshot(id, game.saveDir, snapshotId);
                Reply(reqId, new
                {
                    ok = true,
                    snapshots = SaveManager.ListSnapshots(id),
                    totalSnapshots = SaveManager.CountAllSnapshots()
                });
            }
            catch (Exception ex)
            {
                Reply(reqId, new { ok = false, error = ex.Message });
            }
        }

        private void HandleDeleteSaveSnapshot(string reqId, Dictionary<string, object> payload)
        {
            string id = GetStr(payload, "id");
            string snapshotId = GetStr(payload, "snapshotId");
            SaveManager.DeleteSnapshot(id, snapshotId);
            Reply(reqId, new
            {
                ok = true,
                snapshots = SaveManager.ListSnapshots(id),
                totalSnapshots = SaveManager.CountAllSnapshots()
            });
        }

        private void HandleBindSaveDir(string reqId, Dictionary<string, object> payload)
        {
            string id = GetStr(payload, "id");
            GameEntry game = _games.FirstOrDefault(g => g.id == id);
            using (FolderBrowserDialog dlg = new FolderBrowserDialog())
            {
                dlg.Description = "选择该游戏的本地存档目录";
                if (game != null && !string.IsNullOrEmpty(game.saveDir) && Directory.Exists(game.saveDir))
                {
                    dlg.SelectedPath = game.saveDir;
                }
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    SavedGameOverride ov = GetOrCreateOverride(id);
                    ov.saveDir = dlg.SelectedPath;
                    if (game != null) game.saveDir = dlg.SelectedPath;
                    GameScanner.SaveConfig(_config);
                    Reply(reqId, new
                    {
                        ok = true,
                        saveDir = dlg.SelectedPath,
                        saveDirExists = Directory.Exists(dlg.SelectedPath),
                        snapshots = SaveManager.ListSnapshots(id),
                        state = BuildStatePayload()
                    });
                }
                else
                {
                    Reply(reqId, new { ok = false, cancelled = true });
                }
            }
        }

        private void HandleFetchByAppId(string reqId, Dictionary<string, object> payload)
        {
            string id = GetStr(payload, "id");
            string appId = GetStr(payload, "steamAppId").Trim();
            if (string.IsNullOrEmpty(appId) || !appId.All(char.IsDigit))
            {
                Reply(reqId, new { ok = false, error = "请输入纯数字的 Steam AppID（例如 391540）" });
                return;
            }

            SavedGameOverride ov = GetOrCreateOverride(id);
            ov.steamAppId = appId;
            GameScanner.SaveConfig(_config);

            GameEntry game = _games.FirstOrDefault(g => g.id == id);
            if (game == null)
            {
                Reply(reqId, new { ok = false, error = "找不到对应游戏" });
                return;
            }
            game.steamAppId = appId;

            Task.Run(() =>
            {
                try
                {
                    PosterFetcher.FetchMissingPostersSync(new List<GameEntry> { game });
                    PosterFetcher.AttachCachedPosters(game);
                    if (!IsDisposed)
                    {
                        BeginInvoke((Action)(() =>
                        {
                            if (!IsDisposed)
                            {
                                bool gotArt = !string.IsNullOrEmpty(game.posterPath) || !string.IsNullOrEmpty(game.autoCoverPath);
                                Reply(reqId, new
                                {
                                    ok = gotArt,
                                    error = gotArt ? "" : "未能从 Steam 获取该 AppID 的海报，请检查网络或 AppID 是否正确",
                                    state = BuildStatePayload()
                                });
                            }
                        }));
                    }
                }
                catch (Exception ex)
                {
                    if (!IsDisposed)
                    {
                        BeginInvoke((Action)(() =>
                        {
                            if (!IsDisposed) Reply(reqId, new { ok = false, error = ex.Message });
                        }));
                    }
                }
            });
        }

        private void HandleCheckUpdate(string reqId)
        {
            const string currentVersion = "1.3.0";
            Task.Run(() =>
            {
                try
                {
                    System.Net.ServicePointManager.SecurityProtocol =
                        System.Net.SecurityProtocolType.Tls12 | System.Net.SecurityProtocolType.Tls11 | System.Net.SecurityProtocolType.Tls;
                    var req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(
                        "https://api.github.com/repos/kk-chill/EZ-Go-Gamer/releases/latest");
                    req.Timeout = 7000;
                    req.UserAgent = "EZ-Go-Gamer/" + currentVersion;
                    using (var resp = (System.Net.HttpWebResponse)req.GetResponse())
                    using (var s = resp.GetResponseStream())
                    using (var sr = new StreamReader(s, Encoding.UTF8))
                    {
                        string json = sr.ReadToEnd();
                        var obj = _json.Deserialize<Dictionary<string, object>>(json);
                        string tag = obj != null && obj.ContainsKey("tag_name") ? Convert.ToString(obj["tag_name"]) : "";
                        string htmlUrl = obj != null && obj.ContainsKey("html_url") ? Convert.ToString(obj["html_url"]) : "https://github.com/kk-chill/EZ-Go-Gamer/releases";
                        string cleanTag = tag.Trim().TrimStart('v', 'V');

                        bool hasUpdate = false;
                        try
                        {
                            Version latest = new Version(cleanTag);
                            Version cur = new Version(currentVersion);
                            hasUpdate = latest > cur;
                        }
                        catch { }

                        if (!IsDisposed)
                        {
                            BeginInvoke((Action)(() =>
                            {
                                if (!IsDisposed)
                                {
                                    Reply(reqId, new
                                    {
                                        ok = true,
                                        currentVersion = currentVersion,
                                        latestVersion = string.IsNullOrEmpty(cleanTag) ? currentVersion : cleanTag,
                                        hasUpdate = hasUpdate,
                                        url = htmlUrl
                                    });
                                }
                            }));
                        }
                    }
                }
                catch
                {
                    if (!IsDisposed)
                    {
                        BeginInvoke((Action)(() =>
                        {
                            if (!IsDisposed) Reply(reqId, new { ok = false, currentVersion = currentVersion });
                        }));
                    }
                }
            });
        }

        private void HandleOpenUrl(string reqId, Dictionary<string, object> payload)
        {
            string url = GetStr(payload, "url");
            if (!string.IsNullOrEmpty(url) && (url.StartsWith("https://") || url.StartsWith("http://")))
            {
                Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
                Reply(reqId, new { ok = true });
            }
            else
            {
                Reply(reqId, new { ok = false });
            }
        }

        private SavedGameOverride GetOrCreateOverride(string id)
        {
            SavedGameOverride ov;
            if (!_config.overrides.TryGetValue(id, out ov) || ov == null)
            {
                ov = new SavedGameOverride { id = id };
                _config.overrides[id] = ov;
            }
            return ov;
        }

        private void Reply(string reqId, object data)
        {
            var envelope = new { type = "reply", reqId = reqId, data = data };
            _webView.CoreWebView2.PostWebMessageAsJson(_json.Serialize(envelope));
        }

        private void SendEvent(string eventName, object data)
        {
            if (_webView == null || _webView.CoreWebView2 == null) return;
            var envelope = new { type = "event", name = eventName, data = data };
            _webView.CoreWebView2.PostWebMessageAsJson(_json.Serialize(envelope));
        }

        private static string GetStr(Dictionary<string, object> dict, string key)
        {
            if (dict == null || !dict.ContainsKey(key) || dict[key] == null) return "";
            return Convert.ToString(dict[key]);
        }

        private static List<string> ParseTagsList(System.Collections.IList raw)
        {
            var list = new List<string>();
            if (raw == null) return list;
            foreach (object item in raw)
            {
                string t = Convert.ToString(item ?? "").Trim();
                if (!string.IsNullOrEmpty(t) && !list.Contains(t, StringComparer.OrdinalIgnoreCase))
                    list.Add(t);
            }
            return list;
        }

        private static string LoadEmbeddedText(string resourceName)
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream s = asm.GetManifestResourceStream(resourceName))
            {
                if (s == null) return "<html><body style='background:#0a0c12;color:#fff'>UI resource missing</body></html>";
                using (StreamReader sr = new StreamReader(s, Encoding.UTF8))
                {
                    return sr.ReadToEnd();
                }
            }
        }

        private static string ParseQueryParam(string query, string key)
        {
            if (string.IsNullOrEmpty(query)) return "";
            string q = query.TrimStart('?');
            foreach (string part in q.Split('&'))
            {
                int idx = part.IndexOf('=');
                if (idx > 0)
                {
                    string k = part.Substring(0, idx);
                    if (k.Equals(key, StringComparison.OrdinalIgnoreCase))
                    {
                        return Uri.UnescapeDataString(part.Substring(idx + 1));
                    }
                }
            }
            return "";
        }

        private static string GetMimeType(string filePath)
        {
            string ext = Path.GetExtension(filePath).ToLowerInvariant();
            switch (ext)
            {
                case ".png": return "image/png";
                case ".jpg":
                case ".jpeg": return "image/jpeg";
                case ".webp": return "image/webp";
                case ".gif": return "image/gif";
                case ".bmp": return "image/bmp";
                case ".svg": return "image/svg+xml";
                case ".mp3": return "audio/mpeg";
                case ".wav": return "audio/wav";
                case ".ogg": return "audio/ogg";
                case ".m4a": return "audio/mp4";
                case ".flac": return "audio/flac";
                case ".mp4": return "video/mp4";
                case ".webm": return "video/webm";
                default: return "application/octet-stream";
            }
        }
    }
}

