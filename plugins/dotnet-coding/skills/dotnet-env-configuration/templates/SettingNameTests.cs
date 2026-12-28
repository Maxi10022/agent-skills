// Adapt: the namespaces, `Program` as a type of the app's assembly, and the two lists at the top
using System.Reflection;
using System.Text.RegularExpressions;
using Xunit;
using YourApp.Common.Settings;

namespace YourApp.Tests.Conventions;

// .env.example names every setting of the code, and nothing else
public partial class SettingNameTests
{
    // What docker compose, .NET and libraries read
    private static readonly string[] OthersPrefixes = ["POSTGRES_", "ASPNETCORE_", "OTEL_", "Logging__"];

    // Settings that no options class binds
    private static readonly string[] ReadByHand = ["Database:ConnectionString"];

    private static readonly IReadOnlyList<string> Settings =
    [
        .. typeof(Program).Assembly
            .GetTypes()
            .SelectMany(KeysOf)
            .Concat(ReadByHand)
    ];

    // By variable, with the key it sets
    private static readonly IReadOnlyDictionary<string, string> Documented =
        File.ReadLines(Path.Combine(RepositoryDirectory(), ".env.example"))
            .Select(line => Variable().Match(line))
            .Where(match => match.Success)
            .Select(match => match.Groups["name"].Value)
            .Where(name => !OthersPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)))
            .ToDictionary(name => name, EnvironmentNames.KeyOf);

    [Fact]
    public void Every_Setting_Is_Reached_By_A_Variable_Of_The_Example()
    {
        // Act
        var violations = Settings.Where(key => !Documented.Values.Any(documented => Sets(documented, key)));

        // Assert
        Assert.Empty(violations);
    }

    [Fact]
    public void Every_Variable_Of_The_Example_Sets_A_Setting()
    {
        // Act
        var violations = Documented
            .Where(variable => !Settings.Any(key => Sets(variable.Value, key)))
            .Select(variable => variable.Key);

        // Assert
        Assert.Empty(violations);
    }

    [Fact]
    public void Settings_And_Variables_Exist_To_Check()
    {
        // Assert
        Assert.True(Settings.Count > ReadByHand.Length);
        Assert.NotEmpty(Documented);
    }

    // The entries of a list have the key of the setting in front
    private static bool Sets(string documented, string key) =>
        $"{documented}:".StartsWith($"{key}:", StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<string> KeysOf(Type type) =>
        type.GetField("Section", BindingFlags.Public | BindingFlags.Static)?.GetRawConstantValue() is string section
            ? type
                .GetProperties()
                .Where(property => property.SetMethod is { IsPublic: true })
                .Select(property => $"{section}:{property.Name}")
            : [];

    private static string RepositoryDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory.FullName, ".env.example")))
        {
            directory = directory.Parent ?? throw new FileNotFoundException("No .env.example above the tests");
        }

        return directory.FullName;
    }

    // A variable that is commented out is documented too
    [GeneratedRegex(@"^(# ?)?(?<name>[A-Za-z]\w*)=")]
    private static partial Regex Variable();
}
