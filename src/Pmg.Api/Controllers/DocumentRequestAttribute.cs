using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc.Filters;
using Pmg.Application;

namespace Pmg.Api.Controllers;

internal sealed class DocumentRequestAttribute : Attribute, IAsyncResourceFilter
{
    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        var http = context.HttpContext;
        var limit = http.RequestServices.GetRequiredService<DocumentFormats>().MaxBytes + 65536;
        if (http.Request.ContentLength > limit) throw new DocumentError(413, "Request too large.");
        var feature = http.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (feature is { IsReadOnly: false }) feature.MaxRequestBodySize = limit;
        // Parse before MVC binding so request-limit failures retain their 413 status.
        try
        {
            await http.Request.ReadFormAsync(new FormOptions
            {
                MultipartBodyLengthLimit = limit, ValueCountLimit = 8, MemoryBufferThreshold = 65536
            }, http.RequestAborted);
        }
        catch (BadHttpRequestException e) when (e.StatusCode == 413) { throw new DocumentError(413, "Request too large."); }
        catch (InvalidDataException) { throw new DocumentError(400, "Invalid multipart upload."); }
        catch (IOException) { throw new DocumentError(400, "Incomplete multipart upload."); }
        await next();
    }
}
