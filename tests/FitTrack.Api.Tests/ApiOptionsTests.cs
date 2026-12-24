using FitTrack.Api.Options;
using FitTrack.Contracts.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FitTrack.Api.Tests;

public class ApiOptionsTests
{
    private static ServiceProvider BuildProvider(Dictionary<string, string?> values)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        return new ServiceCollection().AddFitTrackOptions(configuration).BuildServiceProvider();
    }

    [Fact]
    public void Valid_configuration_binds_flat_env_keys()
    {
        using var provider = BuildProvider(TestConfiguration.Valid());

        Assert.Equal("issuer", provider.GetRequiredService<IOptions<JwtOptions>>().Value.Issuer);
        Assert.Equal(5672, provider.GetRequiredService<IOptions<RabbitMqOptions>>().Value.Port);
        Assert.Equal("/app/uploads", provider.GetRequiredService<IOptions<UploadOptions>>().Value.Path);
        Assert.Equal(30, provider.GetRequiredService<IOptions<RecommenderOptions>>().Value.WindowDays);
    }

    [Fact]
    public void Missing_required_value_fails_validation_and_names_the_member()
    {
        var values = TestConfiguration.Valid();
        values.Remove("JWT_ISSUER");
        using var provider = BuildProvider(values);

        var exception = Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<JwtOptions>>().Value);

        Assert.Contains("Issuer", exception.Message);
    }

    [Fact]
    public void A_missing_forgotten_workout_threshold_fails_validation_and_has_no_default()
    {
        var values = TestConfiguration.Valid();
        values.Remove("WORKOUT_FORGOTTEN_THRESHOLD_MINUTES");
        using var provider = BuildProvider(values);

        var exception = Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<BusinessRulesOptions>>().Value);

        Assert.Contains(nameof(BusinessRulesOptions.WorkoutForgottenThresholdMinutes), exception.Message);
    }

    [Fact]
    public void Jwt_key_shorter_than_minimum_fails_validation()
    {
        var values = TestConfiguration.Valid();
        values["JWT_KEY"] = new string('k', JwtOptions.MinKeyLength - 1);
        using var provider = BuildProvider(values);

        Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<JwtOptions>>().Value);
    }

    [Fact]
    public void Non_positive_number_fails_validation()
    {
        var values = TestConfiguration.Valid();
        values["UPLOAD_MAX_SIZE_BYTES"] = "0";
        using var provider = BuildProvider(values);

        Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<UploadOptions>>().Value);
    }

    [Fact]
    public void Missing_optional_paypal_values_do_not_fail_validation()
    {
        using var provider = BuildProvider(TestConfiguration.Valid());

        var options = provider.GetRequiredService<IOptions<PayPalOptions>>().Value;

        Assert.Null(options.ClientId);
    }
}
