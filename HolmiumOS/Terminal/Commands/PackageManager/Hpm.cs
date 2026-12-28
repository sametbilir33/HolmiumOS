using System.IO.Compression;
using System.Text;
using System.Text.Json;
using HolmiumOS.Network;
using HolmiumOS.Network.HTTP;
using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.PackageManager
{
    public sealed class Hpm : ICommand
    {
        public string Name => "hpm";
        public string Description => "HolmiumOS package manager";

        private const string RepoConfig = "/mnt/etc/holmium/repositories.conf";
        private const string RepoDatabase = "/mnt/var/lib/holmium/repository.json";
        private const string PackageDatabase = "/mnt/var/lib/holmium/packages";
        private const string CacheDirectory = "/mnt/var/cache/holmium";
        private const string AdminAction = PolkitActions.Administrator;
        private const int MaxPackageSize = 64 * 1024 * 1024;

        internal sealed class Repository
        {
            public string name { get; set; } = "";
            public List<Package> packages { get; set; } = new();
        }

        internal sealed class Package
        {
            public string name { get; set; } = "";
            public string version { get; set; } = "";
            public string description { get; set; } = "";
            public string url { get; set; } = "";
        }

        internal sealed class InstalledPackage
        {
            public string name { get; set; } = "";
            public string version { get; set; } = "";
            public List<string> files { get; set; } = new();
        }

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length == 0) return Help(context);

            try
            {
                switch (args[0].ToLowerInvariant())
                {
                    case "install":
                        return args.Length < 2 ? Error(context, "Paket adi gerekli.") : Install(context, args[1]);

                    case "remove":
                        return args.Length < 2 ? Error(context, "Paket adi gerekli.") : Remove(context, args[1], false);

                    case "purge":
                        return args.Length < 2 ? Error(context, "Paket adi gerekli.") : Remove(context, args[1], true);

                    case "search":
                        return Search(context, args.Length > 1 ? string.Join(" ", args.Skip(1)) : "");

                    case "show":
                        return args.Length < 2 ? Error(context, "Paket adi gerekli.") : Show(context, args[1]);

                    case "update":
                        if (Sync(context) != 0) return 1;
                        return Upgrade(context);

                    case "upgrade":
                        return Upgrade(context);

                    case "list":
                        return ListInstalled(context);

                    case "clean":
                        return Clean(context);

                    case "help":
                    case "--help":
                    case "-h":
                        return Help(context);

                    default:
                        return Error(context, "Bilinmeyen komut: " + args[0]);
                }
            }
            catch (Exception ex)
            {
                context.WriteError("hpm: " + ex.Message + "\n");
                return 1;
            }
        }

        private static int Sync(CommandContext context)
        {
            if (!NetworkManager.IsConnected) return Error(context, "Ag baglantisi yok.");

            string[] repositories = GetRepositories();
            if (repositories.Length == 0) return Error(context, "Repository listesi bos. " + RepoConfig + " dosyasini olusturun.");

            List<Package> packages = new();
            foreach (string url in repositories)
            {
                context.Write("Depo guncelleniyor: " + url + "\n");
                HTTPResponse response = new HTTPClient(url) { TimeoutSeconds = 60 }.Get();
                if (response.StatusCode != 200) return Error(context, "Depo indirilemedi: HTTP " + response.StatusCode);

                Repository? repository = JsonSerializer.Deserialize(response.Body, HpmJsonContext.Default.Repository);
                if (repository == null || repository.packages == null) return Error(context, "Gecersiz repository JSON: " + url);

                foreach (Package package in repository.packages)
                {
                    if (packages.Any(x => x.name.Equals(package.name, StringComparison.OrdinalIgnoreCase)))
                        return Error(context, "Ayni paket birden fazla depoda bulundu: " + package.name);

                    packages.Add(package);
                }
            }

            Repository merged = new() { name = "HolmiumOS repositories", packages = packages };
            if (!CreateDirectoryTree("/mnt/var/lib/holmium")) return Error(context, "Repository dizini olusturulamadi.");

            byte[] serializedRepo = JsonSerializer.SerializeToUtf8Bytes(merged, HpmJsonContext.Default.Repository);
            if (!FileSystemManager.WriteBytes(RepoDatabase, serializedRepo))
                return Error(context, "Repository veritabani kaydedilemedi.");

            context.Write("Paket listesi guncellendi. " + packages.Count + " paket bulundu.\n");
            return 0;
        }

        private static string[] GetRepositories()
        {
            if (!FileSystemManager.FileExists(RepoConfig)) return Array.Empty<string>();

            return FileSystemManager.ReadFile(RepoConfig)
                .Split('\n')
                .Select(x => x.Trim())
                .Where(x => !string.IsNullOrWhiteSpace(x) && !x.StartsWith("#"))
                .ToArray();
        }

        private static Repository LoadRepository()
        {
            if (!FileSystemManager.FileExists(RepoDatabase)) throw new Exception("Once hpm update komutunu calistirin.");
            byte[] data = FileSystemManager.ReadBytes(RepoDatabase);
            return JsonSerializer.Deserialize(data, HpmJsonContext.Default.Repository)
                ?? throw new Exception("Repository veritabani okunamadi.");
        }

        private static int Search(CommandContext context, string query)
        {
            Repository repo = LoadRepository();
            List<Package> results = repo.packages
                .Where(x => x.name.Contains(query, StringComparison.OrdinalIgnoreCase) || x.description.Contains(query, StringComparison.OrdinalIgnoreCase))
                .OrderBy(x => x.name)
                .ToList();

            foreach (Package package in results)
                context.Write(package.name + " " + package.version + " - " + package.description + "\n");

            context.Write(results.Count + " paket bulundu.\n");
            return 0;
        }

        private static int Show(CommandContext context, string name)
        {
            Package? package = LoadRepository().packages.FirstOrDefault(x => x.name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (package == null) return Error(context, "Paket bulunamadi: " + name);

            context.Write("Package: " + package.name + "\n");
            context.Write("Version: " + package.version + "\n");
            context.Write("Description: " + package.description + "\n");
            context.Write("Download: " + package.url + "\n");
            return 0;
        }

        private static bool Authorize()
        {
            if (!UserManager.IsLoggedIn) return false;
            if (Polkit.IsAuthorized(AdminAction)) return true;

            TaskCompletionSource<bool> authorization = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Polkit.RequestAuthorization(AdminAction, "hpm paket yoneticisi sistem dosyalarini degistirecek.", granted => authorization.TrySetResult(granted));
            return authorization.Task.GetAwaiter().GetResult();
        }

        private static int Install(CommandContext context, string name)
        {
            if (!IsSafePackageName(name)) return Error(context, "Gecersiz paket adi: " + name);

            Repository repository = LoadRepository();
            Package? package = repository.packages.FirstOrDefault(x => x.name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (package == null) return Error(context, "Paket bulunamadi: " + name);

            InstalledPackage? oldPackage = ReadInstalled(name);
            if (oldPackage != null && oldPackage.version == package.version)
            {
                context.Write(name + " zaten guncel.\n");
                return 0;
            }

            if (!Authorize()) return Error(context, "Yonetici yetkisi reddedildi.");
            if (!NetworkManager.IsConnected) return Error(context, "Ag baglantisi yok.");
            bool isHttps = package.url.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
            bool isLocalHttp = package.url.StartsWith("http://10.0.2.2:", StringComparison.OrdinalIgnoreCase)
                            || package.url.StartsWith("http://127.0.0.1:", StringComparison.OrdinalIgnoreCase);

            if (!isHttps && !isLocalHttp)
                return Error(context, "Paket URL adresi HTTPS olmali.");

            context.Write("Indiriliyor: " + package.name + " " + package.version + "\n");
            HTTPResponse response = new HTTPClient(package.url) { TimeoutSeconds = 120 }.Get();

            if (response.StatusCode != 200) return Error(context, "Indirme basarisiz: HTTP " + response.StatusCode);
            if (response.Body.Length == 0 || response.Body.Length > MaxPackageSize) return Error(context, "Paket boyutu gecersiz.");

            if (!IsSafePathSegment(package.version)) return Error(context, "Gecersiz paket surumu: " + package.version);
            if (!CreateDirectoryTree(CacheDirectory)) return Error(context, "Onbellek dizini olusturulamadi.");
            string cachePath = CacheDirectory + "/" + package.name + "-" + package.version + ".zip";
            if (!FileSystemManager.WriteBytes(cachePath, response.Body)) return Error(context, "Paket onbellegi yazilamadi.");

            List<string> installedFiles = new();
            using MemoryStream memory = new(response.Body);
            using ZipArchive archive = new(memory, ZipArchiveMode.Read);

            if (archive.Entries.Count == 0) return Error(context, "Paket arsivi bos.");

            foreach (ZipArchiveEntry entry in archive.Entries)
            {
                if (entry.FullName == "manifest.json") continue;

                string entryPath = entry.FullName.Replace('\\', '/');
                if (!entryPath.StartsWith("root/", StringComparison.Ordinal)) return Error(context, "Gecersiz paket dosya yolu: " + entry.FullName);

                string relative = entryPath.Substring(5);
                bool isDirectory = relative.EndsWith("/", StringComparison.Ordinal);
                relative = relative.TrimEnd('/');

                if (relative.Length == 0 && isDirectory) continue;
                if (!IsSafeRelativePath(relative)) return Error(context, "Guvenli olmayan paket yolu: " + relative);

                string virtualPath = "/mnt/" + relative;
                string target = FileSystemManager.ResolvePath(virtualPath);

                if (!target.Equals("/mnt", StringComparison.OrdinalIgnoreCase) && !target.StartsWith("/mnt/", StringComparison.OrdinalIgnoreCase))
                    return Error(context, "Paket yolu izin verilen alanin disina cikiyor: " + relative);

                if (isDirectory)
                {
                    if (!CreateDirectoryTree(target)) return Error(context, "Dizin olusturulamadi: " + relative);
                    continue;
                }

                if (entry.Length > MaxPackageSize) return Error(context, "Paket icinde cok buyuk dosya var.");

                string parent = target.Substring(0, target.LastIndexOf('/'));
                if (!CreateDirectoryTree(parent)) return Error(context, "Dizin olusturulamadi: " + parent);

                using Stream source = entry.Open();
                using MemoryStream output = new();
                source.CopyTo(output);

                if (output.Length > MaxPackageSize) return Error(context, "Paket icinde cok buyuk dosya var.");
                if (!FileSystemManager.WriteBytes(target, output.ToArray())) return Error(context, "Dosya yazilamadi: " + target);

                installedFiles.Add(target);
            }

            if (!CreateDirectoryTree(PackageDatabase)) return Error(context, "Paket veritabani dizini olusturulamadi.");
            InstalledPackage installed = new() { name = package.name, version = package.version, files = installedFiles };
            string databasePath = PackageDatabase + "/" + package.name + ".json";

            string serializedInstalled = JsonSerializer.Serialize(installed, HpmJsonContext.Default.InstalledPackage);
            if (!FileSystemManager.WriteFile(databasePath, serializedInstalled))
                return Error(context, "Paket veritabani kaydedilemedi.");

            if (oldPackage != null)
                RemoveObsoleteFiles(oldPackage, installed);

            context.Write("Kuruldu: " + package.name + " " + package.version + "\n");
            return 0;
        }

        private static bool IsSafeRelativePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || path.StartsWith("/", StringComparison.Ordinal) || path.Contains(':') || path.Contains('\0')) return false;
            string[] parts = path.Split('/');
            return parts.All(x => x.Length > 0 && x != "." && x != "..");
        }

        private static bool IsSafePackageName(string name)
        {
            return IsSafePathSegment(name) && name != "." && name != "..";
        }

        private static bool IsSafePathSegment(string value)
        {
            return !string.IsNullOrWhiteSpace(value) && value.All(c => char.IsLetterOrDigit(c) || c == '.' || c == '_' || c == '-' || c == '+');
        }

        private static bool CreateDirectoryTree(string path)
        {
            string normalized = path.Replace('\\', '/').TrimEnd('/');
            if (normalized.Length == 0 || normalized == "/") return true;
            string current = "";
            foreach (string part in normalized.Split('/').Where(x => x.Length > 0))
            {
                current += "/" + part;
                if (!FileSystemManager.DirectoryExists(current) && !FileSystemManager.CreateDirectory(current))
                    return false;
            }
            return true;
        }

        private static void RemoveObsoleteFiles(InstalledPackage oldPackage, InstalledPackage newPackage)
        {
            foreach (string file in oldPackage.files)
                if (!newPackage.files.Contains(file, StringComparer.OrdinalIgnoreCase) && FileSystemManager.FileExists(file))
                    FileSystemManager.DeleteFile(file);
        }

        private static InstalledPackage? ReadInstalled(string name)
        {
            string path = PackageDatabase + "/" + name + ".json";
            if (!FileSystemManager.FileExists(path)) return null;
            string json = FileSystemManager.ReadFile(path);
            return string.IsNullOrWhiteSpace(json)
                ? null
                : JsonSerializer.Deserialize(json, HpmJsonContext.Default.InstalledPackage);
        }

        private static int Upgrade(CommandContext context)
        {
            Repository repository = LoadRepository();
            if (!Authorize()) return Error(context, "Yonetici yetkisi reddedildi.");

            FileSystemManager.CreateDirectory(PackageDatabase);
            string[] installedFiles = FileSystemManager.GetFiles(PackageDatabase);
            int upgraded = 0;

            foreach (string file in installedFiles)
            {
                if (!file.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) continue;
                InstalledPackage? installed = JsonSerializer.Deserialize(
                    FileSystemManager.ReadFile(file),
                    HpmJsonContext.Default.InstalledPackage);
                if (installed == null) continue;

                Package? available = repository.packages.FirstOrDefault(x => x.name.Equals(installed.name, StringComparison.OrdinalIgnoreCase));
                if (available == null || CompareVersions(available.version, installed.version) <= 0) continue;

                context.Write("Yukseltiliyor: " + installed.name + " " + installed.version + " -> " + available.version + "\n");
                if (Install(context, installed.name) != 0)
                    return Error(context, "Paket yukseltilirken hata olustu: " + installed.name);

                upgraded++;
            }

            context.Write(upgraded + " paket yukseltilde.\n");
            return 0;
        }

        private static int CompareVersions(string left, string right)
        {
            if (Version.TryParse(left, out Version? a) && Version.TryParse(right, out Version? b))
                return a.CompareTo(b);

            return string.Compare(left, right, StringComparison.OrdinalIgnoreCase);
        }

        private static int ListInstalled(CommandContext context)
        {
            if (!FileSystemManager.DirectoryExists(PackageDatabase))
            {
                context.Write("Kurulu paket bulunamadi.\n");
                return 0;
            }

            foreach (string file in FileSystemManager.GetFiles(PackageDatabase))
            {
                if (!file.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) continue;
                InstalledPackage? package = JsonSerializer.Deserialize(
                    FileSystemManager.ReadFile(file),
                    HpmJsonContext.Default.InstalledPackage);
                if (package != null) context.Write(package.name + " " + package.version + "\n");
            }

            return 0;
        }

        private static int Remove(CommandContext context, string name, bool purge)
        {
            if (!IsSafePackageName(name)) return Error(context, "Gecersiz paket adi: " + name);

            InstalledPackage? package = ReadInstalled(name);
            if (package == null) return Error(context, "Paket kurulu degil: " + name);
            if (!Authorize()) return Error(context, "Yonetici yetkisi reddedildi.");

            foreach (string file in package.files)
            {
                if (!purge && file.StartsWith("/mnt/etc/", StringComparison.OrdinalIgnoreCase)) continue;
                if (FileSystemManager.FileExists(file)) FileSystemManager.DeleteFile(file);
            }

            FileSystemManager.DeleteFile(PackageDatabase + "/" + name + ".json");
            context.Write((purge ? "Tamamen kaldirildi: " : "Kaldirildi: ") + name + "\n");
            return 0;
        }

        private static int Clean(CommandContext context)
        {
            if (!FileSystemManager.DirectoryExists(CacheDirectory)) return 0;
            if (!Authorize()) return Error(context, "Yonetici yetkisi reddedildi.");

            foreach (string file in FileSystemManager.GetFiles(CacheDirectory))
                FileSystemManager.DeleteFile(file);

            context.Write("Paket onbellegi temizlendi.\n");
            return 0;
        }

        private static int Error(CommandContext context, string message)
        {
            context.WriteError("hpm: " + message + "\n");
            return 1;
        }

        private static int Help(CommandContext context)
        {
            context.Write("Holmium Package Manager\n\n");
            context.Write("hpm install <package>  Paket yukle\n");
            context.Write("hpm remove <package>   Paket kaldir\n");
            context.Write("hpm purge <package>    Yapilandirma dosyalariyla kaldir\n");
            context.Write("hpm search <query>     Paket ara\n");
            context.Write("hpm show <package>     Paket bilgisi\n");
            context.Write("hpm update             Depolari guncelle ve paketleri yukseltil\n");
            context.Write("hpm upgrade            Paketleri yukseltil\n");
            context.Write("hpm list               Kurulu paketleri listele\n");
            context.Write("hpm clean              Onbellegi temizle\n");
            return 0;
        }
    }
}