using System.Security.Cryptography;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.Json;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

if (args is ["test"])
{
    HookEquivalence.Run();
    return 0;
}
if (args is ["verify", var assemblyPath])
{
    using var stream = File.OpenRead(assemblyPath);
    using var pe = new PEReader(stream);
    var metadata = pe.GetMetadataReader();
    var dependencies = metadata.AssemblyReferences.Select(handle => metadata.GetString(metadata.GetAssemblyReference(handle).Name));
    if (dependencies.Any(name => name.StartsWith("BepInEx", StringComparison.OrdinalIgnoreCase) ||
                                 name.Contains("Harmony", StringComparison.OrdinalIgnoreCase)))
        throw new InvalidDataException("The generated assembly references a runtime patching library.");
    bool InRuntime(TypeDefinitionHandle handle)
    {
        var type = metadata.GetTypeDefinition(handle);
        return metadata.GetString(type.Namespace) == "CupheadHallownest" ||
               (type.IsNested && InRuntime(type.GetDeclaringType()));
    }
    var types = metadata.TypeDefinitions.Where(InRuntime).ToArray();
    if (!types.Any(handle => metadata.GetString(metadata.GetTypeDefinition(handle).Name) == "StaticBootstrap"))
        throw new InvalidDataException("The generated assembly is missing the static runtime bootstrap.");
    if (types.SelectMany(handle => metadata.GetTypeDefinition(handle).GetMethods())
        .Any(handle => (metadata.GetMethodDefinition(handle).Attributes & MethodAttributes.PinvokeImpl) != 0))
        throw new InvalidDataException("The static runtime declares a native import.");
    Console.WriteLine($"Static assembly metadata passed ({types.Length} runtime types).");
    return 0;
}

if (args.Length != 4 || args[0] is not ("stage" or "apply"))
{
    Console.Error.WriteLine("Usage: StaticIntegration test | verify <assembly> | <stage|apply> <repository> <source-project> <destination>");
    return 2;
}

try
{
    bool apply = args[0] == "apply";
    string repository = Path.GetFullPath(args[1]);
    string source = Path.GetFullPath(args[2]);
    string destination = Path.GetFullPath(args[3]);
    if (Directory.Exists(destination) && !apply)
        throw new IOException("Choose a new staging directory.");
    if (IsUnder(destination, source) || IsUnder(source, destination))
        throw new IOException("Source and destination must be separate directory trees.");
    if (!File.Exists(Path.Combine(source, "ProjectSettings", "ProjectVersion.txt")) ||
        (apply && !File.Exists(Path.Combine(destination, "ProjectSettings", "ProjectVersion.txt"))))
        throw new IOException("Expected a Unity project at each project path.");

    const string hostFolder = "Assets/Scripts/Assembly-CSharp";
    const string runtimeFolder = hostFolder + "/CupheadStatic";
    var changes = new List<Change>();
    foreach (string type in HostHooks.Types)
    {
        string relativePath = $"{hostFolder}/{type}.cs";
        string path = SafePath(source, relativePath);
        changes.Add(new Change(relativePath, Hash(File.ReadAllBytes(path)), HostHooks.Rewrite(type, File.ReadAllText(path))));
    }
    var sources = Directory.GetFiles(Path.Combine(repository, "src"), "*.cs")
        .Where(p => Path.GetFileName(p) != "AthenaProbe.cs")
        .Concat(Directory.GetFiles(Path.Combine(repository, "native-web", "Runtime"), "*.cs"));
    foreach (string path in sources.OrderBy(p => Path.GetFileName(p), StringComparer.Ordinal))
    {
        string code = "#define CUPHEAD_STATIC\n" + File.ReadAllText(path);
        ValidateRuntime(code, Path.GetFileName(path));
        changes.Add(new Change($"{runtimeFolder}/{Path.GetFileName(path)}", null, code));
    }
    var pending = new List<(Change Change, string Path, byte[]? Previous)>();
    foreach (var change in changes)
    {
        string path = SafePath(destination, change.Path);
        byte[]? previous = File.Exists(path) ? File.ReadAllBytes(path) : null;
        if (apply && previous != null && Hash(previous) == change.GeneratedHash) continue;
        if (apply && (previous == null ? null : Hash(previous)) != change.SourceHash)
            throw new IOException($"Target differs from the source for {change.Path}. Resolve the source change before applying.");
        pending.Add((change, path, previous));
    }
    var written = new Stack<(string Path, byte[]? Previous)>();
    try
    {
        foreach (var (change, path, previous) in pending)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            AtomicWrite(path, change.Bytes);
            written.Push((path, previous));
        }
        if (!apply)
        {
            var manifest = changes.Select(c => new { c.Path, c.SourceHash, c.GeneratedHash });
            File.WriteAllText(Path.Combine(destination, "source-manifest.json"),
                JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
        }
    }
    catch
    {
        foreach (var (path, previous) in written)
        {
            if (previous == null) File.Delete(path);
            else AtomicWrite(path, previous);
        }
        throw;
    }
    Console.WriteLine($"{args[0]} OK: {HostHooks.Types.Length} host files, {changes.Count - HostHooks.Types.Length} runtime files, {pending.Count} written.");
    return 0;
}
catch (Exception error)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}

static bool IsUnder(string path, string root)
{
    string relative = Path.GetRelativePath(root, path);
    return !Path.IsPathRooted(relative) && relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
}

static string SafePath(string root, string relative)
{
    var current = new DirectoryInfo(root);
    for (var directory = current; directory != null; directory = directory.Parent)
        RejectLink(directory.FullName);
    string path = root;
    foreach (string part in relative.Split('/'))
    {
        path = Path.Combine(path, part);
        RejectLink(path);
    }
    return path;
}

static void RejectLink(string path)
{
    if (File.Exists(path) || Directory.Exists(path))
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException($"Integration paths must be regular files and directories: {path}");
}

static string Hash(byte[] data) => Convert.ToHexString(SHA256.HashData(data));

static void AtomicWrite(string path, byte[] bytes)
{
    string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
    try
    {
        File.WriteAllBytes(temporary, bytes);
        File.Move(temporary, path, true);
    }
    finally { File.Delete(temporary); }
}

static void ValidateRuntime(string code, string file)
{
    var tree = CSharpSyntaxTree.ParseText(code, new CSharpParseOptions(LanguageVersion.CSharp8));
    var errors = tree.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
    if (errors.Length != 0) throw new InvalidDataException($"{file}: {string.Join("; ", errors.AsEnumerable())}");
    var forbidden = new HashSet<string>(StringComparer.Ordinal)
        { "BepInEx", "HarmonyLib", "HarmonyPatch", "AccessTools", "DllImport", "GetAsyncKeyState" };
    var root = tree.GetRoot();
    foreach (var token in root.DescendantTokens())
        if (forbidden.Contains(token.ValueText))
            throw new InvalidDataException($"{file}: unsupported runtime dependency {token.ValueText}.");
    if (root.DescendantNodes().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.QualifiedNameSyntax>()
        .Any(n => n.ToString() == "System.Reflection.Emit"))
        throw new InvalidDataException($"{file}: unsupported runtime dependency System.Reflection.Emit.");
}

sealed record Change(string Path, string? SourceHash, string Code)
{
    internal byte[] Bytes { get; } = System.Text.Encoding.UTF8.GetBytes(Code);
    internal string GeneratedHash => Convert.ToHexString(SHA256.HashData(Bytes));
}
