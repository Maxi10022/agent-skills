// Adapt: the namespace, and the design system's rule if there is no such project
using System.Xml.Linq;
using Xunit;

namespace YourApp.Tests.Conventions;

public class ProjectBoundaryTests
{
    [Fact]
    public void No_Test_Project_References_Another()
    {
        // Act
        var violations = Projects()
            .Where(project => IsTest(project.Name))
            .SelectMany(project => project.References
                .Where(IsTest)
                .Select(reference => $"{project.Name} references {reference}"));

        // Assert
        Assert.Empty(violations);
    }

    [Fact]
    public void The_Design_System_References_No_Project()
    {
        // Act
        var ui = Projects().Single(project => project.Name == "YourApp.Ui");

        // Assert
        Assert.Empty(ui.References);
    }

    private static bool IsTest(string project) => project.EndsWith(".Tests");

    private static IReadOnlyList<(string Name, IReadOnlyList<string> References)> Projects() =>
    [
        .. Directory
            .EnumerateFiles(SourceDirectory(), "*.csproj", SearchOption.AllDirectories)
            .Select(file => (Path.GetFileNameWithoutExtension(file), ReferencesOf(file)))
    ];

    private static IReadOnlyList<string> ReferencesOf(string file) =>
    [
        .. XDocument
            .Load(file)
            .Descendants("ProjectReference")
            .Select(reference => reference.Attribute("Include")!.Value.Replace('\\', '/'))
            .Select(path => Path.GetFileNameWithoutExtension(path))
    ];

    private static string SourceDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(directory.FullName, "src")))
        {
            directory = directory.Parent ?? throw new DirectoryNotFoundException("No src folder above the tests");
        }

        return Path.Combine(directory.FullName, "src");
    }
}
