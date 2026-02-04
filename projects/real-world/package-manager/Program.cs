using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

// ==================== Data Models ====================
public class Package
{
    public string Name { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public Dictionary<string, string> Dependencies { get; set; } = new();
}

public class PackageManifest
{
    public string Name { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public Dictionary<string, string> Dependencies { get; set; } = new();
    public Dictionary<string, string> DevDependencies { get; set; } = new();
}

public class LockFile
{
    public string Name { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public Dictionary<string, LockEntry> Packages { get; set; } = new();
}

public class LockEntry
{
    public string Version { get; set; } = string.Empty;
    public Dictionary<string, string> Dependencies { get; set; } = new();
}

public class ResolvedPackage
{
    public string Name { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public int Depth { get; set; }
    public List<string> DependencyPath { get; set; } = new();
}

// ==================== Semantic Version ====================
public class SemanticVersion : IComparable<SemanticVersion>
{
    public int Major { get; set; }
    public int Minor { get; set; }
    public int Patch { get; set; }
    public string? Prerelease { get; set; }

    public static SemanticVersion Parse(string version)
    {
        var cleanVersion = version.TrimStart('v', '^', '~', '>', '<', '=', ' ');
        var match = Regex.Match(cleanVersion, @"^(\d+)\.(\d+)\.(\d+)(?:-([a-zA-Z0-9.-]+))?");

        if (!match.Success)
            throw new FormatException($"Invalid version format: {version}");

        return new SemanticVersion
        {
            Major = int.Parse(match.Groups[1].Value),
            Minor = int.Parse(match.Groups[2].Value),
            Patch = int.Parse(match.Groups[3].Value),
            Prerelease = match.Groups[4].Success ? match.Groups[4].Value : null
        };
    }

    public override string ToString()
    {
        var version = $"{Major}.{Minor}.{Patch}";
        if (!string.IsNullOrEmpty(Prerelease))
            version += $"-{Prerelease}";
        return version;
    }

    public int CompareTo(SemanticVersion? other)
    {
        if (other == null) return 1;

        var majorCompare = Major.CompareTo(other.Major);
        if (majorCompare != 0) return majorCompare;

        var minorCompare = Minor.CompareTo(other.Minor);
        if (minorCompare != 0) return minorCompare;

        var patchCompare = Patch.CompareTo(other.Patch);
        if (patchCompare != 0) return patchCompare;

        if (Prerelease == null && other.Prerelease == null) return 0;
        if (Prerelease == null) return 1;
        if (other.Prerelease == null) return -1;

        return string.Compare(Prerelease, other.Prerelease, StringComparison.Ordinal);
    }
}

// ==================== Version Constraint Parser ====================
public class VersionConstraint
{
    public string Operator { get; set; } = string.Empty;
    public SemanticVersion Version { get; set; } = null!;

    public static VersionConstraint Parse(string constraint)
    {
        constraint = constraint.Trim();

        if (constraint.StartsWith("^"))
        {
            return new VersionConstraint
            {
                Operator = "^",
                Version = SemanticVersion.Parse(constraint.Substring(1))
            };
        }
        else if (constraint.StartsWith("~"))
        {
            return new VersionConstraint
            {
                Operator = "~",
                Version = SemanticVersion.Parse(constraint.Substring(1))
            };
        }
        else if (constraint.StartsWith(">="))
        {
            return new VersionConstraint
            {
                Operator = ">=",
                Version = SemanticVersion.Parse(constraint.Substring(2))
            };
        }
        else if (constraint.StartsWith("<="))
        {
            return new VersionConstraint
            {
                Operator = "<=",
                Version = SemanticVersion.Parse(constraint.Substring(2))
            };
        }
        else if (constraint.StartsWith(">"))
        {
            return new VersionConstraint
            {
                Operator = ">",
                Version = SemanticVersion.Parse(constraint.Substring(1))
            };
        }
        else if (constraint.StartsWith("<"))
        {
            return new VersionConstraint
            {
                Operator = "<",
                Version = SemanticVersion.Parse(constraint.Substring(1))
            };
        }
        else
        {
            return new VersionConstraint
            {
                Operator = "=",
                Version = SemanticVersion.Parse(constraint)
            };
        }
    }

    public bool Satisfies(SemanticVersion version)
    {
        return Operator switch
        {
            "^" => SatisfiesCaret(version),
            "~" => SatisfiesTilde(version),
            ">=" => version.CompareTo(Version) >= 0,
            "<=" => version.CompareTo(Version) <= 0,
            ">" => version.CompareTo(Version) > 0,
            "<" => version.CompareTo(Version) < 0,
            "=" => version.CompareTo(Version) == 0,
            _ => false
        };
    }

    private bool SatisfiesCaret(SemanticVersion version)
    {
        if (version.Major != Version.Major) return false;
        if (Version.Major > 0)
        {
            return version.CompareTo(Version) >= 0 && version.Major == Version.Major;
        }
        if (Version.Minor > 0)
        {
            return version.CompareTo(Version) >= 0 && version.Minor == Version.Minor && version.Major == 0;
        }
        return version.CompareTo(Version) == 0;
    }

    private bool SatisfiesTilde(SemanticVersion version)
    {
        return version.Major == Version.Major &&
               version.Minor == Version.Minor &&
               version.CompareTo(Version) >= 0;
    }

    public override string ToString()
    {
        return $"{Operator}{Version}";
    }
}

// ==================== Package Registry (Simulated) ====================
public class PackageRegistry
{
    private readonly Dictionary<string, List<Package>> _packages = new();

    public PackageRegistry()
    {
        InitializeSamplePackages();
    }

    private void InitializeSamplePackages()
    {
        // Simulate a package registry with various versions
        AddPackage("express", "4.18.2", new() { { "body-parser", "^1.20.0" }, { "cookie", "~0.5.0" } });
        AddPackage("express", "4.17.1", new() { { "body-parser", "^1.19.0" }, { "cookie", "~0.4.0" } });
        AddPackage("express", "3.21.2", new() { { "body-parser", "^1.18.0" } });

        AddPackage("react", "18.2.0", new() { { "loose-envify", "^1.1.0" } });
        AddPackage("react", "18.1.0", new() { { "loose-envify", "^1.1.0" } });
        AddPackage("react", "17.0.2", new() { { "loose-envify", "^1.1.0" } });

        AddPackage("react-dom", "18.2.0", new() { { "react", "^18.2.0" }, { "scheduler", "^0.23.0" } });
        AddPackage("react-dom", "18.1.0", new() { { "react", "^18.1.0" }, { "scheduler", "^0.22.0" } });
        AddPackage("react-dom", "17.0.2", new() { { "react", "^17.0.2" }, { "scheduler", "^0.20.0" } });

        AddPackage("lodash", "4.17.21");
        AddPackage("lodash", "4.17.20");
        AddPackage("lodash", "3.10.1");

        AddPackage("body-parser", "1.20.1", new() { { "type-is", "~1.6.18" } });
        AddPackage("body-parser", "1.20.0", new() { { "type-is", "~1.6.18" } });
        AddPackage("body-parser", "1.19.2", new() { { "type-is", "~1.6.18" } });
        AddPackage("body-parser", "1.19.0", new() { { "type-is", "~1.6.17" } });
        AddPackage("body-parser", "1.18.3", new() { { "type-is", "~1.6.16" } });

        AddPackage("cookie", "0.5.0");
        AddPackage("cookie", "0.4.2");
        AddPackage("cookie", "0.4.1");
        AddPackage("cookie", "0.4.0");

        AddPackage("type-is", "1.6.18");
        AddPackage("type-is", "1.6.17");
        AddPackage("type-is", "1.6.16");

        AddPackage("loose-envify", "1.4.0");
        AddPackage("loose-envify", "1.3.0");
        AddPackage("loose-envify", "1.1.0");

        AddPackage("scheduler", "0.23.0");
        AddPackage("scheduler", "0.22.0");
        AddPackage("scheduler", "0.20.2");
        AddPackage("scheduler", "0.20.1");
        AddPackage("scheduler", "0.20.0");

        AddPackage("axios", "1.4.0", new() { { "follow-redirects", "^1.15.0" } });
        AddPackage("axios", "1.3.4", new() { { "follow-redirects", "^1.15.0" } });
        AddPackage("axios", "0.27.2", new() { { "follow-redirects", "^1.14.0" } });

        AddPackage("follow-redirects", "1.15.2");
        AddPackage("follow-redirects", "1.15.0");
        AddPackage("follow-redirects", "1.14.9");
        AddPackage("follow-redirects", "1.14.0");

        AddPackage("typescript", "5.1.3");
        AddPackage("typescript", "5.0.4");
        AddPackage("typescript", "4.9.5");

        AddPackage("webpack", "5.88.0", new() { { "webpack-sources", "^3.2.3" } });
        AddPackage("webpack", "5.87.0", new() { { "webpack-sources", "^3.2.3" } });
        AddPackage("webpack", "4.46.0", new() { { "webpack-sources", "^1.4.3" } });

        AddPackage("webpack-sources", "3.2.3");
        AddPackage("webpack-sources", "3.2.2");
        AddPackage("webpack-sources", "1.4.3");
    }

    private void AddPackage(string name, string version, Dictionary<string, string>? dependencies = null)
    {
        if (!_packages.ContainsKey(name))
            _packages[name] = new List<Package>();

        _packages[name].Add(new Package
        {
            Name = name,
            Version = version,
            Dependencies = dependencies ?? new Dictionary<string, string>()
        });
    }

    public List<Package> GetVersions(string packageName)
    {
        return _packages.TryGetValue(packageName, out var versions)
            ? versions.OrderByDescending(p => SemanticVersion.Parse(p.Version)).ToList()
            : new List<Package>();
    }

    public Package? FindBestMatch(string packageName, string constraint)
    {
        var versions = GetVersions(packageName);
        if (versions.Count == 0) return null;

        var versionConstraint = VersionConstraint.Parse(constraint);

        foreach (var package in versions)
        {
            var version = SemanticVersion.Parse(package.Version);
            if (versionConstraint.Satisfies(version))
            {
                return package;
            }
        }

        return null;
    }

    public bool PackageExists(string packageName)
    {
        return _packages.ContainsKey(packageName);
    }
}

// ==================== Dependency Resolver ====================
public class DependencyResolver
{
    private readonly PackageRegistry _registry;
    private readonly Dictionary<string, string> _resolved = new();
    private readonly HashSet<string> _resolving = new();

    public DependencyResolver(PackageRegistry registry)
    {
        _registry = registry;
    }

    public Dictionary<string, string> Resolve(Dictionary<string, string> dependencies)
    {
        _resolved.Clear();
        _resolving.Clear();

        foreach (var (name, constraint) in dependencies)
        {
            ResolveDependency(name, constraint, new List<string>());
        }

        return _resolved;
    }

    private void ResolveDependency(string name, string constraint, List<string> path)
    {
        if (_resolved.ContainsKey(name))
        {
            var existingVersion = _resolved[name];
            var existingConstraint = VersionConstraint.Parse(constraint);
            var existing = SemanticVersion.Parse(existingVersion);

            if (!existingConstraint.Satisfies(existing))
            {
                throw new InvalidOperationException(
                    $"Dependency conflict: {name}\n" +
                    $"  Required: {constraint}\n" +
                    $"  Installed: {existingVersion}\n" +
                    $"  Path: {string.Join(" → ", path)} → {name}");
            }
            return;
        }

        if (_resolving.Contains(name))
        {
            throw new InvalidOperationException(
                $"Circular dependency detected: {string.Join(" → ", path)} → {name}");
        }

        _resolving.Add(name);
        path.Add(name);

        var package = _registry.FindBestMatch(name, constraint);
        if (package == null)
        {
            throw new InvalidOperationException(
                $"Cannot find package '{name}' matching '{constraint}'\n" +
                $"  Path: {string.Join(" → ", path)}");
        }

        _resolved[name] = package.Version;

        foreach (var (depName, depConstraint) in package.Dependencies)
        {
            ResolveDependency(depName, depConstraint, new List<string>(path));
        }

        _resolving.Remove(name);
    }

    public List<ResolvedPackage> GetDependencyTree(Dictionary<string, string> dependencies)
    {
        var tree = new List<ResolvedPackage>();
        var resolved = Resolve(dependencies);

        void BuildTree(string name, string constraint, int depth, List<string> path)
        {
            if (!resolved.ContainsKey(name)) return;

            var version = resolved[name];
            tree.Add(new ResolvedPackage
            {
                Name = name,
                Version = version,
                Depth = depth,
                DependencyPath = new List<string>(path)
            });

            var package = _registry.FindBestMatch(name, constraint);
            if (package != null)
            {
                var newPath = new List<string>(path) { name };
                foreach (var (depName, depConstraint) in package.Dependencies)
                {
                    BuildTree(depName, depConstraint, depth + 1, newPath);
                }
            }
        }

        foreach (var (name, constraint) in dependencies)
        {
            BuildTree(name, constraint, 0, new List<string>());
        }

        return tree;
    }
}

// ==================== Package Manager ====================
public class PackageManager
{
    private readonly PackageRegistry _registry;
    private readonly string _manifestPath;
    private readonly string _lockFilePath;

    public PackageManager(string manifestPath = "package.json", string lockFilePath = "package-lock.json")
    {
        _registry = new PackageRegistry();
        _manifestPath = manifestPath;
        _lockFilePath = lockFilePath;
    }

    public void Install(bool dev = false)
    {
        if (!File.Exists(_manifestPath))
        {
            Console.WriteLine($"❌ Error: {_manifestPath} not found");
            return;
        }

        Console.WriteLine($"📦 Reading {_manifestPath}...\n");
        var manifest = ReadManifest();

        var allDependencies = new Dictionary<string, string>(manifest.Dependencies);
        if (dev)
        {
            foreach (var (key, value) in manifest.DevDependencies)
            {
                allDependencies[key] = value;
            }
        }

        if (allDependencies.Count == 0)
        {
            Console.WriteLine("✅ No dependencies to install");
            return;
        }

        Console.WriteLine($"🔍 Resolving dependencies...\n");

        try
        {
            var resolver = new DependencyResolver(_registry);
            var resolved = resolver.Resolve(allDependencies);

            Console.WriteLine($"✅ Resolved {resolved.Count} packages:\n");

            foreach (var (name, version) in resolved.OrderBy(x => x.Key))
            {
                Console.WriteLine($"  ✓ {name}@{version}");
            }

            Console.WriteLine($"\n📝 Generating {_lockFilePath}...");
            WriteLockFile(manifest, resolved);

            Console.WriteLine($"✅ Installation complete! Installed {resolved.Count} packages.\n");
        }
        catch (InvalidOperationException ex)
        {
            Console.WriteLine($"❌ Error: {ex.Message}\n");
        }
    }

    public void Add(string packageName, string? version = null, bool dev = false)
    {
        Console.WriteLine($"📦 Adding {packageName}...\n");

        var manifest = File.Exists(_manifestPath) ? ReadManifest() : new PackageManifest();
        var constraint = version ?? "^latest";

        if (constraint == "^latest")
        {
            var versions = _registry.GetVersions(packageName);
            if (versions.Count == 0)
            {
                Console.WriteLine($"❌ Error: Package '{packageName}' not found in registry");
                return;
            }
            constraint = $"^{versions[0].Version}";
        }

        var package = _registry.FindBestMatch(packageName, constraint);
        if (package == null)
        {
            Console.WriteLine($"❌ Error: Cannot find '{packageName}' matching '{constraint}'");
            return;
        }

        if (dev)
        {
            manifest.DevDependencies[packageName] = constraint;
            Console.WriteLine($"✓ Added {packageName}@{constraint} to devDependencies");
        }
        else
        {
            manifest.Dependencies[packageName] = constraint;
            Console.WriteLine($"✓ Added {packageName}@{constraint} to dependencies");
        }

        WriteManifest(manifest);
        Console.WriteLine($"✓ Updated {_manifestPath}\n");

        Console.WriteLine("🔍 Resolving dependencies...\n");
        Install(dev);
    }

    public void Remove(string packageName)
    {
        if (!File.Exists(_manifestPath))
        {
            Console.WriteLine($"❌ Error: {_manifestPath} not found");
            return;
        }

        var manifest = ReadManifest();
        var removed = false;

        if (manifest.Dependencies.Remove(packageName))
        {
            Console.WriteLine($"✓ Removed {packageName} from dependencies");
            removed = true;
        }

        if (manifest.DevDependencies.Remove(packageName))
        {
            Console.WriteLine($"✓ Removed {packageName} from devDependencies");
            removed = true;
        }

        if (!removed)
        {
            Console.WriteLine($"❌ Package '{packageName}' not found in dependencies");
            return;
        }

        WriteManifest(manifest);
        Console.WriteLine($"✓ Updated {_manifestPath}\n");

        Console.WriteLine("🔍 Resolving remaining dependencies...\n");
        Install();
    }

    public void List()
    {
        if (!File.Exists(_manifestPath))
        {
            Console.WriteLine($"❌ Error: {_manifestPath} not found");
            return;
        }

        var manifest = ReadManifest();

        Console.WriteLine($"📦 {manifest.Name}@{manifest.Version}\n");

        if (manifest.Dependencies.Count > 0)
        {
            Console.WriteLine("Dependencies:");
            foreach (var (name, version) in manifest.Dependencies.OrderBy(x => x.Key))
            {
                Console.WriteLine($"  {name}: {version}");
            }
            Console.WriteLine();
        }

        if (manifest.DevDependencies.Count > 0)
        {
            Console.WriteLine("Dev Dependencies:");
            foreach (var (name, version) in manifest.DevDependencies.OrderBy(x => x.Key))
            {
                Console.WriteLine($"  {name}: {version}");
            }
            Console.WriteLine();
        }

        if (manifest.Dependencies.Count == 0 && manifest.DevDependencies.Count == 0)
        {
            Console.WriteLine("No dependencies\n");
        }
    }

    public void Graph()
    {
        if (!File.Exists(_manifestPath))
        {
            Console.WriteLine($"❌ Error: {_manifestPath} not found");
            return;
        }

        var manifest = ReadManifest();
        var allDependencies = new Dictionary<string, string>(manifest.Dependencies);
        foreach (var (key, value) in manifest.DevDependencies)
        {
            allDependencies[key] = value;
        }

        if (allDependencies.Count == 0)
        {
            Console.WriteLine("No dependencies to graph\n");
            return;
        }

        Console.WriteLine($"📊 Dependency Graph for {manifest.Name}@{manifest.Version}\n");

        try
        {
            var resolver = new DependencyResolver(_registry);
            var tree = resolver.GetDependencyTree(allDependencies);

            var printed = new HashSet<string>();

            foreach (var package in tree.OrderBy(p => p.Depth).ThenBy(p => p.Name))
            {
                var key = $"{package.Name}@{package.Version}";
                if (printed.Contains(key)) continue;
                printed.Add(key);

                var indent = new string("  ", package.Depth);
                var prefix = package.Depth > 0 ? "└─ " : "";
                Console.WriteLine($"{indent}{prefix}{package.Name}@{package.Version}");
            }

            Console.WriteLine($"\n✅ Total: {printed.Count} packages\n");
        }
        catch (InvalidOperationException ex)
        {
            Console.WriteLine($"❌ Error: {ex.Message}\n");
        }
    }

    public void Init(string name, string version = "1.0.0")
    {
        if (File.Exists(_manifestPath))
        {
            Console.Write($"⚠️  {_manifestPath} already exists. Overwrite? (y/N): ");
            var response = Console.ReadLine()?.ToLower();
            if (response != "y" && response != "yes")
            {
                Console.WriteLine("Aborted.\n");
                return;
            }
        }

        var manifest = new PackageManifest
        {
            Name = name,
            Version = version
        };

        WriteManifest(manifest);
        Console.WriteLine($"✅ Initialized {_manifestPath}\n");
    }

    private PackageManifest ReadManifest()
    {
        var json = File.ReadAllText(_manifestPath);
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        return JsonSerializer.Deserialize<PackageManifest>(json, options) ?? new PackageManifest();
    }

    private void WriteManifest(PackageManifest manifest)
    {
        var options = new JsonSerializerOptions { WriteIndented = true };
        var json = JsonSerializer.Serialize(manifest, options);
        File.WriteAllText(_manifestPath, json);
    }

    private void WriteLockFile(PackageManifest manifest, Dictionary<string, string> resolved)
    {
        var lockFile = new LockFile
        {
            Name = manifest.Name,
            Version = manifest.Version
        };

        foreach (var (name, version) in resolved)
        {
            var package = _registry.FindBestMatch(name, version);
            if (package != null)
            {
                lockFile.Packages[name] = new LockEntry
                {
                    Version = package.Version,
                    Dependencies = package.Dependencies
                };
            }
        }

        var options = new JsonSerializerOptions { WriteIndented = true };
        var json = JsonSerializer.Serialize(lockFile, options);
        File.WriteAllText(_lockFilePath, json);
    }
}

// ==================== CLI ====================
class Program
{
    static void Main(string[] args)
    {
        Console.WriteLine(@"
╔═══════════════════════════════════════╗
║   📦 Package Manager CLI v1.0.0       ║
║   Dependency Management Tool          ║
╚═══════════════════════════════════════╝
");

        if (args.Length == 0)
        {
            ShowHelp();
            return;
        }

        var command = args[0].ToLower();
        var pm = new PackageManager();

        try
        {
            switch (command)
            {
                case "init":
                    if (args.Length < 2)
                    {
                        Console.WriteLine("Usage: pkgman init <package-name> [version]\n");
                        return;
                    }
                    var version = args.Length > 2 ? args[2] : "1.0.0";
                    pm.Init(args[1], version);
                    break;

                case "install":
                case "i":
                    var dev = args.Length > 1 && (args[1] == "--dev" || args[1] == "-D");
                    pm.Install(dev);
                    break;

                case "add":
                    if (args.Length < 2)
                    {
                        Console.WriteLine("Usage: pkgman add <package-name> [version] [--dev]\n");
                        return;
                    }
                    var packageName = args[1];
                    var packageVersion = args.Length > 2 && !args[2].StartsWith("--") ? args[2] : null;
                    var isDev = args.Any(a => a == "--dev" || a == "-D");
                    pm.Add(packageName, packageVersion, isDev);
                    break;

                case "remove":
                case "rm":
                    if (args.Length < 2)
                    {
                        Console.WriteLine("Usage: pkgman remove <package-name>\n");
                        return;
                    }
                    pm.Remove(args[1]);
                    break;

                case "list":
                case "ls":
                    pm.List();
                    break;

                case "graph":
                    pm.Graph();
                    break;

                case "help":
                case "--help":
                case "-h":
                    ShowHelp();
                    break;

                default:
                    Console.WriteLine($"❌ Unknown command: {command}\n");
                    ShowHelp();
                    break;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"❌ Error: {ex.Message}\n");
        }
    }

    static void ShowHelp()
    {
        Console.WriteLine(@"Commands:

  init <name> [version]          Initialize a new package.json
                                 Example: pkgman init my-app 1.0.0

  install, i [--dev]             Install all dependencies from package.json
                                 Options:
                                   --dev, -D  Include devDependencies

  add <package> [version] [opts] Add a package to dependencies
                                 Examples:
                                   pkgman add react
                                   pkgman add react ^18.2.0
                                   pkgman add webpack --dev
                                 Options:
                                   --dev, -D  Add to devDependencies

  remove <package>, rm           Remove a package from dependencies
                                 Example: pkgman remove lodash

  list, ls                       List all dependencies

  graph                          Display dependency tree/graph

  help, --help, -h               Show this help message

Version Constraints:
  ^1.2.3    Compatible with version (^: same major)
  ~1.2.3    Approximately equivalent (~: same major.minor)
  >=1.2.3   Greater than or equal to
  <=1.2.3   Less than or equal to
  >1.2.3    Greater than
  <1.2.3    Less than
  1.2.3     Exact version

Examples:
  pkgman init my-project
  pkgman add express
  pkgman add react ^18.2.0
  pkgman add typescript --dev
  pkgman install
  pkgman list
  pkgman graph
  pkgman remove lodash
");
    }
}
