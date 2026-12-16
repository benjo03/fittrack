using FitTrack.Contracts.Options;
using FitTrack.Worker;
using FitTrack.Worker.Email;
using FitTrack.Worker.Options;

var builder = Host.CreateApplicationBuilder(args);

// Every options class binds the flat .env keys from the root configuration and is validated at startup.
builder.Services.AddOptions<RabbitMqOptions>().Bind(builder.Configuration).ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddOptions<WorkerRetryOptions>().Bind(builder.Configuration).ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddOptions<SmtpOptions>().Bind(builder.Configuration).ValidateDataAnnotations().ValidateOnStart();

builder.Services.AddHostedService<WorkerHeartbeatService>();
builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();
builder.Services.AddSingleton<IRetryDelay, RetryDelay>();
builder.Services.AddSingleton<EmailDeliveryHandler>();
builder.Services.AddSingleton<ConsumerMonitor>();
builder.Services.AddHostedService<EmailConsumerService>();

await builder.Build().RunAsync();
