// Adapt: the namespace and the constants and lists at the top
using System.Text.RegularExpressions;
using Xunit;

namespace YourApp.Tests.Conventions;

// Slices depend in one direction, and shared code names no slice
public partial class SliceLayerTests
{
    private const string Project = "src/YourApp";

    // Root folders that are no slice and name none
    private static readonly string[] Shared = ["Common", "Security"];

    // Root folders that are no slice, and folders of Components/ that may show every slice
    private static readonly string[] Composition =
        ["Components", "Properties", "bin", "obj", "wwwroot", "Layout", "Pages"];

    // From the bottom up: a slice names those of the lines below its own
    private static readonly string[][] Layers =
    [
        ["Customers", "Books"],
        ["Loans"],
        ["Reports"]
    ];

    private static readonly string Root = Path.Combine(RepositoryDirectory(), Project);

    [Fact]
    public void A_Slice_Names_Lower_Ones_Only()
    {
        // Act
        var violations = Directory
            .EnumerateFiles(Root, "*.*", SearchOption.AllDirectories)
            .Where(file => file.EndsWith(".cs") || file.EndsWith(".razor"))
            .Select(file => Path.GetRelativePath(Root, file).Replace('\\', '/'))
            .Where(file => !file.StartsWith("bin/") && !file.StartsWith("obj/"))
            .SelectMany(file => Violations(file, File.ReadAllLines(Path.Combine(Root, file))));

        // Assert
        Assert.Empty(violations);
    }

    [Fact]
    public void Every_Root_Folder_Has_A_Place()
    {
        // Act
        var unknown = FoldersIn(Root)
            .Concat(FoldersIn(Path.Combine(Root, "Components")))
            .Except(Shared)
            .Except(Composition)
            .Where(folder => LayerOf(folder) < 0);

        // Assert
        Assert.Empty(unknown);
    }

    [Theory]
    [InlineData("Books/Sample.cs", "using YourApp.Loans.Events;")]
    [InlineData("Customers/Sample.cs", "using YourApp.Books;")]
    [InlineData("Common/Urls/Sample.cs", "using YourApp.Books;")]
    [InlineData("Components/Books/Sample.razor", "@using YourApp.Components.Loans")]
    [InlineData("Books/Sample.cs", "private YourApp.Loans.Loan _loan;")]
    public void Given_A_Higher_Slice_Named_It_Is_Reported(string file, string line)
    {
        // Assert
        Assert.Single(Violations(file, [line]));
    }

    [Theory]
    [InlineData("Loans/Sample.cs", "using YourApp.Books;")]
    [InlineData("Loans/Sample.cs", "using YourApp.Loans.Events;")]
    [InlineData("Books/Sample.cs", "using YourApp.Common.Urls;")]
    [InlineData("Books/Sample.cs", "// As YourApp.Loans does")]
    [InlineData("Components/Layout/Sample.razor", "@using YourApp.Components.Loans")]
    [InlineData("Program.cs", "using YourApp.Reports;")]
    public void Given_A_Lower_Slice_Named_Nothing_Is_Reported(string file, string line)
    {
        // Assert
        Assert.Empty(Violations(file, [line]));
    }

    private static IEnumerable<string> Violations(string file, IReadOnlyList<string> lines) =>
        lines
            .Where(line => !line.TrimStart().StartsWith("//"))
            .SelectMany(line => SliceName().Matches(line))
            .Select(match => match.Groups["name"].Value)
            .Distinct()
            .Where(name => LayerOf(name) >= 0 && !MayName(OwnerOf(file), name))
            .Select(name => $"{file} names {name}: put an interface where the file lies, for {name} to implement");

    private static bool MayName(string owner, string named)
    {
        if (Shared.Contains(owner)) return false;

        // What composes the slices has no layer: Program.cs, the layout
        return LayerOf(owner) < 0 || owner == named || LayerOf(named) < LayerOf(owner);
    }

    // Books/... and Components/Books/... both belong to Books
    private static string OwnerOf(string file)
    {
        var parts = file.Split('/');

        return parts is ["Components", _, _, ..]
            ? parts[1]
            : parts[0];
    }

    private static int LayerOf(string slice) => Array.FindIndex(Layers, layer => layer.Contains(slice));

    private static IEnumerable<string> FoldersIn(string directory) =>
        Directory.Exists(directory)
            ? Directory.EnumerateDirectories(directory).Select(folder => Path.GetFileName(folder)!)
            : [];

    private static string RepositoryDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(directory.FullName, Project)))
        {
            directory = directory.Parent ?? throw new DirectoryNotFoundException($"No {Project} above the tests");
        }

        return directory.FullName;
    }

    // Sees full names and usings; a name shortened to `Loans.Loan` in a sibling namespace passes unseen
    [GeneratedRegex(@"(?<![\w.])YourApp\.(?:Components\.)?(?<name>\w+)")]
    private static partial Regex SliceName();
}
