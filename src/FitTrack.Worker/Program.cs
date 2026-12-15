using FitTrack.Contracts.Options;
using FitTrack.Worker;
using FitTrack.Worker.Options;

var builder = Host.CreateApplicationBuilder(args);

// Every options class binds the flat .env keys from the root configuration and is validated at startup.
builder.Services.AddOptions<RabbitMqOptions>().Bind(builder.Configuration).ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddOptions<WorkerRetryOptions>().Bind(builder.Configuration).ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddOptions<SmtpOptions>().Bind(builder.Configuration).ValidateDataAnnotations().ValidateOnStart();

builder.Services.AddHostedService<WorkerHeartbeatService>();

await builder.Build().RunAsync();
