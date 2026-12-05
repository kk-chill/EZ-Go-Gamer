using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace EZGoGamer
{
    public class SaveSnapshotInfo
    {
        public string id { get; set; }
        public string fileName { get; set; }
        public string createdAt { get; set; }
        public string note { get; set; }
        public long sizeBytes { get; set; }
        public string sizeLabel { get; set; }
    }

    internal static class SaveManager
    {
        public static string GetSavesRootDir()
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "EZGoGamer", "saves");
            Directory.CreateDirectory(dir);
            return dir;
        }

        public static string GetGameBackupDir(string gameId)
        {
            string safe = ComputeShortHash(gameId ?? "unknown");
            string dir = Path.Combine(GetSavesRootDir(), safe);
            Directory.CreateDirectory(dir);
            return dir;
        }

        public static string DetectSaveDirectory(GameEntry game)
        {
            if (game == null) return "";

            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string localLow = Path.Combine(userProfile, "AppData", "LocalLow");
            string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

            // 1. Check game-local portable save folders first
            if (!string.IsNullOrEmpty(game.folderPath) && Directory.Exists(game.folderPath))
            {
                string[] localCandidates = new[]
                {
                    Path.Combine(game.folderPath, "PortableData"),
                    Path.Combine(game.folderPath, "Saves"),
                    Path.Combine(game.folderPath, "SaveData")
                };
                foreach (string c in localCandidates)
                {
                    if (Directory.Exists(c)) return c;
                }
                // Check nested PortableData (e.g., Survival Log)
                if (!string.IsNullOrEmpty(game.exePath))
                {
                    string exeDir = Path.GetDirectoryName(game.exePath);
                    if (!string.IsNullOrEmpty(exeDir))
                    {
                        string pd = Path.Combine(exeDir, "PortableData");
                        if (Directory.Exists(pd)) return pd;
                        string sv = Path.Combine(exeDir, "Saves");
                        if (Directory.Exists(sv)) return sv;
                    }
                }
            }

            // 2. Fuzzy search in AppData\LocalLow (Unity games) and AppData\Local / Roaming
            List<string> keywords = new List<string>();
            AddKeyword(keywords, game.subtitle);
            AddKeyword(keywords, Path.GetFileNameWithoutExtension(game.exePath ?? ""));
            AddKeyword(keywords, game.title);

            string found = FuzzyFindSubdir(localLow, keywords, 2);
            if (!string.IsNullOrEmpty(found)) return found;

            found = FuzzyFindSubdir(localApp, keywords, 1);
            if (!string.IsNullOrEmpty(found)) return found;

            found = FuzzyFindSubdir(roaming, keywords, 1);
            if (!string.IsNullOrEmpty(found)) return found;

            return "";
        }

        private static void AddKeyword(List<string> list, string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return;
            string clean = Normalize(raw);
            if (clean.Length >= 4 && !list.Contains(clean))
            {
                list.Add(clean);
            }
        }

        private static string FuzzyFindSubdir(string root, List<string> keywords, int maxDepth)
        {
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root) || keywords.Count == 0) return null;
            try
            {
                foreach (string d1 in Directory.GetDirectories(root))
                {
                    string n1 = Normalize(Path.GetFileName(d1));
                    if (MatchesAny(n1, keywords) && !n1.Contains("demo")) return d1;

                    if (maxDepth >= 2)
                    {
                        try
                        {
                            foreach (string d2 in Directory.GetDirectories(d1))
                            {
                                string n2 = Normalize(Path.GetFileName(d2));
                                if (MatchesAny(n2, keywords) && !n2.Contains("demo")) return d2;
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
            return null;
        }

        private static bool MatchesAny(string candidate, List<string> keywords)
        {
            if (string.IsNullOrEmpty(candidate) || candidate.Length < 4) return false;
            foreach (string kw in keywords)
            {
                if (candidate.Equals(kw, StringComparison.OrdinalIgnoreCase)) return true;
                if (candidate.Contains(kw) || (kw.Length >= 6 && kw.Contains(candidate))) return true;
            }
            return false;
        }

        private static string Normalize(string s)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in s.ToLowerInvariant())
            {
                if (char.IsLetterOrDigit(c)) sb.Append(c);
            }
            return sb.ToString();
        }

        public static List<SaveSnapshotInfo> ListSnapshots(string gameId)
        {
            List<SaveSnapshotInfo> list = new List<SaveSnapshotInfo>();
            string dir = GetGameBackupDir(gameId);
            if (!Directory.Exists(dir)) return list;

            var metaMap = LoadMetaMap(dir);
            var files = Directory.GetFiles(dir, "*.zip")
                .Select(f => new FileInfo(f))
                .OrderByDescending(f => f.CreationTimeUtc);

            foreach (var fi in files)
            {
                string note = metaMap.ContainsKey(fi.Name) ? metaMap[fi.Name] : "手动快照";
                list.Add(new SaveSnapshotInfo
                {
                    id = fi.Name,
                    fileName = fi.Name,
                    createdAt = fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss"),
                    note = note,
                    sizeBytes = fi.Length,
                    sizeLabel = FormatSize(fi.Length)
                });
            }
            return list;
        }

        public static int CountAllSnapshots()
        {
            try
            {
                string root = GetSavesRootDir();
                if (!Directory.Exists(root)) return 0;
                return Directory.GetFiles(root, "*.zip", SearchOption.AllDirectories).Length;
            }
            catch
            {
                return 0;
            }
        }

        public static SaveSnapshotInfo CreateSnapshot(string gameId, string saveDir, string note)
        {
            if (string.IsNullOrEmpty(saveDir) || !Directory.Exists(saveDir))
            {
                throw new DirectoryNotFoundException("存档目录不存在，请先手动指定该游戏的存档目录。");
            }

            string backupDir = GetGameBackupDir(gameId);
            string fileName = "snap_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".zip";
            string zipPath = Path.Combine(backupDir, fileName);

            // Copy to a temporary staging directory first to avoid file lock errors if a file is open
            string tempStage = Path.Combine(Path.GetTempPath(), "ezgo_save_stage_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            try
            {
                CopyDirectorySafe(saveDir, tempStage);
                if (File.Exists(zipPath)) File.Delete(zipPath);
                ZipFile.CreateFromDirectory(tempStage, zipPath, CompressionLevel.Optimal, false);
            }
            finally
            {
                try { if (Directory.Exists(tempStage)) Directory.Delete(tempStage, true); } catch { }
            }

            var metaMap = LoadMetaMap(backupDir);
            string cleanNote = string.IsNullOrWhiteSpace(note) ? "手动快照" : note.Trim();
            metaMap[fileName] = cleanNote;
            SaveMetaMap(backupDir, metaMap);

            FileInfo fi = new FileInfo(zipPath);
            return new SaveSnapshotInfo
            {
                id = fileName,
                fileName = fileName,
                createdAt = fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss"),
                note = cleanNote,
                sizeBytes = fi.Length,
                sizeLabel = FormatSize(fi.Length)
            };
        }

        public static void RestoreSnapshot(string gameId, string saveDir, string snapshotId)
        {
            if (string.IsNullOrEmpty(saveDir))
                throw new ArgumentException("未配置存档目录");

            string backupDir = GetGameBackupDir(gameId);
            string zipPath = Path.Combine(backupDir, Path.GetFileName(snapshotId));
            if (!File.Exists(zipPath))
                throw new FileNotFoundException("找不到指定的快照文件");

            // Auto safety backup of current state before restoring
            if (Directory.Exists(saveDir) && Directory.EnumerateFileSystemEntries(saveDir).Any())
            {
                try
                {
                    CreateSnapshot(gameId, saveDir, "回档前自动保护备份");
                }
                catch { }
            }

            Directory.CreateDirectory(saveDir);

            // Extract over target directory
            using (ZipArchive archive = ZipFile.OpenRead(zipPath))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    string destPath = Path.GetFullPath(Path.Combine(saveDir, entry.FullName));
                    string destRoot = Path.GetFullPath(saveDir);
                    if (!destPath.StartsWith(destRoot, StringComparison.OrdinalIgnoreCase)) continue;

                    if (string.IsNullOrEmpty(entry.Name))
                    {
                        Directory.CreateDirectory(destPath);
                    }
                    else
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(destPath));
                        entry.ExtractToFile(destPath, true);
                    }
                }
            }
        }

        public static void DeleteSnapshot(string gameId, string snapshotId)
        {
            string backupDir = GetGameBackupDir(gameId);
            string zipPath = Path.Combine(backupDir, Path.GetFileName(snapshotId));
            if (File.Exists(zipPath)) File.Delete(zipPath);

            var metaMap = LoadMetaMap(backupDir);
            if (metaMap.Remove(Path.GetFileName(snapshotId)))
            {
                SaveMetaMap(backupDir, metaMap);
            }
        }

        private static void CopyDirectorySafe(string src, string dst)
        {
            Directory.CreateDirectory(dst);
            foreach (string file in Directory.GetFiles(src))
            {
                try
                {
                    string target = Path.Combine(dst, Path.GetFileName(file));
                    File.Copy(file, target, true);
                }
                catch { }
            }
            foreach (string sub in Directory.GetDirectories(src))
            {
                string name = Path.GetFileName(sub);
                if (name.Equals("Unity", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("Crashes", StringComparison.OrdinalIgnoreCase))
                    continue;
                CopyDirectorySafe(sub, Path.Combine(dst, name));
            }
        }

        private static Dictionary<string, string> LoadMetaMap(string backupDir)
        {
            string path = Path.Combine(backupDir, "meta.json");
            try
            {
                if (File.Exists(path))
                {
                    var ser = new JavaScriptSerializer();
                    var map = ser.Deserialize<Dictionary<string, string>>(File.ReadAllText(path, Encoding.UTF8));
                    if (map != null) return map;
                }
            }
            catch { }
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        private static void SaveMetaMap(string backupDir, Dictionary<string, string> map)
        {
            try
            {
                string path = Path.Combine(backupDir, "meta.json");
                var ser = new JavaScriptSerializer();
                File.WriteAllText(path, ser.Serialize(map), Encoding.UTF8);
            }
            catch { }
        }

        private static string ComputeShortHash(string s)
        {
            using (SHA1 sha = SHA1.Create())
            {
                byte[] b = sha.ComputeHash(Encoding.UTF8.GetBytes(s));
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < 8; i++) sb.Append(b[i].ToString("x2"));
                return sb.ToString();
            }
        }

        private static string FormatSize(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024 * 1024) return (bytes / 1024.0).ToString("0.0") + " KB";
            return (bytes / (1024.0 * 1024.0)).ToString("0.00") + " MB";
        }
    }
}

