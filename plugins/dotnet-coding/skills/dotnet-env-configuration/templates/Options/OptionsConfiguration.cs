// Adapt: the namespace
using Microsoft.Extensions.Options;

namespace YourApp.Common.Options;

public static class OptionsConfiguration
{
    /// <summary>
    /// Binds options to the section and checks them at start with the registered <c>IValidator</c>.
    /// </summary>
    public static IServiceCollection AddOptionsWithFluentValidation<TOptions>(
        this IServiceCollection services, string sectionName)
        where TOptions : class
    {
        services.AddSingleton<IValidateOptions<TOptions>, FluentValidateOptions<TOptions>>();

        services
            .AddOptions<TOptions>()
            .BindConfiguration(sectionName)
            .ValidateOnStart();

        return services;
    }
}
