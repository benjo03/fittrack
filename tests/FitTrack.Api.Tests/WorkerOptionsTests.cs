using FitTrack.Worker.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FitTrack.Api.Tests;

public class WorkerOptionsTests
{
    private static ServiceProvider BuildProvider(Dictionary<string, string?> values)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var services = new ServiceCollection();
        services.AddOptions<SmtpOptions>().Bind(configuration).ValidateDataAnnotations();
        services.AddOptions<WorkerRetryOptions>().Bind(configuration).ValidateDataAnnotations();
        return services.BuildServiceProvider();
    }

    [Fact]
    public void Valid_configuration_binds_smtp_and_retry_keys()
    {
        using var provider = BuildProvider(TestConfiguration.Valid());

        Assert.True(provider.GetRequiredService<IOptions<SmtpOptions>>().Value.UseSsl);
        Assert.Equal(4, provider.GetRequiredService<IOptions<WorkerRetryOptions>>().Value.MaxRetryAttempts);
    }

    [Fact]
    public void Missing_smtp_host_fails_validation()
    {
        var values = TestConfiguration.Valid();
        values.Remove("SMTP_HOST");
        using var provider = BuildProvider(values);

        Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<SmtpOptions>>().Value);
    }
}
