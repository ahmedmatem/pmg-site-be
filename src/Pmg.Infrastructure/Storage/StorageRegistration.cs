using Amazon.Runtime;
using Amazon.S3;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Pmg.Application;

namespace Pmg.Infrastructure;

internal static class StorageRegistration
{
    internal static void AddStorage(this IServiceCollection services, IConfiguration config, bool development)
    {
        var provider = config["Storage:Provider"] ?? (development ? "Local" : null);
        services.AddSingleton<INewsImages, NewsImages>();
        services.AddSingleton(sp =>
        {
            var host = sp.GetRequiredService<IWebHostEnvironment>();
            string DirectoryFor(string name, string fallback)
            {
                var path = config[name] ?? fallback;
                if (string.IsNullOrWhiteSpace(path)) throw new InvalidOperationException($"Invalid {name}.");
                var root = Path.GetFullPath(path, host.ContentRootPath);
                if (File.Exists(root) || new DirectoryInfo(root).LinkTarget != null)
                    throw new InvalidOperationException($"Invalid {name} directory.");
                var web = host.WebRootPath ?? Path.Combine(host.ContentRootPath, "wwwroot");
                var relative = Path.GetRelativePath(web, root);
                if (!Path.IsPathRooted(relative) && relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar))
                    throw new InvalidOperationException($"{name} must be outside the web root.");
                return root;
            }
            return new LocalObjectStorage(DirectoryFor("Storage:LocalDirectory", "App_Data/storage"),
                DirectoryFor("News:ImageDirectory", "App_Data/news"));
        });
        if (provider == "Local")
        {
            services.AddSingleton<IObjectStorage>(sp => sp.GetRequiredService<LocalObjectStorage>());
            return;
        }
        if (provider != "S3") throw new InvalidOperationException("Set Storage:Provider to Local or S3.");

        string Required(string name) => !string.IsNullOrWhiteSpace(config["Storage:S3:" + name])
            ? config["Storage:S3:" + name]! : throw new InvalidOperationException($"Missing Storage:S3:{name}.");
        var endpoint = Required("Endpoint");
        var bucket = Required("Bucket");
        var region = Required("Region");
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || uri.Scheme != "https" ||
            uri.UserInfo.Length != 0 || uri.PathAndQuery != "/" || uri.Fragment.Length != 0 ||
            !System.Text.RegularExpressions.Regex.IsMatch(bucket, @"\A[a-z0-9][a-z0-9.-]{1,61}[a-z0-9]\z") ||
            (uri.Host.EndsWith(".r2.cloudflarestorage.com") && region != "auto"))
            throw new InvalidOperationException("Invalid Storage:S3 endpoint, bucket or region.");
        var access = Required("AccessKeyId");
        var secret = Required("SecretAccessKey");
        services.AddSingleton<IAmazonS3>(_ => new AmazonS3Client(access, secret, new AmazonS3Config
        {
            ServiceURL = endpoint, AuthenticationRegion = region, ForcePathStyle = true,
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED
        }));
        services.AddSingleton<IObjectStorage>(sp => new S3ObjectStorage(sp.GetRequiredService<IAmazonS3>(), bucket));
    }
}
