using System.Text.Json.Serialization;
using JrpgWatchtower.Api.Infrastructure;
using JrpgWatchtower.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services
    .AddControllers(options =>
    {
        options.ModelBinderProviders.Insert(0, new EnumNameModelBinderProvider());
        options.ModelMetadataDetailsProviders.Add(new SystemTextJsonValidationMetadataProvider());
    })
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ConflictExceptionHandler>();
builder.Services.AddInfrastructure(builder.Configuration);
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

// Configure the HTTP request pipeline.
app.Use((context, next) =>
{
    // Set late because the exception handler clears headers.
    context.Response.OnStarting(() =>
    {
        context.Response.Headers.ContentSecurityPolicy = "frame-ancestors 'none'";
        return Task.CompletedTask;
    });
    return next(context);
});
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
else
{
    // The Vite dev server proxies to plain HTTP.
    app.UseHttpsRedirection();
}

app.UseDefaultFiles();
app.UseStaticFiles();

app.UseAuthorization();

app.MapControllers();
// Dashboard routes load the built app from wwwroot. Unknown API paths stay 404.
app.MapFallbackToFile("{*path:nonfile:regex(^(?!api(/|$)))}", "index.html");

app.Run();
