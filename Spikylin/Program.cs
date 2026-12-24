using Amazon.Runtime;
using Amazon.S3;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Spikylin;
using Spikylin.Features.Blog;
using Spikylin.Features.Gallery.Services;
using Spikylin.Features.Gallery.Services.Interfaces;
using Spikylin.Features.Shared;
using System.Globalization;
using System.Net;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddHttpContextAccessor();
builder.Services.AddRazorPages()
    .AddViewLocalization()           // for cshtml views
    .AddDataAnnotationsLocalization(); // for validation messages;

builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");
builder.Services.AddOptions<S3Options>()
    .BindConfiguration("S3")
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddSingleton<IAmazonS3>(serviceProvider =>
{
    var options = serviceProvider.GetRequiredService<IOptions<S3Options>>().Value;
    var endpoint = new Uri(options.Endpoint);
    var clientConfig = new AmazonS3Config
    {
        ServiceURL = endpoint.GetLeftPart(UriPartial.Authority),
        ForcePathStyle = true,
        Timeout = TimeSpan.FromSeconds(30),
        AuthenticationRegion = "garage"
    };

    return new AmazonS3Client(
        new BasicAWSCredentials(options.AccessId, options.AccessSecret),
        clientConfig);
});
builder.Services.AddSingleton<IMarkdownService, MarkdigMarkdownService>();
builder.Services.AddSingleton<IBlogRepository, FileSystemBlogRepository>();
builder.Services.AddSingleton<IThumbnailService, ThumbnailService>();
builder.Services.AddSingleton<IImageProcessingService, SkiaSharpService>();
builder.Services.AddHostedService<S3ThumbnailSynchronizationWorker>();
builder.Services.AddHealthChecks()
    .AddCheck<S3HealthCheck>("s3", tags: ["ready"])
    .AddCheck("self", () => HealthCheckResult.Healthy(), tags: ["live"]);

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;

    var forwardedHeaders = builder.Configuration.GetSection("ForwardedHeaders");
    foreach (var proxy in forwardedHeaders.GetSection("KnownProxies").Get<string[]>() ?? [])
    {
        if (!string.IsNullOrWhiteSpace(proxy))
        {
            options.KnownProxies.Add(IPAddress.Parse(proxy));
        }
    }

    foreach (var network in forwardedHeaders.GetSection("KnownNetworks").Get<string[]>() ?? [])
    {
        if (!string.IsNullOrWhiteSpace(network))
        {
            options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
        }
    }
});

builder.Services.Configure<RequestLocalizationOptions>(opts =>
{
    var supportedCultures = new[]
    {
        new CultureInfo("en"),
        new CultureInfo("fr"),
    };
    opts.DefaultRequestCulture = new RequestCulture("en");
    opts.SupportedCultures = supportedCultures;
    opts.SupportedUICultures = supportedCultures;

    // Optional: culture via query string, cookie, Accept-Lang header
    opts.RequestCultureProviders.Insert(0,
       new CookieRequestCultureProvider()
       {
           CookieName = CookieRequestCultureProvider.DefaultCookieName,
       });
});

var app = builder.Build();
app.UseForwardedHeaders();
app.UseMiddleware<SecurityHeadersMiddleware>();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

var locOptions = app.Services.GetRequiredService<IOptions<RequestLocalizationOptions>>().Value;
app.UseRequestLocalization(locOptions);

app.UseRouting();

app.UseAuthorization();
app.UseStaticFiles();
app.MapStaticAssets();

app.MapHealthChecks("/healthz/live", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("live")
});
app.MapHealthChecks("/healthz");

app.MapRazorPages()
   .WithStaticAssets();

app.Run();

public partial class Program;
