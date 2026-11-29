using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

namespace Grootscape.RegionCompiler;

internal static class CompilerApplication
{
    internal const int MaxRegions = 256;
    private const string Usage = "Usage: Grootscape.RegionCompiler --materials <file> --region <file> [--region <file> ...] --output <new-directory>";

    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        if (args.Length == 1 && args[0] == "--help")
        {
            output.WriteLine(Usage);
            return 0;
        }

        if (!TryParse(args, out CompilerOptions? options, out string diagnostic))
        {
            error.WriteLine(diagnostic);
            error.WriteLine(Usage);
            return 2;
        }

        try
        {
            RegionCompiler.Compile(options);
            return 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or NotSupportedException)
        {
            error.WriteLine(exception.Message);
            return 1;
        }
    }

    private static bool TryParse(string[] args, [NotNullWhen(true)] out CompilerOptions? options, out string diagnostic)
    {
        options = null;
        string? materials = null;
        string? output = null;
        var regions = ImmutableArray.CreateBuilder<string>();

        for (int i = 0; i < args.Length; i++)
        {
            string option = args[i];
            if (option is not ("--materials" or "--region" or "--output"))
            {
                diagnostic = $"Unknown option: {option}.";
                return false;
            }

            if (++i == args.Length || string.IsNullOrWhiteSpace(args[i]) || args[i].StartsWith("--", StringComparison.Ordinal))
            {
                diagnostic = $"Missing path for {option}.";
                return false;
            }

            string path = args[i];
            switch (option)
            {
                case "--materials" when materials is null:
                    materials = path;
                    break;
                case "--output" when output is null:
                    output = path;
                    break;
                case "--region" when regions.Count < MaxRegions:
                    regions.Add(path);
                    break;
                case "--region":
                    diagnostic = $"At most {MaxRegions} region paths are permitted.";
                    return false;
                default:
                    diagnostic = $"Duplicate option: {option}.";
                    return false;
            }
        }

        if (materials is null || output is null || regions.Count == 0)
        {
            diagnostic = "A material catalog, at least one region, and an output directory are required.";
            return false;
        }

        options = new CompilerOptions(materials, regions.ToImmutable(), output);
        diagnostic = string.Empty;
        return true;
    }
}
