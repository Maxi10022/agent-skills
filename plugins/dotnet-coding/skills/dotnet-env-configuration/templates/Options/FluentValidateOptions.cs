// Adapt: the namespace
using FluentValidation;
using Microsoft.Extensions.Options;

namespace YourApp.Common.Options;

/// <summary>
/// Checks options with their <c>IValidator</c>, and throws where none is registered.
/// </summary>
public class FluentValidateOptions<TOptions>(IServiceProvider services) : IValidateOptions<TOptions>
    where TOptions : class
{
    public ValidateOptionsResult Validate(string? name, TOptions options)
    {
        using var scope = services.CreateScope();
        var validator = scope.ServiceProvider.GetRequiredService<IValidator<TOptions>>();
        var result = validator.Validate(options);
        if (result.IsValid) return ValidateOptionsResult.Success;

        return ValidateOptionsResult.Fail(result.Errors.Select(error => error.ErrorMessage));
    }
}
