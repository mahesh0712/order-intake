using HTC.OrderIntakeAPI.Mappers;
using HTC.OrderIntakeAPI.Operations.Base.Factories;
using HTC.OrderIntakeAPI.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddMediatR(configuration =>
    configuration.RegisterServicesFromAssembly(typeof(Program).Assembly));

builder.Services.AddSingleton<ICapacityConfigurationProvider, JsonCapacityConfigurationProvider>();
builder.Services.AddSingleton<CapacityDecisionService>();
builder.Services.AddSingleton<StripedLockProvider>();
builder.Services.AddSingleton<CapacityResponseMapper>();
builder.Services.AddSingleton<IOrderIntakeProcessor, OrderIntakeProcessor>();
builder.Services.AddScoped<ICapacityQueryService, CapacityQueryService>();
builder.Services.AddSingleton<IOrderMessageSource, JsonFileOrderMessageSource>();
builder.Services.AddSingleton<IOrderDecisionEventPublisher, FileOrderDecisionEventPublisher>();
builder.Services.AddScoped<IOutboxDispatcher, OutboxDispatcher>();
builder.Services.AddSingleton<IErrorLogWriter, FileErrorLogWriter>();
builder.Services.AddDbContextFactory<AppDbContext>((serviceProvider, options) =>
    PersistenceProviderFactory.Configure(
        options,
        serviceProvider.GetRequiredService<IConfiguration>(),
        serviceProvider.GetRequiredService<IWebHostEnvironment>()));

builder.Services.AddHostedService<DatabaseInitializationService>();
builder.Services.AddHostedService<OrderIntakeWorker>();

var app = builder.Build();

app.UseExceptionHandler();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapControllers();
app.Run();

public partial class Program
{
}
