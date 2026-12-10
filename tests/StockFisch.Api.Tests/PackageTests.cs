using System.Text.Json;
using System.Xml.Linq;
using StockFisch.Api.Parts;

namespace StockFisch.Api.Tests;

/// <summary>The product uses no SixLabors package, and the image library is under a permissive license.</summary>
public class PackageTests
{
    internal static readonly string DepsFile = Path.Combine(AppContext.BaseDirectory, "StockFisch.Api.deps.json");

    /// <summary>The libraries the API's deps.json lists, direct or transitive: name, version, type and path.</summary>
    internal static List<(string Name, string Version, string Type, string? Path)> Libraries()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(DepsFile));
        var result = new List<(string, string, string, string?)>();
        foreach (var library in doc.RootElement.GetProperty("libraries").EnumerateObject())
        {
            var slash = library.Name.IndexOf('/', StringComparison.Ordinal);
            var path = library.Value.TryGetProperty("path", out var p) ? p.GetString() : null;
            result.Add((library.Name[..slash], library.Name[(slash + 1)..], library.Value.GetProperty("type").GetString()!, path));
        }
        return result;
    }

    [Fact]
    public void The_api_assembly_references_no_SixLabors_assembly()
    {
        var references = typeof(PhotoProcessor).Assembly.GetReferencedAssemblies();
        Assert.DoesNotContain(references, a => a.Name!.StartsWith("SixLabors", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void The_api_deps_lists_no_SixLabors_library()
    {
        Assert.True(File.Exists(DepsFile), DepsFile);
        var libraries = Libraries();
        Assert.Contains(libraries, l => l.Name == "SkiaSharp");
        Assert.DoesNotContain(libraries, l => l.Name.StartsWith("SixLabors", StringComparison.OrdinalIgnoreCase));
    }

    private static readonly string[] PermissiveExpressions = ["MIT", "Apache-2.0", "BSD-2-Clause", "BSD-3-Clause"];

    [NuspecFact]
    public void Every_SkiaSharp_package_has_a_permissive_license()
    {
        var packages = NuspecFactAttribute.SkiaSharpPackages(out _);
        Assert.NotEmpty(packages);
        foreach (var (name, folder, nuspec) in packages)
        {
            var license = XDocument.Load(nuspec).Descendants().FirstOrDefault(e => e.Name.LocalName == "license");
            Assert.True(license is not null, $"{name} names no license.");
            var type = (string?)license.Attribute("type");
            var permissive = type switch
            {
                "expression" => PermissiveExpressions.Contains(license.Value.Trim(), StringComparer.OrdinalIgnoreCase),
                "file" => IsMitOrBsdText(File.ReadAllText(Path.Combine(folder, license.Value.Trim()))),
                _ => false,
            };
            Assert.True(permissive, $"{name} is not under an MIT, Apache-2.0 or BSD license.");
        }
    }

    private static bool IsMitOrBsdText(string text) =>
        text.Contains("Permission is hereby granted, free of charge", StringComparison.OrdinalIgnoreCase)
        || text.Contains("Redistribution and use in source and binary forms", StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// A test that reads the SkiaSharp packages' nuspec files: skipped when the NuGet packages folder
/// (NUGET_PACKAGES, else ~/.nuget/packages) or one of the nuspec files can't be found.
/// </summary>
public sealed class NuspecFactAttribute : FactAttribute
{
    public NuspecFactAttribute()
    {
        SkiaSharpPackages(out var missing);
        if (missing is not null) Skip = missing;
    }

    /// <summary>Every SkiaSharp package in the API's deps.json with its folder and nuspec; <paramref name="missing"/> says what can't be found.</summary>
    public static List<(string Name, string Folder, string Nuspec)> SkiaSharpPackages(out string? missing)
    {
        missing = null;
        var packagesFolder = Environment.GetEnvironmentVariable("NUGET_PACKAGES") is { Length: > 0 } configured
            ? configured
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
        var result = new List<(string, string, string)>();
        if (!Directory.Exists(packagesFolder) || !File.Exists(PackageTests.DepsFile))
        {
            missing = $"No NuGet packages folder at {packagesFolder}, or no {PackageTests.DepsFile}.";
            return result;
        }

        foreach (var (name, _, type, path) in PackageTests.Libraries())
        {
            if (type != "package" || !name.StartsWith("SkiaSharp", StringComparison.OrdinalIgnoreCase)) continue;
            var folder = Path.Combine(packagesFolder, path ?? "");
            var nuspec = Path.Combine(folder, name.ToLowerInvariant() + ".nuspec");
            if (path is null || !File.Exists(nuspec))
            {
                missing = $"No nuspec for {name} at {nuspec}.";
                return result;
            }
            result.Add((name, folder, nuspec));
        }
        return result;
    }
}
