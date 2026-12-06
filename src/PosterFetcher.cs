using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace EZGoGamer
{
    internal static class PosterFetcher
    {
        static PosterFetcher()
        {
            try
            {
                ServicePointManager.SecurityProtocol =
                    SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
            }
            catch { }
        }

        public static string GetPosterCacheDir()
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "EZGoGamer", "posters");
            Directory.CreateDirectory(dir);
            return dir;
        }

        public static string DetectSteamAppId(string folderPath, string folderName)
        {
            if (!string.IsNullOrEmpty(folderPath) && Directory.Exists(folderPath))
            {
                string found = FindSteamAppIdFile(folderPath, 0, 8);
                if (!string.IsNullOrEmpty(found))
                    return found;
            }

            return null;
        }

        private static string FindSteamAppIdFile(string dir, int depth, int maxDepth)
        {
            if (depth > maxDepth) return null;
            try
            {
                string candidate = Path.Combine(dir, "steam_appid.txt");
                if (File.Exists(candidate))
                {
                    string raw = File.ReadAllText(candidate).Trim();
                    Match m = Regex.Match(raw, @"\d+");
                    if (m.Success) return m.Value;
                }

                if (depth < maxDepth)
                {
                    foreach (string sub in Directory.GetDirectories(dir))
                    {
                        string name = Path.GetFileName(sub).ToLowerInvariant();
                        // Skip massive asset/engine folders that never contain steam_appid.txt
                        if (name == "content" || name == "locales" || name == "monobleedingedge" ||
                            name == "d3d12" || name == "dotnet" || name == "xdgame-backup" ||
                            name == "streamingassets" || name == "managed" || name == "il2cpp_data")
                            continue;

                        string res = FindSteamAppIdFile(sub, depth + 1, maxDepth);
                        if (!string.IsNullOrEmpty(res)) return res;
                    }
                }
            }
            catch { }
            return null;
        }

        public static void AttachCachedPosters(GameEntry game)
        {
            if (game == null || string.IsNullOrEmpty(game.steamAppId)) return;
            string cacheDir = GetPosterCacheDir();
            string posterFile = Path.Combine(cacheDir, "poster_" + game.steamAppId + ".jpg");
            string coverFile = Path.Combine(cacheDir, "cover_" + game.steamAppId + ".jpg");
            string trailerFile = Path.Combine(cacheDir, "trailer_" + game.steamAppId + ".txt");

            if (File.Exists(posterFile) && new FileInfo(posterFile).Length > 4096)
            {
                game.posterPath = posterFile;
            }
            if (File.Exists(coverFile) && new FileInfo(coverFile).Length > 4096)
            {
                game.autoCoverPath = coverFile;
            }
            if (File.Exists(trailerFile))
            {
                try
                {
                    string url = File.ReadAllText(trailerFile, Encoding.UTF8).Trim();
                    if (!string.IsNullOrEmpty(url) && url != "NONE")
                    {
                        game.trailerUrl = url;
                    }
                }
                catch { }
            }
        }

        public static bool FetchMissingPostersSync(List<GameEntry> games)
        {
            bool anyDownloaded = false;
            string cacheDir = GetPosterCacheDir();
            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

            foreach (GameEntry g in games)
            {
                if (g == null || g.category == "media") continue;

                string appId = g.steamAppId;
                if (string.IsNullOrEmpty(appId))
                {
                    appId = SearchSteamAppIdSmart(g, serializer);
                    if (!string.IsNullOrEmpty(appId))
                    {
                        g.steamAppId = appId;
                        anyDownloaded = true;
                    }
                }
                if (string.IsNullOrEmpty(appId)) continue;

                string posterFile = Path.Combine(cacheDir, "poster_" + appId + ".jpg");
                string coverFile = Path.Combine(cacheDir, "cover_" + appId + ".jpg");
                string trailerFile = Path.Combine(cacheDir, "trailer_" + appId + ".txt");

                bool needPoster = !File.Exists(posterFile) || new FileInfo(posterFile).Length <= 4096;
                bool needCover = !File.Exists(coverFile) || new FileInfo(coverFile).Length <= 4096;
                bool needTrailer = !File.Exists(trailerFile);

                if (!needPoster && !needCover && !needTrailer)
                {
                    g.posterPath = posterFile;
                    g.autoCoverPath = coverFile;
                    AttachCachedPosters(g);
                    continue;
                }

                try
                {
                    // Fetch appdetails JSON from Steam Store API
                    string apiUrl = "https://store.steampowered.com/api/appdetails?appids=" + appId;
                    string json = DownloadString(apiUrl, 8000);
                    string headerUrl = null;
                    string pageBgUrl = null;
                    string screenshotUrl = null;
                    string trailerUrl = null;

                    if (!string.IsNullOrEmpty(json))
                    {
                        var root = serializer.Deserialize<Dictionary<string, object>>(json);
                        if (root != null && root.ContainsKey(appId))
                        {
                            var appWrap = root[appId] as Dictionary<string, object>;
                            if (appWrap != null && appWrap.ContainsKey("success") && Convert.ToBoolean(appWrap["success"]))
                            {
                                var data = appWrap["data"] as Dictionary<string, object>;
                                if (data != null)
                                {
                                    if (data.ContainsKey("header_image")) headerUrl = Convert.ToString(data["header_image"]);
                                    if (data.ContainsKey("background_raw")) pageBgUrl = Convert.ToString(data["background_raw"]);
                                    if (data.ContainsKey("screenshots") && data["screenshots"] is System.Collections.IList)
                                    {
                                        var shots = (System.Collections.IList)data["screenshots"];
                                        if (shots.Count > 0 && shots[0] is Dictionary<string, object>)
                                        {
                                            var s0 = (Dictionary<string, object>)shots[0];
                                            if (s0.ContainsKey("path_full")) screenshotUrl = Convert.ToString(s0["path_full"]);
                                        }
                                    }
                                    if (data.ContainsKey("movies") && data["movies"] is System.Collections.IList)
                                    {
                                        var movies = (System.Collections.IList)data["movies"];
                                        if (movies.Count > 0 && movies[0] is Dictionary<string, object>)
                                        {
                                            var m0 = (Dictionary<string, object>)movies[0];
                                            if (m0.ContainsKey("hls_h264") && !string.IsNullOrEmpty(Convert.ToString(m0["hls_h264"])))
                                            {
                                                trailerUrl = Convert.ToString(m0["hls_h264"]);
                                            }
                                            else if (m0.ContainsKey("mp4") && m0["mp4"] is Dictionary<string, object>)
                                            {
                                                var mp4 = (Dictionary<string, object>)m0["mp4"];
                                                if (mp4.ContainsKey("max")) trailerUrl = Convert.ToString(mp4["max"]);
                                                else if (mp4.ContainsKey("480")) trailerUrl = Convert.ToString(mp4["480"]);
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }

                    if (needTrailer)
                    {
                        File.WriteAllText(trailerFile, string.IsNullOrEmpty(trailerUrl) ? "NONE" : trailerUrl, Encoding.UTF8);
                        if (!string.IsNullOrEmpty(trailerUrl))
                        {
                            g.trailerUrl = trailerUrl;
                            anyDownloaded = true;
                        }
                    }

                    // 1. Cover image (for game tile)
                    if (needCover)
                    {
                        string[] coverCandidates = new[]
                        {
                            headerUrl,
                            "https://shared.fastly.steamstatic.com/store_item_assets/steam/apps/" + appId + "/header.jpg"
                        };
                        foreach (string url in coverCandidates)
                        {
                            if (!string.IsNullOrEmpty(url) && TryDownloadImage(url, coverFile))
                            {
                                g.autoCoverPath = coverFile;
                                anyDownloaded = true;
                                break;
                            }
                        }
                    }

                    // 2. Full-screen Hero Poster (prefers Steam library_hero -> page_bg_raw -> HD header_image -> screenshot)
                    if (needPoster)
                    {
                        List<string> posterCandidates = new List<string>
                        {
                            "https://shared.fastly.steamstatic.com/store_item_assets/steam/apps/" + appId + "/library_hero.jpg"
                        };
                        if (!string.IsNullOrEmpty(pageBgUrl) && pageBgUrl.IndexOf("page_bg_raw", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            posterCandidates.Add(pageBgUrl);
                        }
                        if (!string.IsNullOrEmpty(headerUrl))
                        {
                            posterCandidates.Add(headerUrl);
                        }
                        if (!string.IsNullOrEmpty(screenshotUrl))
                        {
                            posterCandidates.Add(screenshotUrl);
                        }

                        foreach (string url in posterCandidates)
                        {
                            if (TryDownloadImage(url, posterFile))
                            {
                                g.posterPath = posterFile;
                                anyDownloaded = true;
                                break;
                            }
                        }
                    }
                }
                catch { }
            }

            return anyDownloaded;
        }

        private static string SearchSteamAppIdSmart(GameEntry g, JavaScriptSerializer serializer)
        {
            List<string> terms = new List<string>();
            if (!string.IsNullOrWhiteSpace(g.title)) terms.Add(g.title.Trim());
            if (!string.IsNullOrWhiteSpace(g.subtitle) && !terms.Contains(g.subtitle.Trim()))
                terms.Add(g.subtitle.Trim());
            if (!string.IsNullOrWhiteSpace(g.exePath))
            {
                string exeName = Path.GetFileNameWithoutExtension(g.exePath).Replace("_", " ").Replace("-", " ").Trim();
                if (exeName.Length >= 3 && !terms.Contains(exeName)) terms.Add(exeName);
            }

            foreach (string term in terms)
            {
                string id = SearchSteamAppId(term, "schinese", "CN", serializer);
                if (!string.IsNullOrEmpty(id)) return id;
                id = SearchSteamAppId(term, "english", "US", serializer);
                if (!string.IsNullOrEmpty(id)) return id;
            }
            return null;
        }

        private static string SearchSteamAppId(string term, string lang, string cc, JavaScriptSerializer serializer)
        {
            if (string.IsNullOrWhiteSpace(term)) return null;
            try
            {
                string url = "https://store.steampowered.com/api/storesearch/?term=" + Uri.EscapeDataString(term) + "&l=" + lang + "&cc=" + cc;
                string json = DownloadString(url, 6000);
                if (string.IsNullOrEmpty(json)) return null;
                var root = serializer.Deserialize<Dictionary<string, object>>(json);
                if (root != null && root.ContainsKey("items") && root["items"] is System.Collections.IList)
                {
                    var items = (System.Collections.IList)root["items"];
                    if (items.Count > 0 && items[0] is Dictionary<string, object>)
                    {
                        var first = (Dictionary<string, object>)items[0];
                        if (first.ContainsKey("id")) return Convert.ToString(first["id"]);
                    }
                }
            }
            catch { }
            return null;
        }

        private static string DownloadString(string url, int timeoutMs)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            req.UserAgent = "EZGoGamer/1.0";
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (Stream s = resp.GetResponseStream())
            using (StreamReader sr = new StreamReader(s, Encoding.UTF8))
            {
                return sr.ReadToEnd();
            }
        }

        private static bool TryDownloadImage(string url, string destPath)
        {
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Timeout = 8000;
                req.ReadWriteTimeout = 8000;
                req.UserAgent = "EZGoGamer/1.0";
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    if (resp.StatusCode != HttpStatusCode.OK) return false;
                    string ct = resp.ContentType ?? "";
                    if (!ct.StartsWith("image/", StringComparison.OrdinalIgnoreCase)) return false;

                    string tmp = destPath + ".tmp";
                    using (Stream s = resp.GetResponseStream())
                    using (FileStream fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        s.CopyTo(fs);
                    }

                    if (new FileInfo(tmp).Length > 4096)
                    {
                        if (File.Exists(destPath)) File.Delete(destPath);
                        File.Move(tmp, destPath);
                        return true;
                    }
                    try { File.Delete(tmp); } catch { }
                }
            }
            catch { }
            return false;
        }
    }
}

