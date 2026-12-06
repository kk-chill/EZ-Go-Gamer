using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace EZGoGamer
{
    public class ExtraAction
    {
        public string label { get; set; }
        public string path { get; set; }
        public string kind { get; set; } // "alt", "trainer", "tool"
    }

    public class GameEntry
    {
        public string id { get; set; }
        public string folderName { get; set; }
        public string folderPath { get; set; }
        public string title { get; set; }
        public string subtitle { get; set; }
        public string genre { get; set; }
        public string description { get; set; }
        public string category { get; set; } // "game" or "media"
        public string exePath { get; set; }
        public string launchArgs { get; set; }
        public string iconUrl { get; set; }
        public string coverPath { get; set; }
        public string bgPath { get; set; }
        public string detectedArtPath { get; set; }
        public string steamAppId { get; set; }
        public string posterPath { get; set; }
        public string autoCoverPath { get; set; }
        public string trailerUrl { get; set; }
        public string saveDir { get; set; }
        public string bgmPath { get; set; }
        public string accentColor { get; set; }
        public string accentColor2 { get; set; }
        public string readmePath { get; set; }
        public string readmePreview { get; set; }
        public string versionTag { get; set; }
        public long playSeconds { get; set; }
        public int launchCount { get; set; }
        public string lastPlayed { get; set; }
        public bool favorite { get; set; }
        public bool hidden { get; set; }
        public bool isCustom { get; set; }
        public List<string> tags { get; set; }
        public List<ExtraAction> extraActions { get; set; }
    }

    public class SavedGameOverride
    {
        public string id { get; set; }
        public string title { get; set; }
        public string subtitle { get; set; }
        public string genre { get; set; }
        public string description { get; set; }
        public string category { get; set; }
        public string exePath { get; set; }
        public string launchArgs { get; set; }
        public string coverPath { get; set; }
        public string bgPath { get; set; }
        public string saveDir { get; set; }
        public string bgmPath { get; set; }
        public string steamAppId { get; set; }
        public long playSeconds { get; set; }
        public int launchCount { get; set; }
        public string lastPlayed { get; set; }
        public bool favorite { get; set; }
        public bool hidden { get; set; }
        public bool isCustom { get; set; }
        public List<string> tags { get; set; }
        public string folderPath { get; set; }
    }

    public class PlaySession
    {
        public string gameId { get; set; }
        public string date { get; set; } // yyyy-MM-dd
        public long seconds { get; set; }
    }

    public class LauncherSettings
    {
        public string libraryDir { get; set; }
        public List<string> extraLibraryDirs { get; set; }
        public string userName { get; set; }
        public string theme { get; set; }
        public string language { get; set; }
        public string sortBy { get; set; }
        public bool soundEnabled { get; set; }
        public bool bgmEnabled { get; set; }
        public bool trailerAutoplay { get; set; }
        public bool startFullscreen { get; set; }
        public bool minimizeOnLaunch { get; set; }
        public bool showHidden { get; set; }
        public bool tutorialSeen { get; set; }

        public LauncherSettings()
        {
            extraLibraryDirs = new List<string>();
            userName = Environment.UserName;
            theme = "deep-blue";
            language = "zh";
            sortBy = "recent";
            soundEnabled = true;
            bgmEnabled = true;
            trailerAutoplay = true;
            startFullscreen = true;
            minimizeOnLaunch = false;
            showHidden = false;
            tutorialSeen = false;
        }
    }

    public class PersistedConfig
    {
        public LauncherSettings settings { get; set; }
        public Dictionary<string, SavedGameOverride> overrides { get; set; }
        public List<PlaySession> sessions { get; set; }

        public PersistedConfig()
        {
            settings = new LauncherSettings();
            overrides = new Dictionary<string, SavedGameOverride>(StringComparer.OrdinalIgnoreCase);
            sessions = new List<PlaySession>();
        }
    }

    internal static class GameScanner
    {
        private static readonly string[] IgnoredFolderNames = new[]
        {
            "System Volume Information",
            "$RECYCLE.BIN",
            "EZGoGamer_Source"
        };

        private static readonly string[] BlacklistExeFragments = new[]
        {
            "unitycrashhandler",
            "crashreportclient",
            "crashpad_handler",
            "ue4prereq",
            "ueprereq",
            "vc_redist",
            "vcredist",
            "dxsetup",
            "windowsdesktop-runtime",
            "unins000",
            "uninstall",
            "elevate.exe",
            "文件检测工具",
            ".part1.exe",
            "eosbootstrapper",
            "dotnet",
            "createdump",
            "notification_helper"
        };

        private static readonly string[][] PalettePairs = new[]
        {
            new[] { "#1b4dff", "#00c2ff" },
            new[] { "#7b2ff7", "#f107a3" },
            new[] { "#0f9b8e", "#38ef7d" },
            new[] { "#ff512f", "#f09819" },
            new[] { "#2b5876", "#4e4376" },
            new[] { "#c31432", "#240b36" },
            new[] { "#134e5e", "#71b280" },
            new[] { "#e65c00", "#f9d423" },
            new[] { "#3a1c71", "#d76d77" },
            new[] { "#0052d4", "#65c7f7" },
            new[] { "#834d9b", "#d04ed6" },
            new[] { "#1d4350", "#a43931" }
        };

        private class CuratedInfo
        {
            public string Title;
            public string Subtitle;
            public string Genre;
            public string Description;
            public string Category;
            public string Accent1;
            public string Accent2;
        }

        private static readonly Dictionary<string, CuratedInfo> CuratedGames =
            new Dictionary<string, CuratedInfo>(StringComparer.OrdinalIgnoreCase)
            {
                {
                    "Vortex", new CuratedInfo
                    {
                        Title = "Vortex",
                        Subtitle = "Mod Manager",
                        Genre = "系统工具 · Mod 管理",
                        Description = "一站式管理、安装与排序你的游戏 Mod 扩展组件。",
                        Category = "media",
                        Accent1 = "#d97706",
                        Accent2 = "#475569"
                    }
                }
            };

        public static string GetConfigPath()
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "EZGoGamer");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, "config.json");
        }

        public static string GetIconCacheDir()
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "EZGoGamer", "icons");
            Directory.CreateDirectory(dir);
            return dir;
        }

        public static PersistedConfig LoadConfig(string defaultLibraryDir)
        {
            string path = GetConfigPath();
            PersistedConfig cfg = new PersistedConfig();
            try
            {
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path, Encoding.UTF8);
                    JavaScriptSerializer ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                    var loaded = ser.Deserialize<PersistedConfig>(json);
                    if (loaded != null)
                    {
                        cfg = loaded;
                        if (cfg.settings == null) cfg.settings = new LauncherSettings();
                        if (cfg.settings.extraLibraryDirs == null) cfg.settings.extraLibraryDirs = new List<string>();
                        if (string.IsNullOrEmpty(cfg.settings.theme)) cfg.settings.theme = "deep-blue";
                        if (string.IsNullOrEmpty(cfg.settings.language)) cfg.settings.language = "zh";
                        if (string.IsNullOrEmpty(cfg.settings.sortBy)) cfg.settings.sortBy = "recent";
                        if (cfg.overrides == null) cfg.overrides = new Dictionary<string, SavedGameOverride>(StringComparer.OrdinalIgnoreCase);
                        if (cfg.sessions == null) cfg.sessions = new List<PlaySession>();
                    }
                }
            }
            catch { }

            if (string.IsNullOrEmpty(cfg.settings.libraryDir) || !Directory.Exists(cfg.settings.libraryDir))
            {
                cfg.settings.libraryDir = defaultLibraryDir.TrimEnd('\\', '/');
            }
            return cfg;
        }

        public static void SaveConfig(PersistedConfig cfg)
        {
            try
            {
                string path = GetConfigPath();
                JavaScriptSerializer ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                string json = ser.Serialize(cfg);
                File.WriteAllText(path, json, Encoding.UTF8);
            }
            catch { }
        }

        public static List<GameEntry> ScanLibrary(string libraryDir, PersistedConfig cfg)
        {
            List<GameEntry> results = new List<GameEntry>();
            string iconCache = GetIconCacheDir();
            HashSet<string> seenFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            List<string> dirsToScan = new List<string>();
            if (!string.IsNullOrEmpty(libraryDir) && Directory.Exists(libraryDir))
                dirsToScan.Add(libraryDir.TrimEnd('\\', '/'));

            if (cfg != null && cfg.settings != null && cfg.settings.extraLibraryDirs != null)
            {
                foreach (string extra in cfg.settings.extraLibraryDirs)
                {
                    if (!string.IsNullOrEmpty(extra) && Directory.Exists(extra))
                    {
                        string norm = extra.TrimEnd('\\', '/');
                        if (!dirsToScan.Contains(norm, StringComparer.OrdinalIgnoreCase))
                            dirsToScan.Add(norm);
                    }
                }
            }

            int paletteIdx = 0;
            foreach (string rootDir in dirsToScan)
            {
                string[] subdirs;
                try { subdirs = Directory.GetDirectories(rootDir); }
                catch { continue; }
                Array.Sort(subdirs, StringComparer.OrdinalIgnoreCase);

                foreach (string dir in subdirs)
                {
                    if (!seenFolders.Add(dir)) continue;
                    string folderName = Path.GetFileName(dir);
                    if (string.IsNullOrEmpty(folderName)) continue;
                    if (folderName.StartsWith(".")) continue;
                    if (IgnoredFolderNames.Contains(folderName, StringComparer.OrdinalIgnoreCase)) continue;

                    GameEntry entry = InspectGameFolder(dir, folderName, iconCache, paletteIdx++);
                    if (entry != null)
                    {
                        ApplyOverride(entry, cfg, iconCache);
                        results.Add(entry);
                    }
                }
            }

            // Append custom user-added games
            if (cfg != null && cfg.overrides != null)
            {
                foreach (var kv in cfg.overrides)
                {
                    var ov = kv.Value;
                    if (ov != null && ov.isCustom && !string.IsNullOrEmpty(ov.exePath))
                    {
                        string iconPng = IconExtractor.ExtractIconToCache(ov.exePath, iconCache);
                        string customFolder = ov.folderPath ?? Path.GetDirectoryName(ov.exePath) ?? "";
                        string customAppId = !string.IsNullOrEmpty(ov.steamAppId)
                            ? ov.steamAppId
                            : PosterFetcher.DetectSteamAppId(customFolder, "");

                        GameEntry custom = new GameEntry
                        {
                            id = ov.id,
                            folderName = Path.GetFileName(customFolder.Length > 0 ? customFolder : ov.title),
                            folderPath = customFolder,
                            title = string.IsNullOrEmpty(ov.title) ? Path.GetFileNameWithoutExtension(ov.exePath) : ov.title,
                            subtitle = ov.subtitle ?? "自定义游戏",
                            genre = string.IsNullOrEmpty(ov.genre) ? "PC 游戏" : ov.genre,
                            description = string.IsNullOrEmpty(ov.description) ? ("启动路径：" + ov.exePath) : ov.description,
                            category = string.IsNullOrEmpty(ov.category) ? "game" : ov.category,
                            exePath = ov.exePath,
                            launchArgs = ov.launchArgs ?? "",
                            iconUrl = iconPng != null ? BuildLocalFileUrl(iconPng) : "",
                            coverPath = ov.coverPath ?? "",
                            bgPath = ov.bgPath ?? "",
                            steamAppId = customAppId ?? "",
                            bgmPath = ov.bgmPath ?? "",
                            saveDir = !string.IsNullOrEmpty(ov.saveDir) ? ov.saveDir : "",
                            accentColor = "#0070d1",
                            accentColor2 = "#00c2ff",
                            versionTag = "自定义",
                            playSeconds = ov.playSeconds,
                            launchCount = ov.launchCount,
                            lastPlayed = ov.lastPlayed ?? "",
                            favorite = ov.favorite,
                            hidden = ov.hidden,
                            isCustom = true,
                            tags = ov.tags != null ? new List<string>(ov.tags) : new List<string>(),
                            extraActions = new List<ExtraAction>()
                        };
                        if (string.IsNullOrEmpty(custom.saveDir)) custom.saveDir = SaveManager.DetectSaveDirectory(custom);
                        PosterFetcher.AttachCachedPosters(custom);
                        results.Add(custom);
                    }
                }
            }

            // Sort: favorites first, then by user-selected sort mode (recent / playtime / name)
            string sortMode = (cfg != null && cfg.settings != null && !string.IsNullOrEmpty(cfg.settings.sortBy))
                ? cfg.settings.sortBy
                : "recent";

            results.Sort((a, b) =>
            {
                if (a.favorite != b.favorite) return a.favorite ? -1 : 1;

                if (sortMode == "playtime")
                {
                    int pt = b.playSeconds.CompareTo(a.playSeconds);
                    if (pt != 0) return pt;
                    int lc = b.launchCount.CompareTo(a.launchCount);
                    if (lc != 0) return lc;
                }
                else if (sortMode == "recent")
                {
                    bool aPlayed = !string.IsNullOrEmpty(a.lastPlayed);
                    bool bPlayed = !string.IsNullOrEmpty(b.lastPlayed);
                    if (aPlayed != bPlayed) return aPlayed ? -1 : 1;
                    if (aPlayed && bPlayed)
                    {
                        int cmp = string.CompareOrdinal(b.lastPlayed, a.lastPlayed);
                        if (cmp != 0) return cmp;
                    }
                }
                return string.Compare(a.title, b.title, StringComparison.CurrentCultureIgnoreCase);
            });

            return results;
        }

        private static GameEntry InspectGameFolder(string dir, string folderName, string iconCache, int paletteIdx)
        {
            List<string> exes = new List<string>();
            List<string> bats = new List<string>();
            List<string> readmes = new List<string>();
            List<string> images = new List<string>();

            WalkFiles(dir, 0, 4, exes, bats, readmes, images);

            // Parse launch hints from readme files
            string hintExeName = null;
            string hintDirPart = null;
            string primaryReadme = null;
            string readmePreview = "";

            foreach (string r in readmes)
            {
                string rName = Path.GetFileName(r);
                if (rName.IndexOf("启动", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    rName.IndexOf("必读", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (primaryReadme == null) primaryReadme = r;
                    string text = ReadTextSmart(r);
                    if (string.IsNullOrEmpty(readmePreview) && !string.IsNullOrEmpty(text))
                    {
                        var firstLines = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                            .Take(4);
                        readmePreview = string.Join(" · ", firstLines).Trim();
                        if (readmePreview.Length > 140) readmePreview = readmePreview.Substring(0, 140) + "...";
                    }

                    Match mExe = Regex.Match(text, @"([^\s\\/:*?""<>|：]+\.exe)", RegexOptions.IgnoreCase);
                    if (mExe.Success && string.IsNullOrEmpty(hintExeName))
                    {
                        hintExeName = mExe.Groups[1].Value.Trim();
                    }
                    Match mBin = Regex.Match(text, @"([A-Za-z0-9_]+\\Binaries\\Win64)", RegexOptions.IgnoreCase);
                    if (mBin.Success && string.IsNullOrEmpty(hintDirPart))
                    {
                        hintDirPart = mBin.Groups[1].Value.Trim();
                    }
                }
            }

            if (primaryReadme == null && readmes.Count > 0)
            {
                primaryReadme = readmes[0];
            }

            // Separate game exes, trainers, and ignored exes
            List<string> candidates = new List<string>();
            List<string> trainers = new List<string>();

            foreach (string exe in exes)
            {
                string fileName = Path.GetFileName(exe);
                string lower = fileName.ToLowerInvariant();
                string fullLower = exe.ToLowerInvariant();

                if (BlacklistExeFragments.Any(b => lower.Contains(b) || fullLower.Contains("\\" + b)))
                    continue;

                if (lower.Contains("修改器") || lower.Contains("trainer") || fullLower.Contains("\\修改器\\"))
                {
                    trainers.Add(exe);
                    continue;
                }

                candidates.Add(exe);
            }

            if (candidates.Count == 0)
                return null;

            // Score candidates
            candidates.Sort((a, b) => ScoreExe(b, dir, folderName, hintExeName, hintDirPart)
                .CompareTo(ScoreExe(a, dir, folderName, hintExeName, hintDirPart)));

            string primaryExe = candidates[0];
            List<ExtraAction> extras = new List<ExtraAction>();

            // Detect alternate launch versions (e.g., 联机版 vs 单机版)
            for (int i = 1; i < candidates.Count; i++)
            {
                string alt = candidates[i];
                string rel = alt.Substring(dir.Length).TrimStart('\\');
                string altLower = rel.ToLowerInvariant();

                // Skip duplicate nested exe if primary is 开始游戏.exe and alt is Game\Slotbound.exe unless useful
                string label = null;
                if (altLower.Contains("联机")) label = "启动联机版";
                else if (altLower.Contains("单机")) label = "启动单机版";
                else if (Path.GetFileName(primaryExe).Equals("开始游戏.exe", StringComparison.OrdinalIgnoreCase))
                    label = "直接启动 (" + Path.GetFileName(alt) + ")";

                if (label != null && !extras.Any(e => e.label == label))
                {
                    extras.Add(new ExtraAction { label = label, path = alt, kind = "alt" });
                }
            }

            int trainerIdx = 1;
            foreach (string tr in trainers.Take(2))
            {
                string trLabel = trainers.Count > 1 ? ("打开修改器 #" + trainerIdx++) : "打开修改器";
                extras.Add(new ExtraAction
                {
                    label = trLabel,
                    path = tr,
                    kind = "trainer"
                });
            }

            foreach (string bat in bats.Take(1))
            {
                string bn = Path.GetFileNameWithoutExtension(bat);
                extras.Add(new ExtraAction
                {
                    label = bn.Length > 14 ? "文件完整性校验" : bn,
                    path = bat,
                    kind = "tool"
                });
            }

            // Curated metadata or clean auto-generated metadata
            CuratedInfo curated;
            CuratedGames.TryGetValue(folderName, out curated);

            string[] pair = PalettePairs[paletteIdx % PalettePairs.Length];
            string versionTag = ExtractVersionTag(folderName);

            string title = curated != null ? curated.Title : CleanFolderTitle(folderName);
            string subtitle = curated != null ? curated.Subtitle : Path.GetFileNameWithoutExtension(primaryExe);
            string genre = curated != null ? curated.Genre : "Windows PC 游戏";
            string desc = curated != null
                ? curated.Description
                : ("位于本地游戏库中的桌面游戏，启动程序：" + Path.GetFileName(primaryExe));
            string category = curated != null ? curated.Category : "game";

            string iconPng = IconExtractor.ExtractIconToCache(primaryExe, iconCache);
            string detectedArt = PickBestArtImage(images);
            string appId = PosterFetcher.DetectSteamAppId(dir, folderName);

            var entry = new GameEntry
            {
                id = "folder:" + folderName,
                folderName = folderName,
                folderPath = dir,
                title = title,
                subtitle = subtitle,
                genre = genre,
                description = desc,
                category = category,
                exePath = primaryExe,
                launchArgs = "",
                iconUrl = iconPng != null ? BuildLocalFileUrl(iconPng) : "",
                coverPath = "",
                bgPath = "",
                detectedArtPath = detectedArt ?? "",
                steamAppId = appId ?? "",
                posterPath = "",
                autoCoverPath = "",
                accentColor = curated != null ? curated.Accent1 : pair[0],
                accentColor2 = curated != null ? curated.Accent2 : pair[1],
                readmePath = primaryReadme ?? "",
                readmePreview = readmePreview,
                versionTag = versionTag,
                playSeconds = 0,
                launchCount = 0,
                lastPlayed = "",
                favorite = false,
                hidden = false,
                isCustom = false,
                tags = new List<string>(),
                extraActions = extras
            };
            PosterFetcher.AttachCachedPosters(entry);
            entry.saveDir = SaveManager.DetectSaveDirectory(entry);
            return entry;
        }

        private static void ApplyOverride(GameEntry entry, PersistedConfig cfg, string iconCache)
        {
            if (cfg == null || cfg.overrides == null) return;
            SavedGameOverride ov;
            if (!cfg.overrides.TryGetValue(entry.id, out ov) || ov == null) return;

            if (!string.IsNullOrEmpty(ov.title)) entry.title = ov.title;
            if (!string.IsNullOrEmpty(ov.subtitle)) entry.subtitle = ov.subtitle;
            if (!string.IsNullOrEmpty(ov.genre)) entry.genre = ov.genre;
            if (!string.IsNullOrEmpty(ov.description)) entry.description = ov.description;
            if (!string.IsNullOrEmpty(ov.category)) entry.category = ov.category;
            if (!string.IsNullOrEmpty(ov.exePath) && File.Exists(ov.exePath))
            {
                entry.exePath = ov.exePath;
                string iconPng = IconExtractor.ExtractIconToCache(ov.exePath, iconCache);
                if (iconPng != null) entry.iconUrl = BuildLocalFileUrl(iconPng);
            }
            if (ov.launchArgs != null) entry.launchArgs = ov.launchArgs;
            if (ov.coverPath != null) entry.coverPath = ov.coverPath;
            if (ov.bgPath != null) entry.bgPath = ov.bgPath;
            if (!string.IsNullOrEmpty(ov.saveDir)) entry.saveDir = ov.saveDir;
            if (ov.bgmPath != null) entry.bgmPath = ov.bgmPath;
            if (!string.IsNullOrEmpty(ov.steamAppId))
            {
                entry.steamAppId = ov.steamAppId;
                PosterFetcher.AttachCachedPosters(entry);
            }
            entry.playSeconds = ov.playSeconds;
            entry.launchCount = ov.launchCount;
            entry.lastPlayed = ov.lastPlayed ?? "";
            entry.favorite = ov.favorite;
            entry.hidden = ov.hidden;
            if (ov.tags != null) entry.tags = new List<string>(ov.tags);
        }

        private static int ScoreExe(string exePath, string rootDir, string folderName, string hintExeName, string hintDirPart)
        {
            int score = 0;
            string fileName = Path.GetFileName(exePath);
            string baseName = Path.GetFileNameWithoutExtension(exePath);
            string rel = exePath.Substring(rootDir.Length).TrimStart('\\');
            int depth = rel.Count(c => c == '\\');

            if (!string.IsNullOrEmpty(hintExeName) &&
                fileName.Equals(hintExeName, StringComparison.OrdinalIgnoreCase))
            {
                score += 1200;
            }

            if (!string.IsNullOrEmpty(hintDirPart) &&
                rel.IndexOf(hintDirPart, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                score += 900;
            }

            if (fileName.Equals("开始游戏.exe", StringComparison.OrdinalIgnoreCase))
                score += 800;

            if (rel.IndexOf("Binaries\\Win64", StringComparison.OrdinalIgnoreCase) >= 0 &&
                baseName.EndsWith("-Shipping", StringComparison.OrdinalIgnoreCase))
                score += 700;

            if (rel.IndexOf("单机版", StringComparison.OrdinalIgnoreCase) >= 0)
                score += 180;

            if (folderName.IndexOf(baseName, StringComparison.OrdinalIgnoreCase) >= 0 && baseName.Length >= 3)
                score += 350;

            // Prefer shallower paths slightly
            score -= depth * 20;

            // Prefer larger exe binaries (launchers/games vs tiny stub helpers)
            try
            {
                long size = new FileInfo(exePath).Length;
                if (size > 512 * 1024) score += 60;
                if (size > 5 * 1024 * 1024) score += 40;
            }
            catch { }

            return score;
        }

        private static void WalkFiles(
            string dir, int depth, int maxDepth,
            List<string> exes, List<string> bats, List<string> readmes, List<string> images)
        {
            if (depth > maxDepth) return;

            try
            {
                foreach (string file in Directory.GetFiles(dir))
                {
                    string ext = Path.GetExtension(file).ToLowerInvariant();
                    if (ext == ".exe") exes.Add(file);
                    else if (ext == ".bat" || ext == ".cmd") bats.Add(file);
                    else if (ext == ".txt") readmes.Add(file);
                    else if (ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".webp")
                    {
                        string name = Path.GetFileName(file).ToLowerInvariant();
                        if (name.Contains("splash") || name.Contains("cover") || name.Contains("banner") || name.Contains("poster"))
                        {
                            images.Add(file);
                        }
                    }
                }

                if (depth < maxDepth)
                {
                    foreach (string sub in Directory.GetDirectories(dir))
                    {
                        string name = Path.GetFileName(sub).ToLowerInvariant();
                        // Skip huge data/engine asset folders for instant scanning
                        if (name.EndsWith("_data") || name == "content" || name == "resources" ||
                            name == "locales" || name == "bepinex" || name == "monobleedingedge" ||
                            name == "d3d12" || name == "dotnet" || name == "steam_settings" ||
                            name == "xdgame-backup")
                            continue;

                        WalkFiles(sub, depth + 1, maxDepth, exes, bats, readmes, images);
                    }
                }
            }
            catch { }
        }

        private static string PickBestArtImage(List<string> images)
        {
            if (images == null || images.Count == 0) return null;
            foreach (string img in images)
            {
                string n = Path.GetFileName(img).ToLowerInvariant();
                if (n.Contains("cover") || n.Contains("banner") || n.Contains("splash"))
                    return img;
            }
            return images[0];
        }

        private static string CleanFolderTitle(string folderName)
        {
            string s = folderName.Trim();
            // Strip leading single uppercase letter + space (e.g., "F 废品回收模拟器 ...")
            s = Regex.Replace(s, @"^[A-Z]\s+", "");
            // Strip Build.xxxx and trailing version tags
            s = Regex.Replace(s, @"\s*Build\.?\s*\d+.*$", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\s+v\d+(\.\d+)*.*$", "", RegexOptions.IgnoreCase);
            return string.IsNullOrWhiteSpace(s) ? folderName : s.Trim();
        }

        private static string ExtractVersionTag(string folderName)
        {
            Match m = Regex.Match(folderName, @"(Build\.\d+|v\d+(\.\d+)+)", RegexOptions.IgnoreCase);
            if (m.Success) return m.Groups[1].Value;
            return "本地已安装";
        }

        public static string ReadTextSmart(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return "";
            try
            {
                byte[] raw = File.ReadAllBytes(path);
                // Detect UTF-8 BOM or valid UTF-8
                try
                {
                    UTF8Encoding utf8Strict = new UTF8Encoding(false, true);
                    string s = utf8Strict.GetString(raw);
                    if (s.Length > 0 && s[0] == '\uFEFF') s = s.Substring(1);
                    return s;
                }
                catch
                {
                    return Encoding.GetEncoding("GB18030").GetString(raw);
                }
            }
            catch
            {
                return "";
            }
        }

        public static string BuildLocalFileUrl(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return "";
            return "https://ezgo.asset/file?p=" + Uri.EscapeDataString(filePath);
        }
    }
}

