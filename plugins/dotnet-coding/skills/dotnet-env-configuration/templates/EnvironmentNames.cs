// Adapt: the namespace. Needs .NET 11; SKILL.md has the replacement for .NET 10
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration.EnvironmentVariables;

namespace YourApp.Common.Settings;

/// <summary>
/// Short names of settings in the environment, such as <c>SEARCH_MAX_RESULTS</c> for <c>Search:MaxResults</c>.
/// </summary>
public static partial class EnvironmentNames
{
    /// <summary>
    /// Reads the short names too, below .NET's own form <c>Search__MaxResults</c>, which wins over them.
    /// </summary>
    public static TBuilder AddEnvironmentNames<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        var sources = builder.Configuration.Sources;
        var standard = sources
            .OfType<EnvironmentVariablesConfigurationSource>()
            .LastOrDefault(source => string.IsNullOrEmpty(source.Prefix));

        // A test host may read no environment, and then gets no short names either
        if (standard is null) return builder;

        var shortNames = new EnvironmentVariablesConfigurationSource
        {
            VariableNameTransformation = KeyOf
        };

        sources.Insert(sources.IndexOf(standard), shortNames);
        return builder;
    }

    /// <summary>
    /// The configuration key of a variable: the section ends at the first underscore, a number of its own is an index.
    /// </summary>
    public static string KeyOf(string variable)
    {
        var isShort = !variable.Contains("__", StringComparison.Ordinal);
        if (!isShort || variable.Split('_', 2) is not [var section, var setting])
            return variable.Replace("__", ":", StringComparison.Ordinal);

        // Configuration ignores case, so MAXRESULTS is MaxResults
        var name = Index().Replace(setting, ":$1:").Replace("_", "", StringComparison.Ordinal).TrimEnd(':');
        return $"{section}:{name}";
    }

    [GeneratedRegex(@"_(\d+)(_|$)")]
    private static partial Regex Index();
}
